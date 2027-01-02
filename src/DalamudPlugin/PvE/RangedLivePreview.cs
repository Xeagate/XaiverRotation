using Dalamud.Game.ClientState.Objects.SubKinds;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed class RangedLivePreview
{
    private const uint Bard = 23;
    private const uint Dancer = 38;
    private const uint BardCategory = 24;
    private const uint ArcherBardCategory = 50;
    private const uint DancerCategory = 150;
    private const ulong NoExplicitTarget = 0xE000_0000;

    private readonly Dictionary<uint, Dictionary<string, uint>> catalogs = new();
    private long refreshAt;
    private long bardVoiceEndAt;
    private bool bardDotsRefreshedInVoice;

    internal void ObserveAccepted(Candidate action, long now)
    {
        if (action.Name == "Iron Jaws" && now < bardVoiceEndAt)
            bardDotsRefreshedInVoice = true;
    }

    internal readonly XaiverPartyDispel Dispel = new();
    internal readonly record struct Candidate(uint Row, ulong Target, string Name, bool Charged,
        XaiverDispelCandidate Cleanse = default);
    internal Candidate? GcdAction { get; set; }
    internal Candidate? OffGcdAction { get; set; }
    internal Candidate? DancerMedicineGcd { get; private set; }
    internal bool GcdWindow { get; private set; }
    internal float GcdRemaining { get; private set; }
    internal bool ShortGcd { get; private set; }

    public string Gauge { get; private set; } = "";
    public string Gcd { get; private set; } = "—";
    public string OffGcd { get; private set; } = "—";
    private (uint Job, ulong Target, bool Area) identity;

    public unsafe void Refresh(bool area, bool automatic = false, IBattleNpc? explicitTarget = null, long dancerEncounterAt = -1)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            player.ClassJob.RowId is not (Bard or Dancer))
        {
            Clear("");
            return;
        }

        if ((!Plugin.Condition[ConditionFlag.InCombat] && !Plugin.IsTeachingProbe) ||
            (automatic ? explicitTarget : Plugin.TargetManager.Target) is not IBattleNpc { IsTargetable: true, CurrentHp: > 0 } enemy)
        {
            Clear("請進入 PvE 戰鬥並選取存活的目標。");
            return;
        }

        var job = player.ClassJob.RowId;
        using var aoe = XaiverOffensiveAoeGuard.Begin(player, enemy);
        area = area && XaiverOffensiveAoeGuard.AreaRoute(job, player.Level);
        var key = (job, enemy.GameObjectId, area);
        var now = Environment.TickCount64;
        if (!automatic && key == identity && now < refreshAt)
            return;
        ResetActions();
        identity = key;
        refreshAt = now + 150;

        var manager = ActionManager.Instance();
        if (manager == null)
        {
            Clear("目前無法取得技能就緒狀態。");
            return;
        }

        var catalog = Catalog(job);
        if (XaiverTeachingForecast.Active)
        {
            var reference = job == Bard ? Resolve(manager, catalog, "Heavy Shot", "Burst Shot") :
                Resolve(manager, catalog, "Cascade");
            if (XaiverTeachingForecast.Gcd && !XaiverTeachingForecast.NextGcd(manager, reference)) return;
        }

        if (job == Bard)
            ReadBard(manager, catalog, enemy, area, player.Level, player.EntityId, automatic);
        else
        {
            // A manually started Improvisation is a channel, not an invitation
            // to resume a normal GCD. Preserve it without auto-starting/ending.
            if (HasActiveDancerImprovisation(player))
            {
                Clear("即興表演進行中，保留手動引導。");
                return;
            }
            var quick = Plugin.DancerQuickOptions;
            var distance = DistanceTo(player, enemy);
            // The old dancer-only bypass is superseded by the shared permission.
            // It cannot re-enable dedicated area attacks while the common switch is off.
            var opening = automatic && dancerEncounterAt >= 0 &&
                XaiverDancerQuickPolicy.InOpener(now - dancerEncounterAt);
            ReadDancer(manager, catalog, enemy.GameObjectId, area, distance, automatic, quick, opening);
        }

        static float DistanceTo(IPlayerCharacter actor, IBattleNpc npc) =>
            Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(npc.Position.X, npc.Position.Z)) - Math.Max(0, npc.HitboxRadius);
    }

    internal static bool HasActiveDancerImprovisation(IPlayerCharacter actor) =>
        actor.ClassJob.RowId == Dancer && actor.StatusList.Any(status =>
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(status.StatusId, status.SourceId,
                actor.EntityId, status.RemainingTime));

    private unsafe void ReadBard(ActionManager* manager, Dictionary<string, uint> actions, IBattleNpc enemy, bool area, uint level, uint source, bool automatic)
    {
        var gauge = Plugin.JobGauges.Get<BRDGauge>();
        var seconds = gauge.SongTimer / 1000d;
        if (gauge.SoulVoice > 100 || gauge.Repertoire > 4 || seconds is < 0 or > 45)
        {
            Clear("吟遊詩人量譜超出支援範圍。");
            return;
        }
        Gauge = $"靈魂之聲 {gauge.SoulVoice}/100・詩心 {gauge.Repertoire} · {UiZhTw.Label(gauge.Song.ToString())} {seconds:F1} 秒";

        var target = enemy.GameObjectId;
        var options = automatic ? Plugin.BardQuickOptions : XaiverBardQuickPolicy.Defaults;
        var (gcd, weave, remaining, shortGcd) = GetWindow(manager, actions, "Heavy Shot", "Burst Shot");
        var labels = new Dictionary<XaiverBardAction, Candidate>();
        Add(XaiverBardAction.SingleFiller, "Heavy Shot", "Burst Shot");
        Add(XaiverBardAction.AreaFiller, "Quick Nock", "Ladonsbite");
        Add(XaiverBardAction.SingleProc, "Straight Shot", "Refulgent Arrow");
        Add(XaiverBardAction.AreaProc, "Wide Volley", "Shadowbite");
        Add(XaiverBardAction.ApexArrow, "Apex Arrow");
        if (HasOwnStatus(2692) &&
            TryReadyProc(manager, actions, target, "Apex Arrow", "Blast Arrow", requiresReplacement: true) is { } blast)
            labels[XaiverBardAction.BlastArrow] = blast;
        Add(XaiverBardAction.PitchPerfect, "Pitch Perfect");
        if (level >= 92)
            Add(XaiverBardAction.SingleCharge, "Heartbreak Shot", "Bloodletter");
        else
            Add(XaiverBardAction.SingleCharge, "Bloodletter");
        Add(XaiverBardAction.AreaCharge, "Rain of Death");

        if (automatic)
        {
            Add(XaiverBardAction.PoisonBite, "Venomous Bite", "Caustic Bite");
            Add(XaiverBardAction.WindBite, "Windbite", "Stormbite");
            Add(XaiverBardAction.IronJaws, "Iron Jaws");
            Add(XaiverBardAction.WanderersMinuet, "The Wanderer's Minuet");
            Add(XaiverBardAction.MagesBallad, "Mage's Ballad");
            Add(XaiverBardAction.ArmysPaeon, "Army's Paeon");
            Add(XaiverBardAction.BattleVoice, "Battle Voice");
            if (!options.Has(XaiverBardQuickOption.HoldPersonalBurst))
                Add(XaiverBardAction.RagingStrikes, "Raging Strikes");
            Add(XaiverBardAction.RadiantFinale, "Radiant Finale");
            if (!options.Has(XaiverBardQuickOption.HoldPersonalBurst))
                Add(XaiverBardAction.Barrage, "Barrage");
            Add(XaiverBardAction.EmpyrealArrow, "Empyreal Arrow");
            Add(XaiverBardAction.Sidewinder, "Sidewinder");
            // These proc weaponskills are separate actions. Their own status and readiness, not
            // the appearance of the granting buff on the hotbar, control their availability.
            if (HasOwnStatus(3862) &&
                TryReadyProc(manager, actions, target, "Barrage", "Resonant Arrow", requiresReplacement: false) is { } resonant)
                labels[XaiverBardAction.ResonantArrow] = resonant;
            if (HasOwnStatus(3863) &&
                TryReadyProc(manager, actions, target, "Radiant Finale", "Radiant Encore", requiresReplacement: false) is { } encore)
                labels[XaiverBardAction.RadiantEncore] = encore;
        }
        GcdWindow = gcd;
        GcdRemaining = remaining;
        ShortGcd = shortGcd || XaiverRangedAutoPolicy.IsBardFullPaeonCycle(gauge.Song.ToString(), seconds, gauge.Repertoire);
        // Use the actionable shared-charge row in the live client, not a base
        // row that may have been replaced by a level trait or the other AoE skill.
        var chargedRow = labels.TryGetValue(XaiverBardAction.SingleCharge, out var singleCharge) ? singleCharge.Row :
            labels.TryGetValue(XaiverBardAction.AreaCharge, out var areaCharge) ? areaCharge.Row : 0;
        var maxCharges = chargedRow != 0 ? (int)ActionManager.GetMaxCharges(chargedRow, level) : 0;
        var charges = chargedRow != 0 ? (int)manager->GetCurrentCharges(chargedRow) : 0;
        var atChargeCap = maxCharges > 0 && charges == maxCharges;
        var chargeCappingSoon = automatic && !atChargeCap && chargedRow != 0 &&
            XaiverBardChargePolicy.ShouldSpendBeforeCap(charges, maxCharges,
                ReadSharedChargeTimeUntilFull(manager, chargedRow));
        var ready = new HashSet<XaiverBardAction>(labels.Keys);
        // Native cooldown reads matter only for the default catch-up from an
        // active Paeon. Manual song overrides never consult this forecast.
        var sampleCatchup = automatic && gauge.Song.ToString() == "ArmysPaeon" && level >= 52 &&
            options.Has(XaiverBardQuickOption.AlignMinuet) && Plugin.TimelinePlayback.SongOverride is null &&
            Plugin.BardSongOrder == 0 && Plugin.BardSongDurations.Normalize() == XaiverBardSongDurations.Default;
        var nextSong = automatic
            ? XaiverRangedAutoPolicy.SongTransition(gauge.Song.ToString(), gauge.LastSong.ToString(), seconds, ready,
                Plugin.BardSongDurations, allowDefaultCatchup: options.Has(XaiverBardQuickOption.AlignMinuet) &&
                    Plugin.TimelinePlayback.SongOverride is null, orderIndex: Plugin.BardSongOrder,
                paeonRecastRemaining: sampleCatchup ? ReadVerifiedSongRecast(manager, actions, "Army's Paeon", 116) : null,
                balladRecastRemaining: sampleCatchup ? ReadVerifiedSongRecast(manager, actions, "Mage's Ballad", 114) : null,
                effectiveLevel: level)
            : XaiverBardAction.None;
        // HP is an explicit preview heuristic, not an estimate of encounter lifetime.
        var allowDots = automatic && enemy.MaxHp != 0 && (double)enemy.CurrentHp / enemy.MaxHp >= 0.3 &&
            rowsHaveBothBites();
        var voiceSeconds = SelfSeconds(141);
        var voiceActive = voiceSeconds is > 0;
        var observedAt = Environment.TickCount64;
        if (automatic && !Plugin.IsTeachingProbe)
        {
            if (voiceSeconds is > 0)
            {
                var end = observedAt + (long)(voiceSeconds.Value * 1000);
                if (end > bardVoiceEndAt + 1_000)
                    bardDotsRefreshedInVoice = false;
                bardVoiceEndAt = Math.Max(bardVoiceEndAt, end);
            }
            else if (observedAt >= bardVoiceEndAt)
                bardDotsRefreshedInVoice = false;
        }
        var voiceReady = ready.Contains(XaiverBardAction.BattleVoice);
        var voiceDue = automatic && !voiceActive &&
            (voiceReady || CoolingReadyWithin(manager, actions, "Battle Voice", 15));
        var burst = HasOwnStatus(125) || voiceActive || HasOwnStatus(2722);
        // A positive Hawk's Eye observation protects the existing proc independently of
        // a transient native GetActionStatus read during the shared GCD. This is only
        // an additional Barrage veto; the chosen GCD still needs all native gates.
        var observedHawkCanSpend = automatic && SelfSeconds(3861) is > 0 &&
            (HasLegalHawkSpender("Straight Shot", "Refulgent Arrow", 2,70) ||
                area && HasLegalHawkSpender("Wide Volley", "Shadowbite",25,72));
        var plan = XaiverRangedRotation.EvaluateBard(true, true, area, gcd, weave, burst,
            gauge.SoulVoice, gauge.Repertoire, atChargeCap, ready,
            new XaiverBardMaintenance(allowDots ? OwnSeconds(124, 1200) : null, allowDots ? OwnSeconds(129, 1201) : null,
                allowDots, seconds, nextSong,
                MidcycleApexWindow: automatic && actions.TryGetValue("Blast Arrow", out var blastRow) && Plugin.AllowsSkill(blastRow) &&
                    XaiverRangedAutoPolicy.IsBardMidcycleApexWindow(gauge.Song.ToString(), seconds, level,
                        ready.Contains(XaiverBardAction.BattleVoice) ||
                        CoolingReadyWithin(manager, actions, "Battle Voice", 25)),
                SharedChargeCappingSoon: chargeCappingSoon,
                ResonantSeconds: SelfSeconds(3862), EncoreSeconds: SelfSeconds(3863),
                GcdSeconds: GcdPeriodSeconds(),
                ClearHawksEye: options.Has(XaiverBardQuickOption.ClearHawksEye) && HasOwnStatus(3861),
                SpendUnpooledCharges: !options.Has(XaiverBardQuickOption.PoolHeartbreak),
                PrioritizeSongTransition: automatic && nextSong == XaiverBardAction.WanderersMinuet,
                LastPitchWeaveBeforeSongEnds: automatic && weave && seconds is > 0 and <= 1.5 &&
                    (seconds <= .85 || ShortGcd || !XaiverWeaveBudget.CanFitTwo(remaining)),
                HoldFinaleForBattleVoice: voiceDue,
                PoolApexForBattleVoice: voiceDue,
                RefreshDotsInBattleVoice: automatic && voiceActive && !bardDotsRefreshedInVoice,
                HawkSpenderAfterRecast: automatic && weave &&
                    HasOwnStatus(3861) && (CanClearHawkAfterRecast("Straight Shot", "Refulgent Arrow") ||
                        area && CanClearHawkAfterRecast("Wide Volley", "Shadowbite")),
                SyncedBarrageActive: automatic && level is >= 38 and < 100 && HasOwnStatus(128),
                SyncedApexWithoutBlast: automatic && XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(level),
                ObservedHawksEyeCanSpend: observedHawkCanSpend));
        var utility = automatic && weave ? FindBardUtility() : null;
        SetActions(labels.GetValueOrDefault(plan.Gcd), utility ?? labels.GetValueOrDefault(plan.OffGcd));

        Candidate? FindBardUtility()
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } bard) return null;
            if (level >= 35 && options.Has(XaiverBardQuickOption.AutoPaean))
            {
                var plan = Dispel.Find(manager, Bard);
                if (plan.Target != 0 && TryReady(manager, actions, plan.Target, false, "The Warden's Paean", "the Warden's Paean")
                    is { Row: XaiverDispelPolicy.Paean } paean)
                    return paean with { Cleanse = plan };
            }

            if (level >= 66 && options.Has(XaiverBardQuickOption.AutoMinne))
            {
                var someoneNeedsHealing = XaiverBardQuickPolicy.BenefitsFromMinne(bard.CurrentHp, bard.MaxHp);
                for (var i = 0; !someoneNeedsHealing && i < Math.Min(Plugin.PartyList.Length, 8); ++i)
                    if (Plugin.PartyList[i]?.GameObject is IBattleChara member &&
                        XaiverBardQuickPolicy.BenefitsFromMinne(member.CurrentHp, member.MaxHp))
                    {
                        var distance = Vector3.DistanceSquared(bard.Position, member.Position);
                        someoneNeedsHealing = float.IsFinite(distance) && distance <= 30 * 30;
                    }
                if (someoneNeedsHealing)
                    return TryReady(manager, actions, NoExplicitTarget, false, "Nature's Minne");
            }
            return null;
        }

        bool HasOwnStatus(uint status) => Plugin.ObjectTable.LocalPlayer is { } bard &&
            bard.StatusList.Any(s => s.SourceId == source && s.StatusId == status && s.RemainingTime > 0);
        double? SelfSeconds(uint status) => Plugin.ObjectTable.LocalPlayer is { } bard
            ? bard.StatusList.Where(s => s.SourceId == source && s.StatusId == status &&
                    float.IsFinite(s.RemainingTime) && s.RemainingTime is > 0 and <= 45)
                .Select(s => (double?)s.RemainingTime).Max()
            : null;
        double? GcdPeriodSeconds()
        {
            if (!actions.TryGetValue("Heavy Shot", out var baseRow)) return null;
            var row = manager->GetAdjustedActionId(baseRow);
            if (row == 0) return null;
            var milliseconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, row);
            return milliseconds is > 0 and <= 4000 ? milliseconds / 1000d : null;
        }
        bool HasLegalHawkSpender(string baseName, string learned, uint minimum, uint upgradeMinimum)
        {
            if (level < minimum || !actions.TryGetValue(baseName, out var root)) return false;
            var adjusted = manager->GetAdjustedActionId(root);
            if (adjusted != root &&
                (level < upgradeMinimum || !actions.TryGetValue(learned, out var learnedRow) || adjusted != learnedRow))
                return false;
            var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);
            // Only exact learned native form, enabled lane and legal target/geometry
            // can hold Barrage. A positive Hawk status is not permission to cast.
            return adjusted != 0 && Plugin.AllowsSkill(root, adjusted) &&
                XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim) &&
                !XaiverNativeHostileRange.ConfirmedVeto(adjusted, aim);
        }
        bool CanClearHawkAfterRecast(string baseName, string learned)
        {
            foreach (var name in new[] { baseName, learned })
            {
                if (!actions.TryGetValue(name, out var row)) continue;
                var adjusted = manager->GetAdjustedActionId(row);
                if (adjusted != actions.GetValueOrDefault(baseName) && adjusted != actions.GetValueOrDefault(learned))
                    continue;
                var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);
                if (adjusted != 0 && Plugin.AllowsSkill(row, adjusted) &&
                    XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim) &&
                    manager->GetActionStatus(ActionType.Action, adjusted, aim, false) == 0)
                    return true;
            }
            return false;
        }
        bool rowsHaveBothBites() => (actions.ContainsKey("Venomous Bite") || actions.ContainsKey("Caustic Bite")) &&
                                    (actions.ContainsKey("Windbite") || actions.ContainsKey("Stormbite"));
        double OwnSeconds(uint basic, uint upgraded) => enemy.StatusList
            .Where(s => s.SourceId == source && (s.StatusId == basic || s.StatusId == upgraded) &&
                   float.IsFinite(s.RemainingTime) && s.RemainingTime > 0)
            .Select(s => Math.Min(45, (double)s.RemainingTime)).DefaultIfEmpty(0).Max();

        void Add(XaiverBardAction kind, params string[] names)
        {
            if (!area && kind is (XaiverBardAction.AreaFiller or XaiverBardAction.AreaProc or XaiverBardAction.AreaCharge))
                return;
            var charged = kind is XaiverBardAction.SingleCharge or XaiverBardAction.AreaCharge;
            var destination = kind is XaiverBardAction.WanderersMinuet or XaiverBardAction.MagesBallad or XaiverBardAction.ArmysPaeon
                or XaiverBardAction.Barrage or XaiverBardAction.BattleVoice or XaiverBardAction.RagingStrikes or XaiverBardAction.RadiantFinale
                ? NoExplicitTarget : target;
            if (TryReady(manager, actions, destination, charged, names) is { } label)
                labels[kind] = label;
        }
    }

    private unsafe void ReadDancer(ActionManager* manager, Dictionary<string, uint> actions, ulong target, bool area, float distance, bool automatic, XaiverDancerQuickOption quick, bool opening)
    {
        var gauge = Plugin.JobGauges.Get<DNCGauge>();
        bool Has(XaiverDancerQuickOption option) => (quick & option) != 0;
        var allowStandard = !Has(XaiverDancerQuickOption.NoStandard);
        if (gauge.Esprit > 100 || gauge.Feathers > 4)
        {
            Clear("舞者量譜超出支援範圍。");
            return;
        }
        Gauge = $"伶俐 {gauge.Esprit}/100・幻扇 {gauge.Feathers}/4";
        if (gauge.IsDancing)
        {
            Gcd = "正在跳舞，依遊戲內舞步量譜操作。";
            OffGcd = "—";
            if (!automatic || manager->ActionQueued ||
                !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0)
                return;
            var finish = FindAdjustedFinish(manager, actions);
            if (finish is { } result && XaiverRangedAutoPolicy.MayFinishDance(result.Name, gauge.CompletedSteps))
            {
                // A verified completed dance waits for a target in finish range; it must not
                // substitute another step after the complete sequence.
                if (XaiverRangedAutoPolicy.TargetInDanceFinishRange(distance))
                    SetActions(result, default);
                else
                    Gcd = "舞步已完成，等待目標進入終結技範圍。";
                return;
            }
            var next = (uint)gauge.NextStep;
            // Steps themselves are self-only and deal no damage. Keep advancing verified steps
            // during temporary range changes, but still require the outer PvE battle/target gate.
            if (next != 0)
            {
                foreach (var name in new[] { "Emboite", "Entrechat", "Jete", "Pirouette" })
                {
                    var observed = FindVerifiedStep(manager, next, name);
                    if (observed is { } step)
                    {
                        SetActions(step, default);
                        return;
                    }
                }
            }
            return;
        }

        var (gcd, weave, remaining, shortGcd) = GetWindow(manager, actions, "Cascade");
        var labels = new Dictionary<XaiverDancerAction, Candidate>();
        var previous = manager->Combo.Timer > 0 ? manager->Combo.Action : 0;
        Add(XaiverDancerAction.SingleCombo, target,
            previous != 0 && previous == actions.GetValueOrDefault("Cascade") ? ["Fountain", "Cascade"] : ["Cascade"]);
        Add(XaiverDancerAction.AreaCombo, NoExplicitTarget,
            previous != 0 && previous == actions.GetValueOrDefault("Windmill") ? ["Bladeshower", "Windmill"] : ["Windmill"]);
        var symmetry = ActiveProcSeconds(2693, 3017);
        var flow = ActiveProcSeconds(2694, 3018);
        if (symmetry is > 0 && (flow == 0 || symmetry < flow))
        {
            Add(XaiverDancerAction.SingleProc, target, "Reverse Cascade", "Fountainfall");
            Add(XaiverDancerAction.AreaProc, NoExplicitTarget, "Rising Windmill", "Bloodshower");
        }
        else
        {
            Add(XaiverDancerAction.SingleProc, target, "Fountainfall", "Reverse Cascade");
            Add(XaiverDancerAction.AreaProc, NoExplicitTarget, "Bloodshower", "Rising Windmill");
        }
        if (Plugin.SavedJobOptionConfiguration?.DancerAutoSaberDance != false)
            Add(XaiverDancerAction.SaberDance, target, "Saber Dance");
        if (ActiveProcSeconds(3869) > 0)
            Add(XaiverDancerAction.DanceOfTheDawn, target, "Dance of the Dawn");
        if (!automatic || XaiverRangedAutoPolicy.TargetInDanceFinishRange(distance))
        {
            if (allowStandard)
                Add(XaiverDancerAction.StandardStep, NoExplicitTarget, "Standard Step");
            if (automatic) Add(XaiverDancerAction.TechnicalStep, NoExplicitTarget, "Technical Step");
        }
        if (ActiveProcSeconds(2698) > 0) Add(XaiverDancerAction.Tillana, NoExplicitTarget, "Tillana");
        if (ActiveProcSeconds(2700) > 0) Add(XaiverDancerAction.StarfallDance, target, "Starfall Dance");
        if (ActiveProcSeconds(3867) > 0) Add(XaiverDancerAction.LastDance, target, "Last Dance");
        if (allowStandard && ActiveProcSeconds(3868) > 0) Add(XaiverDancerAction.FinishingMove, NoExplicitTarget, "Finishing Move");
        if (!Has(XaiverDancerQuickOption.NoFanDance))
        {
            Add(XaiverDancerAction.FanDance, target, "Fan Dance");
            Add(XaiverDancerAction.FanDanceII, NoExplicitTarget, "Fan Dance II");
            Add(XaiverDancerAction.FanDanceIII, target, "Fan Dance III");
            Add(XaiverDancerAction.FanDanceIV, target, "Fan Dance IV");
        }

        var technicalActive = ActiveProcSeconds(1822) > 0;
        var devilmentActive = ActiveProcSeconds(1825) > 0;
        var devilmentExpected = false;
        var overwritesFlourish = false;
        var technicalApproaching = false;
        var standaloneFlourish = false;
        if (automatic)
        {
            // Do not wait for Devilment if its skill is disabled, unavailable at this level, or
            // plausibly out of sync. Expect only a ready or imminently ready weave after Technical.
            var local = Plugin.ObjectTable.LocalPlayer;
            var technicalKnown = actions.TryGetValue("Technical Step", out var step) && step == 15998;
            var technicalEnabled = technicalKnown && Plugin.AllowsSkill(step);
            var technicalQuestUnlocked = technicalKnown ? ReadDancerTechnicalQuestUnlock(step) : null;
            var technicalUnavailable = local != null && XaiverRangedAutoPolicy.DancerTechnicalUnavailable(
                local.Level, XaiverSkillPanel.DanceSequenceEnabled(true), technicalKnown,
                technicalEnabled, technicalQuestUnlocked);
            if (local != null && (technicalActive || technicalUnavailable))
                Add(XaiverDancerAction.Devilment, NoExplicitTarget, "Devilment");
            devilmentExpected = technicalActive && !devilmentActive &&
                (labels.ContainsKey(XaiverDancerAction.Devilment) || CoolingReadyWithin(manager, actions, "Devilment", 2.5f));
            overwritesFlourish = ActiveProcSeconds(3017, 3018, 1820, 2699, 3868) > 0;
            // Briefly hold a new Standard dance or Flourish when Technical can actually start
            // soon. Missing/disabled/level-synced actions and unusable range must not create a hold.
            technicalApproaching = !technicalActive && !technicalUnavailable && local is { Level: >= 70 } &&
                XaiverRangedAutoPolicy.TargetInDanceFinishRange(distance) && XaiverSkillPanel.DanceSequenceEnabled(true) &&
                ActionReadyWithin(manager, actions, "Technical Step", NoExplicitTarget, 4);
            standaloneFlourish = local is not null && Plugin.StandaloneSixtyMember(38,16013,local.Level);
            if (!Has(XaiverDancerQuickOption.NoFlourish) || standaloneFlourish)
                Add(XaiverDancerAction.Flourish, NoExplicitTarget, "Flourish");
        }

        double ActiveProcSeconds(params uint[] statuses) =>
            Plugin.ObjectTable.LocalPlayer is { } dancer
                ? dancer.StatusList.Where(s => s.SourceId == dancer.EntityId && statuses.Contains(s.StatusId) &&
                        float.IsFinite(s.RemainingTime) && s.RemainingTime > 0)
                    .Select(s => (double)s.RemainingTime).DefaultIfEmpty(0).Min()
                : 0;

        double SelectedProcSeconds(XaiverDancerAction kind) => labels.GetValueOrDefault(kind).Name switch
        {
            "Reverse Cascade" or "Rising Windmill" => symmetry,
            "Fountainfall" or "Bloodshower" => flow,
            _ => 0,
        };

        GcdWindow = gcd;
        GcdRemaining = remaining;
        ShortGcd = shortGcd;
        // Technical Step can be used without already being in burst. Resource spending follows
        // the player's observed Technical Finish (1822) or Devilment (1825), not a ready dance.
        var burst = technicalActive || devilmentActive;
        var procSeconds = gcd || weave ? new Dictionary<XaiverDancerAction, double>
        {
            [XaiverDancerAction.SingleProc] = SelectedProcSeconds(XaiverDancerAction.SingleProc),
            [XaiverDancerAction.AreaProc] = SelectedProcSeconds(XaiverDancerAction.AreaProc),
            [XaiverDancerAction.Tillana] = ActiveProcSeconds(2698),
            [XaiverDancerAction.StarfallDance] = ActiveProcSeconds(2700),
            [XaiverDancerAction.LastDance] = ActiveProcSeconds(3867),
            [XaiverDancerAction.FinishingMove] = ActiveProcSeconds(3868),
            [XaiverDancerAction.DanceOfTheDawn] = ActiveProcSeconds(3869),
        } : null;
        var expiringCombo = XaiverDancerAction.None;
        // A ready starter under the same intent is not a combo finisher. Compare the
        // exact native finisher to the observed timer and the next ordinary GCD.
        if ((gcd || weave) && previous != 0 && actions.TryGetValue("Cascade", out var cascadeRow))
        {
            var gcdMs = ActionManager.GetAdjustedRecastTime(ActionType.Action, cascadeRow);
            if (gcdMs is > 0 and <= 4000 && float.IsFinite(manager->Combo.Timer) &&
                manager->Combo.Timer > 0 && manager->Combo.Timer <= gcdMs / 1000f + .2f)
            {
                if (area && labels.GetValueOrDefault(XaiverDancerAction.AreaCombo).Name == "Bladeshower")
                    expiringCombo = XaiverDancerAction.AreaCombo;
                else if (!area && labels.GetValueOrDefault(XaiverDancerAction.SingleCombo).Name == "Fountain")
                    expiringCombo = XaiverDancerAction.SingleCombo;
            }
        }
        var ready = new HashSet<XaiverDancerAction>(labels.Keys);
        var timing = new XaiverDancerTiming(devilmentExpected, overwritesFlourish, procSeconds, technicalApproaching,
            StandardFinishMissingBeforeBurst: automatic && !technicalActive && ActiveProcSeconds(1821) == 0,
            DevilmentUnavailableAtLevel: Plugin.ObjectTable.LocalPlayer is { Level: < 62 },
            ThreefoldFanDanceActive: ActiveProcSeconds(1820) > 0 &&
                Plugin.ObjectTable.LocalPlayer is { Level: >= 66 } &&
                actions.TryGetValue("Fan Dance III", out var fanThree) && Plugin.AllowsSkill(fanThree),
            ExpiringCombo: expiringCombo,
            SaberDanceThreshold: Plugin.SavedJobOptionConfiguration?.DancerSaberDanceThreshold ?? 0,
            FlourishStandaloneAllowed: standaloneFlourish);
        var plan = XaiverRangedRotation.EvaluateDancer(true, true, area, gcd, weave, burst,
            gauge.Esprit, gauge.Feathers, false, XaiverDancerAction.None, ready,
            allowTechnicalStep: automatic, timing: timing, quick: quick, opening: opening);
        SetActions(labels.GetValueOrDefault(plan.Gcd), labels.GetValueOrDefault(plan.OffGcd));

        // Separate read-only selection while the ordinary GCD is still running:
        // reuse the exact currently native-ready candidates, not future recasts.
        // A boundary where a proc may become urgent or Standard may expire makes
        // this preparation uncertain. In that case skip automatic medicine for
        // this burst: Technical Finish itself is already damage.
        if (automatic && !gcd && weave && !XaiverTeachingForecast.Active &&
            actions.TryGetValue("Technical Step", out var technicalRow) &&
            XaiverRangedAutoPolicy.TargetInDanceFinishRange(distance) &&
            ExactTechnicalPreparationReady(manager, technicalRow, NoExplicitTarget, out var exactRemaining))
        {
            // The independent Technical recast is already ready. Only the
            // currently observed shared GCD blocks it; do not add this candidate
            // to the normal GCD set or send a Step during that shared lock.
            var technical = new Candidate(technicalRow, NoExplicitTarget, "Technical Step", false);
            var preparationReady = new HashSet<XaiverDancerAction>(ready) { XaiverDancerAction.TechnicalStep };
            var selected = XaiverRangedRotation.EvaluateDancer(true, true, area, true, false, burst,
                gauge.Esprit, gauge.Feathers, false, XaiverDancerAction.None, preparationReady,
                allowTechnicalStep: automatic, timing: timing, quick: quick, opening: opening).Gcd;
            var competingBoundary = (!Has(XaiverDancerQuickOption.NoStandard) &&
                !Has(XaiverDancerQuickOption.ForceTechnical) && !Has(XaiverDancerQuickOption.PreferTechnical) &&
                ActiveProcSeconds(1821) <= remaining) ||
                new uint[] { 2693, 2694, 3017, 3018, 2698, 2700, 3867, 3868, 3869 }
                    .Any(id => ActiveProcSeconds(id) is var seconds && seconds > 0 && seconds <= remaining + 3);
            if (XaiverRangedAutoPolicy.MayPrepareDancerTechnicalMedicine(selected, technical.Row, true,
                gauge.IsDancing, false, gcd, shortGcd, 0, exactRemaining, competingBoundary))
                DancerMedicineGcd = technical;
        }

        void Add(XaiverDancerAction kind, ulong onTarget, params string[] names)
        {
            if (!area && kind is (XaiverDancerAction.AreaCombo or XaiverDancerAction.AreaProc or XaiverDancerAction.FanDanceII))
                return;
            // Confirmed self-circle AoE uses the local cohort, not the distance to
            // the selected anchor. Keep ordinary dance-finisher range protections.
            var dedicatedSelfArea = area && kind is (XaiverDancerAction.AreaCombo or XaiverDancerAction.AreaProc or XaiverDancerAction.FanDanceII);
            if (automatic && onTarget == NoExplicitTarget && !dedicatedSelfArea &&
                kind is not (XaiverDancerAction.Devilment or XaiverDancerAction.Flourish) &&
                (!float.IsFinite(distance) ||
                distance > (kind is XaiverDancerAction.StandardStep or XaiverDancerAction.TechnicalStep or
                    XaiverDancerAction.FinishingMove or XaiverDancerAction.Tillana ? 15 : 5))) return;
            if (automatic && kind is XaiverDancerAction.StandardStep or XaiverDancerAction.TechnicalStep &&
                !XaiverSkillPanel.DanceSequenceEnabled(kind == XaiverDancerAction.TechnicalStep)) return;
            var parent = kind switch
            {
                XaiverDancerAction.Tillana => "Technical Step",
                XaiverDancerAction.FinishingMove => "Standard Step",
                XaiverDancerAction.DanceOfTheDawn => "Saber Dance",
                _ => null,
            };
            var candidate = parent is not null
                ? TryReadyProc(manager, actions, onTarget, parent, names[0], requiresReplacement: true)
                : TryReady(manager, actions, onTarget, false, names);
            if (candidate is { } label)
                labels[kind] = label;
        }
    }

    private Dictionary<string, uint> Catalog(uint job)
    {
        if (!catalogs.TryGetValue(job, out var result))
        {
            result = LoadCatalog(job);
            catalogs.Add(job, result);
        }
        return result;
    }

    internal bool HasStarter(uint job)
    {
        if (XaiverRotationEngine.FindPve(job) is not { Adapter: XaiverPveAdapterKind.Ranged } rules)
            return false;
        // A preview may have sampled a partial sheet. An explicit new start
        // revalidates instead of reusing an incomplete catalog until reload.
        catalogs.Remove(job);
        return Catalog(job).ContainsKey(rules.StarterAction);
    }

    private static Dictionary<string, uint> LoadCatalog(uint job)
    {
        var result = new Dictionary<string, uint>(StringComparer.Ordinal);
        if (XaiverRotationEngine.FindPve(job) is not { Adapter: XaiverPveAdapterKind.Ranged } rules)
            return result;
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var action in XaiverLocalActionRows.KnownPveRows())
        {
            var extraName = (job, action.RowId) switch
            {
                (Bard, 3559) => "the Wanderer's Minuet", (Bard, 25784) => "Blast Arrow",
                (Bard, 36974) => "Wide Volley", (Bard, 36976) => "Resonant Arrow", (Bard, 36977) => "Radiant Encore",
                (Dancer, 25790) => "Tillana", (Dancer, 25792) => "Starfall Dance",
                (Dancer, 36983) => "Last Dance", (Dancer, 36984) => "Finishing Move",
                (Dancer, 36985) => "Dance of the Dawn",
                _ => null
            };
            if (extraName is not null)
            {
                var category = (job, action.RowId) switch
                {
                    (Bard, 36974) => ArcherBardCategory,
                    (Bard, _) => BardCategory,
                    _ => DancerCategory,
                };
                if (!action.IsPvP && action.ClassJobCategory.RowId == category && XaiverLocalActionRows.Key(action) == extraName)
                {
                    // English Action names are case-sensitive; the client actually spells this
                    // with a lowercase article. Keep the existing display/decision name.
                    result[action.RowId == 3559 ? "The Wanderer's Minuet" : extraName] = action.RowId;
                }
                continue;
            }
            if (action.IsPvP || (action.ClassJob.RowId != job && action.ClassJob.RowId != rules.BaseJobRow))
                continue;
            if (XaiverLocalActionRows.Key(action) is not { } name) continue;
            if (!result.TryAdd(name, action.RowId))
                ambiguous.Add(name);
        }
        foreach (var name in ambiguous)
            result.Remove(name);
        return result;
    }

    private static unsafe uint Resolve(ActionManager* manager, Dictionary<string, uint> actions, params string[] names)
    {
        foreach (var name in names)
        {
            if (!actions.TryGetValue(name, out var row))
                continue;
            var adjusted = manager->GetAdjustedActionId(row);
            foreach (var known in names)
                if (actions.TryGetValue(known, out var allowed) && adjusted == allowed)
                    return adjusted;
        }
        return 0;
    }

    private static unsafe Candidate? TryReadyProc(ActionManager* manager, Dictionary<string, uint> actions,
        ulong target, string parentName, string procName, bool requiresReplacement)
    {
        if (!actions.TryGetValue(parentName, out var parent) || !actions.TryGetValue(procName, out var proc) ||
            !Plugin.AllowsSkill(parent, proc) ||
            (requiresReplacement && manager->GetAdjustedActionId(parent) != proc) ||
            (manager->GetActionStatus(ActionType.Action, proc, target) != 0 &&
             !XaiverTeachingForecast.Ready(manager, proc, target) &&
             !XaiverOrdinaryGcdQueue.RangedSelectionReady(manager, proc, target)))
            return null;
        return new Candidate(proc, target, procName, false);
    }

    private static unsafe Candidate? TryReady(ActionManager* manager, Dictionary<string, uint> actions,
        ulong target, bool charged, params string[] names)
    {
        // Proc alternatives can map to different actions. Check each known family member.
        foreach (var name in names)
        {
            if (!actions.TryGetValue(name, out var row))
                continue;
            var adjusted = manager->GetAdjustedActionId(row);
            if (!Plugin.AllowsSkill(row, adjusted) || !XaiverOffensiveAoeGuard.CandidateAllowed(adjusted)) continue;
            foreach (var known in names)
            {
                if (!actions.TryGetValue(known, out var allowed) || adjusted != allowed)
                    continue;
                var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);
                if (IsCandidateReady(manager, adjusted, aim, charged) ||
                    XaiverNativeHostileRange.OrdinaryGcdAllows(adjusted, aim) &&
                    XaiverOrdinaryGcdQueue.RangedSelectionReady(manager, adjusted, aim))
                    return new(adjusted, aim, known, charged);
            }
        }
        return null;
    }

    internal static unsafe bool IsCandidateReady(ActionManager* manager, uint row, ulong target, bool charged)
    {
        // The standard native result is authoritative even if the charge counter lags.
        // A verified partial charge can ignore only recast, never targeting or other game checks.
        if (XaiverTeachingForecast.Ready(manager, row, target)) return true;
        if (!XaiverNativeHostileRange.OrdinaryGcdAllows(row,target)) return false;
        var nativeStatus = manager->GetActionStatus(ActionType.Action, row, target);
        if (nativeStatus == 0 || charged && manager->GetCurrentCharges(row) > 0 &&
            manager->GetActionStatus(ActionType.Action, row, target, false) == 0) return true;
        XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeNotReady, row, nativeStatus);
        return false;
    }

    internal static unsafe bool ExactTechnicalPreparationReady(ActionManager* manager, uint row, ulong target,
        out float remaining)
    {
        remaining = 0;
        if (row != 15998 || target != NoExplicitTarget || !Plugin.AllowsSkill(row) ||
            !XaiverOffensiveAoeGuard.CandidateAllowed(row) ||
            !XaiverSkillPanel.DanceSequenceEnabled(true) || manager->GetAdjustedActionId(row) != row ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            manager->GetActionStatus(ActionType.Action, row, target, false) != 0)
            return false;
        // The pinned game's Technical Step has independent primary and global
        // additional cooldown groups. Read both from the client. Ignore only the
        // currently running global GCD, never the independent 120s recast.
        const int sharedGcdGroup = 57;
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var additional = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (primary < 0 || primary == sharedGcdGroup || additional != sharedGcdGroup)
            return false;
        var own = manager->GetRecastGroupDetail(primary);
        var shared = manager->GetRecastGroupDetail(sharedGcdGroup);
        if (own == null || shared == null ||
            XaiverRangedAutoPolicy.ReadDancerTechnicalPreparationWindow(row, true, primary, additional,
                own->IsActive, shared->IsActive, shared->Total, shared->Elapsed) is not float measured)
            return false;
        remaining = measured;
        return true;
    }

    // Only a positively verified quest-lock is treated as unavailable. A missing
    // UI snapshot is not permission to desynchronize a learned Technical Step.
    private static unsafe bool? ReadDancerTechnicalQuestUnlock(uint row)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (row != 15998 || !sheet.TryGetRow(row, out var action) || action.IsPvP ||
            action.ClassJobCategory.RowId != DancerCategory || XaiverLocalActionRows.Key(action) != "Technical Step")
            return null;
        var link = action.UnlockLink.RowId;
        if (link == 0) return true;
        var ui = UIState.Instance();
        return ui == null ? null : ui->IsUnlockLinkUnlockedOrQuestCompleted(link);
    }

    private static unsafe bool ActionReadyWithin(ActionManager* manager, Dictionary<string, uint> actions,
        string name, ulong target, float window)
    {
        if (!actions.TryGetValue(name, out var row) || !Plugin.AllowsSkill(row) ||
            manager->GetAdjustedActionId(row) != row ||
            manager->GetActionStatus(ActionType.Action, row, target, false) != 0)
            return false;
        return !manager->IsRecastTimerActive(ActionType.Action, row) ||
            CoolingReadyWithin(manager, actions, name, window);
    }

    private static unsafe float? ReadSharedChargeTimeUntilFull(ActionManager* manager, uint chargedRow)
    {
        // The native recast group spans all charges. Total minus Elapsed is
        // the time to full, not merely the next charge when several are missing.
        var group = manager->GetRecastGroup((int)ActionType.Action, chargedRow);
        var detail = group >= 0 ? manager->GetRecastGroupDetail(group) : null;
        if (detail == null || !detail->IsActive || !float.IsFinite(detail->Total) ||
            !float.IsFinite(detail->Elapsed) || detail->Total <= 0 || detail->Elapsed < 0 ||
            detail->Elapsed > detail->Total)
            return null;
        return detail->Total - detail->Elapsed;
    }

    private static unsafe double? ReadVerifiedSongRecast(ActionManager* manager, Dictionary<string, uint> actions,
        string name, uint expectedRow)
    {
        if (!actions.TryGetValue(name, out var row) || row != expectedRow || !Plugin.AllowsSkill(row) ||
            manager->GetAdjustedActionId(row) != row)
            return null;
        if (!manager->IsRecastTimerActive(ActionType.Action, row))
            return manager->GetActionStatus(ActionType.Action, row, NoExplicitTarget) == 0 ? 0 : null;
        var total = manager->GetRecastTime(ActionType.Action, row);
        var elapsed = manager->GetRecastTimeElapsed(ActionType.Action, row);
        return float.IsFinite(total) && total is >= 119.5f and <= 120.5f &&
            float.IsFinite(elapsed) && elapsed >= 0 && elapsed < total && total - elapsed <= 120
            ? total - elapsed : null;
    }

    private static unsafe bool CoolingReadyWithin(ActionManager* manager, Dictionary<string, uint> actions,
        string name, float window)
    {
        if (!actions.TryGetValue(name, out var row) || !Plugin.AllowsSkill(row) ||
            manager->GetAdjustedActionId(row) != row || !manager->IsRecastTimerActive(ActionType.Action, row))
            return false;
        var remaining = manager->GetRecastTime(ActionType.Action, row) -
                        manager->GetRecastTimeElapsed(ActionType.Action, row);
        return float.IsFinite(remaining) && remaining > 0 && remaining <= window;
    }

    private static unsafe (bool Gcd, bool Weave, float Remaining, bool Short) GetWindow(
        ActionManager* manager, Dictionary<string, uint> actions, params string[] names)
    {
        if (XaiverTeachingForecast.Gcd) return (true, false, 0, false);
        if (manager->ActionQueued || !float.IsFinite(manager->AnimationLock) ||
            (manager->AnimationLock > 0 && !XaiverTeachingForecast.Weave))
            return (false, false, 0, true);
        var reference = Resolve(manager, actions, names);
        if (reference == 0)
            return (false, false, 0, true);
        var ordinaryEarly = XaiverOrdinaryGcdQueue.TryOpen(manager, reference);
        if (ordinaryEarly || !manager->IsRecastTimerActive(ActionType.Action, reference))
            return (true, false, 0, true);
        var cycle = manager->GetRecastTime(ActionType.Action, reference);
        var remaining = XaiverTeachingForecast.WeaveRemaining(
            cycle - manager->GetRecastTimeElapsed(ActionType.Action, reference), manager->AnimationLock);
        return (false, XaiverWeaveBudget.CanWeave(0, remaining, false,
            XaiverTeachingForecast.WeaveLock(manager->AnimationLock)),
            remaining, XaiverWeaveBudget.IsShortCycle(cycle));
    }

    private static unsafe Candidate? FindVerifiedStep(ActionManager* manager, uint rowId, string name)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!Plugin.AllowsSkill(rowId) || !sheet.TryGetRow(rowId, out var row) || row.IsPvP ||
            row.ClassJobCategory.RowId != DancerCategory || XaiverLocalActionRows.Key(row) != name ||
            !XaiverRangedAutoPolicy.IsDancerStepRow(rowId, name))
            return null;
        return (manager->GetActionStatus(ActionType.Action, rowId, NoExplicitTarget) == 0 ||
            XaiverTeachingForecast.Ready(manager, rowId, NoExplicitTarget))
            ? new Candidate(rowId, NoExplicitTarget, name, false) : null;
    }

    private static unsafe Candidate? FindAdjustedFinish(ActionManager* manager, Dictionary<string, uint> actions)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        foreach (var baseName in new[] { "Standard Step", "Technical Step" })
        {
            if (!actions.TryGetValue(baseName, out var start))
                continue;
            var adjusted = manager->GetAdjustedActionId(start);
            if (!Plugin.AllowsSkill(start, adjusted) ||
                (adjusted == 33218 && !Plugin.AllowsSkill(16196)) ||
                !sheet.TryGetRow(adjusted, out var row) || row.IsPvP || row.ClassJobCategory.RowId != DancerCategory)
                continue;
            if (XaiverLocalActionRows.Key(row) is not { } name) continue;
            if (XaiverRangedAutoPolicy.IsDancerFinishRow(baseName, adjusted, name))
            {
                if (manager->GetActionStatus(ActionType.Action, adjusted, NoExplicitTarget) == 0)
                    return new Candidate(adjusted, NoExplicitTarget, name, false);
            }
        }
        return null;
    }

    internal void ResetActions()
    {
        GcdAction = null;
        OffGcdAction = null;
        DancerMedicineGcd = null;
        GcdWindow = false;
        GcdRemaining = 0;
        ShortGcd = true;
    }

    private void SetActions(Candidate gcd, Candidate off)
    {
        GcdAction = gcd.Row != 0 ? gcd : null;
        OffGcdAction = off.Row != 0 ? off : null;
        Gcd = gcd.Row != 0 ? UiZhTw.Label(gcd.Name) : "—";
        OffGcd = off.Row != 0 ? UiZhTw.Label(off.Name) : "—";
    }

    private void Clear(string status)
    {
        identity = default;
        ResetActions();
        Gauge = status;
        Gcd = "—";
        OffGcd = "—";
    }
}
