using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class HealerAutoRotation : IRotation
{
    bool IRotation.AllowsTargetless => true;
    bool IRotation.Start(XaiverRotationActivation activation)
    {
        var started = Start(activation.Job, activation.Area);
        var effect = XaiverMedicineEffects.For(activation.Job);
        medicineWindow.Reset(started && effect is not null && activation.ObservedPull &&
            !activation.Resuming && activation.EncounterStartedAt >= 0, effect?.EveryOther60 == true,
            activation.EncounterStartedAt);
        XaiverMachinistMedicine.ActivateTimed(medicineWindow,activation,started);
        return started;
    }

    private const ulong Self = 0xE000_0000;
    private const uint SacredSightStatus = 3879;
    private const uint ChainStratagemStatus = 1221;
    private const uint ImpactImminentStatus = 3882;
    private const uint DivinationStatus = 1878;
    private const uint DiviningStatus = 3893;
    private const uint LightspeedStatus = 841;
    private static readonly uint[] WhiteMageDots = [143, 144, 1871]; // Aero, Aero II, Dia
    private static readonly uint[] ScholarDots = [179, 189, 1895]; // Bio, Bio II, Biolysis
    private static readonly uint[] SageDots = [2614, 2615, 2616, 3897]; // Dosis tiers and Dyskrasia, same-source mutually exclusive
    private static readonly Dictionary<uint,string> ScholarRows = new()
    {
        // ACN has different PvE rows with these same English names. Keep only the SCH actions.
        [17869] = "Ruin", [17870] = "Ruin II", [190] = "Physick",
        [167] = "Energy Drain", [16537] = "Whispering Dawn",
        [37015] = "Manifestation", [37016] = "Accession",
        [7437] = "Aetherpact", [XaiverHealerLivePolicy.DissolveUnionRow] = "Dissolve Union"
    };
    private static readonly Dictionary<uint,string> SageEukrasiaRows = new()
    {
        [24290] = "Eukrasia", [24291] = "Eukrasian Diagnosis", [24292] = "Eukrasian Prognosis",
        [24293] = "Eukrasian Dosis", [24308] = "Eukrasian Dosis II", [24314] = "Eukrasian Dosis III",
        [37032] = "Eukrasian Dyskrasia", [37034] = "Eukrasian Prognosis II"
    };
    private static readonly Dictionary<uint,string> AstrologianCardRows = new()
    {
        [37017] = "Astral Draw", [37018] = "Umbral Draw", [37019] = "Play I", [37020] = "Play II",
        [37021] = "Play III", [37022] = "Minor Arcana", [37023] = "The Balance", [37026] = "The Spear",
        [7444] = "Lord of Crowns", [7445] = "Lady of Crowns"
    };
    private static readonly uint[] AstrologianDots = [838, 843, 1881]; // Combust tiers
    private readonly Dictionary<string,uint> rows = new(StringComparer.Ordinal);
    private uint job;
    private string gcdStarter = "";
    private bool area;
    private readonly XaiverCasterMovement movement = new();
    private readonly XaiverPartyDispel dispel = new();
    private readonly XaiverObservedMedicineWindow medicineWindow = new();
    private long nextMedicineAttempt;
    private ulong medicineObservedTarget;
    private readonly XaiverHealingReceiptPolicy directHeals = new();
    private long nextAttempt;
    private readonly XaiverSagePreparation sagePreparation = new();
    private ulong sageActor;
    private uint sageShortGcdRow;
    private int weavesUsed, localGcdRecastMilliseconds;
    private long eosAbsentSince, lastEosAt;
    private long lastUnionReleaseAt = -1;
    private bool localGcdPending;
    private float lastGcdElapsed;
    private ulong cardTarget;
    private long cardRequestUntil;
    private long cardDrawPendingUntil;
    public string Status { get; private set; } = "關閉";

    bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (job == 40u && (sagePreparation.AwaitingConfirmation || sagePreparation.OwnsPreparation))
            return false;
        area = areaMode;
        return true;
    }

    public bool Start(uint selectedJob, bool areaMode)
    {
        if (XaiverRotationEngine.FindPve(selectedJob) is not { Adapter: XaiverPveAdapterKind.Healer } rules) return false;
        dispel.Reset();
        directHeals.Reset();
        rows.Clear();
        var baseJob = rules.BaseJobRow;
        var allowed = rules.ActionNames.ToHashSet(StringComparer.Ordinal);
        var duplicates = new HashSet<string>(StringComparer.Ordinal);
        var verified = VerifiedRows(selectedJob).Rows;
        foreach (var row in XaiverLocalActionRows.KnownPveRows())
        {
            if (row.IsPvP) continue;
            if (XaiverLocalActionRows.Key(row) is not { } name) continue;
            if (row.RowId == XaiverMpRecovery.LucidRow && XaiverMpRecovery.SupportsLucid(selectedJob))
            {
                rows.TryAdd(XaiverMpRecovery.LucidName, row.RowId);
                continue;
            }
            if (verified is not null &&
                (verified.ContainsKey(row.RowId) || verified.ContainsValue(name)))
            {
                if (IsKnownTransformation(selectedJob, row.RowId, row.ClassJobCategory.RowId, name) is { } expectedName)
                    rows.TryAdd(expectedName, row.RowId);
                continue;
            }
            if (row.ClassJob.RowId != selectedJob && row.ClassJob.RowId != baseJob) continue;
            if (allowed.Contains(name) && !rows.TryAdd(name,row.RowId)) duplicates.Add(name);
        }
        foreach (var duplicate in duplicates) rows.Remove(duplicate);
        if (!rows.ContainsKey(rules.StarterAction))
        {
            Status = "無法驗證治療職業的起手技能，未啟動。";
            return false;
        }
        job = selectedJob; gcdStarter = rules.StarterAction; area = areaMode; movement.Reset(); weavesUsed = 0;
        medicineWindow.Reset(false); nextMedicineAttempt = 0; medicineObservedTarget = 0;
        nextAttempt = 0; sagePreparation.Reset(); sageActor = 0; sageShortGcdRow = 0; lastGcdElapsed = 0; localGcdRecastMilliseconds = 0; localGcdPending = false;
        CancelCardRequest();
        cardDrawPendingUntil = eosAbsentSince = lastEosAt = 0;
        lastUnionReleaseAt = -1;
        Status = "已啟動治療優先循環（預覽）。";
        return true;
    }

    private static (Dictionary<uint, string>? Rows, uint Category) VerifiedRows(uint job) => job switch
    {
        28 => (ScholarRows, 29u),
        33 => (AstrologianCardRows, 99u),
        40 => (SageEukrasiaRows, 181u),
        _ => (null, 0u),
    };

    internal static string? IsKnownTransformation(uint job, uint id, uint category, string key)
    {
        var verified = VerifiedRows(job);
        return category == verified.Category && verified.Rows is { } rows &&
            rows.TryGetValue(id, out var expected) && ExactName(id, key, expected) ? expected : null;
    }

    private static bool ExactName(uint row, string sheetName, string logicalName) =>
        sheetName == logicalName || (row == 37023 && sheetName == "the Balance") ||
        (row == 37026 && sheetName == "the Spear");

    public void Stop(string reason)
    {
        medicineWindow.Reset(false);
        directHeals.Reset();
        CancelCardRequest();
        cardDrawPendingUntil = 0;
        sagePreparation.Reset();
        sageActor = 0;
        sageShortGcdRow = 0;
        Status = reason;
    }

    internal void RequestAstrologianCard()
    {
        if (job != 33) return;
        CancelCardRequest();
        if (Plugin.TargetManager.FocusTarget is not IPlayerCharacter { IsTargetable: true, CurrentHp: > 0 } ally ||
            !IsCardPartyMember(ally.GameObjectId))
        {
            Status = "占星發牌：請先把存活的隊友設為焦點目標。";
            return;
        }

        cardTarget = ally.GameObjectId;
        cardRequestUntil = Environment.TickCount64 + 7_500;
        Status = "已排入一次發牌，等候安全的插技時機。";
    }

    private void CancelCardRequest()
    {
        cardTarget = 0;
        cardRequestUntil = 0;
    }

    private static bool IsCardPartyMember(ulong objectId)
    {
        if (objectId == 0) return false;
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter player &&
                player.GameObjectId == objectId && (player.StatusFlags & StatusFlags.Hostile) == 0)
                return true;
        return false;
    }

    private static IReadOnlyList<XaiverHealingNeed> GetNeeds(IPlayerCharacter actor)
    {
        var samples = new List<XaiverHealerAlly>(8);
        Add(actor);
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
        {
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId != actor.GameObjectId &&
                (ally.StatusFlags & StatusFlags.Hostile) == 0)
                Add(ally);
        }
        return XaiverHealerLivePolicy.RankInjured(samples);

        void Add(IPlayerCharacter player)
        {
            if (!player.IsTargetable || player.CurrentHp == 0) return;
            var distance = Vector3.Distance(actor.Position, player.Position);
            samples.Add(new(player.GameObjectId, player.CurrentHp, player.MaxHp, distance));
        }
    }

    private static bool NeedsPartyRegenCoverage(IPlayerCharacter actor, uint lowerRank, uint higherRank)
    {
        // Group regeneration covers nearby allies, not just the caster whose HoT may differ.
        if (IsUncovered(actor)) return true;
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && IsUncovered(ally))
                return true;
        return false;

        bool IsUncovered(IPlayerCharacter ally)
        {
            if (!ally.IsTargetable || ally.CurrentHp == 0 || ally.MaxHp == 0 ||
                (ulong)ally.CurrentHp * 100 >= (ulong)ally.MaxHp * 70 ||
                (ally.StatusFlags & StatusFlags.Hostile) != 0)
                return false;
            var distance = Vector3.Distance(actor.Position, ally.Position);
            return float.IsFinite(distance) && distance <= 20 &&
                   !ally.StatusList.Any(s => s.SourceId == actor.EntityId &&
                       (s.StatusId == lowerRank || s.StatusId == higherRank) && (!float.IsFinite(s.RemainingTime) || s.RemainingTime > 2));
        }
    }

    public unsafe void Update(IPlayerCharacter actor, IBattleNpc? enemy)
    {
        if (!Plugin.Condition[ConditionFlag.InCombat] ||
            !rows.TryGetValue(gcdStarter, out var row)) return;
        if (enemy is not { IsTargetable: true, CurrentHp: > 0, GameObjectId: not 0 }) enemy = null;
        using var crownAoe = job == 33 ? XaiverOffensiveAoeGuard.Begin(actor, enemy, astrologianRotation: true)
            : (XaiverOffensiveAoeGuard.Scope?)null;

        var now = Environment.TickCount64;
        var medicineEffect = XaiverMedicineEffects.For(job);
        var medicineSeconds = 0f;
        var manager = ActionManager.Instance();
        if (medicineEffect is { RecastReceipt: true } receipt)
        {
            if (manager != null && actor.Level >= receipt.MinimumLevel && rows.TryGetValue("Psyche", out var psyche) && psyche == receipt.Action)
            {
                var timerActive = manager->IsRecastTimerActive(ActionType.Action, psyche);
                medicineSeconds = medicineWindow.ObserveNativeRecast(now, timerActive,
                    timerActive ? manager->GetRecastTime(ActionType.Action, psyche) : 0,
                    timerActive ? manager->GetRecastTimeElapsed(ActionType.Action, psyche) : 0, receipt.Duration);
            }
        }
        else if (medicineEffect is { } effect)
        {
            if (effect.OnTarget)
            {
                if (medicineObservedTarget != 0 && medicineObservedTarget != enemy?.GameObjectId) medicineWindow.Reset(false,preserveTimed:true);
                medicineObservedTarget = enemy?.GameObjectId ?? 0;
            }
            if (!effect.OnTarget || enemy is not null)
            {
                var statusList = effect.OnTarget ? enemy!.StatusList : actor.StatusList;
                foreach (var status in statusList)
                    if (status.SourceId == actor.EntityId && status.StatusId == effect.Status)
                    {
                        medicineSeconds = status.RemainingTime;
                        break;
                    }
                medicineWindow.Observe(now, medicineSeconds, effect.Duration);
            }
        }
        if (job == 40)
        {
            if (sageActor != actor.GameObjectId || actor.CurrentHp == 0)
            {
                sagePreparation.Reset();
                sageActor = actor.GameObjectId;
                sageShortGcdRow = 0;
                if (actor.CurrentHp == 0) return;
            }
            sagePreparation.Observe(now, Plugin.JobGauges.Get<SGEGauge>().Eukrasia);
        }
        var pos = actor.Position;
        var stationary = movement.Observe(pos, now).Stationary;
        if (now < nextAttempt && !Plugin.IsTeachingProbe) return;
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) || !float.IsFinite(manager->AnimationLock) ||
            (manager->AnimationLock > 0 && !XaiverTeachingForecast.Active) || (actor.StatusFlags & StatusFlags.IsCasting) != 0)
        {
            nextAttempt = now + 16;
            return;
        }
        nextAttempt = now + XaiverActionCadence.PollMilliseconds;
        var gcd = XaiverTeachingForecast.NextGcd(manager, row) || !manager->IsRecastTimerActive(ActionType.Action, row);
        var recast = gcd ? 0f : manager->GetRecastTime(ActionType.Action, row);
        var elapsed = gcd ? 0f : manager->GetRecastTimeElapsed(ActionType.Action, row);
        if (!float.IsFinite(recast) || !float.IsFinite(elapsed) || elapsed < 0) return;
        // The starter can look ready while the accepted Eukrasian action's own
        // short GCD is still running. Keep the later active gate in that case.
        if (!XaiverTeachingForecast.Gcd && sageShortGcdRow != 0 &&
            manager->IsRecastTimerActive(ActionType.Action, sageShortGcdRow))
        {
            var sageRecast = manager->GetRecastTime(ActionType.Action, sageShortGcdRow);
            var sageElapsed = manager->GetRecastTimeElapsed(ActionType.Action, sageShortGcdRow);
            if (XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(sageRecast, sageElapsed, out var sageRemaining))
            {
                if (gcd || sageRemaining >= recast - elapsed)
                    (recast, elapsed) = (sageRecast, sageElapsed);
                gcd = false;
            }
        }
        var remain = XaiverTeachingForecast.WeaveRemaining(recast - elapsed, manager->AnimationLock);
        var mitigationGcdPending = localGcdPending || (job == 40 && sageShortGcdRow != 0 &&
            manager->IsRecastTimerActive(ActionType.Action, sageShortGcdRow));
        if (gcd || localGcdPending || elapsed + 0.15f < lastGcdElapsed)
        {
            weavesUsed = 0;
            if (gcd || !localGcdPending) localGcdRecastMilliseconds = 0;
            localGcdPending = false;
        }
        lastGcdElapsed = elapsed;
        gcd |= (sageShortGcdRow == 0 || !manager->IsRecastTimerActive(ActionType.Action, sageShortGcdRow)) &&
            XaiverOrdinaryGcdQueue.TryOpen(manager, row);
        var shortGcd = recast < 2.2f || localGcdRecastMilliseconds is > 0 and < 2200;
        var weave = !gcd && XaiverWeaveBudget.CanWeave(weavesUsed, remain, shortGcd, XaiverTeachingForecast.WeaveLock(manager->AnimationLock));
        if (!gcd && !weave) { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.NoWeaveWindow); return; }

        var needs = GetNeeds(actor);
        var need = needs.Count > 0 ? needs[0] : new XaiverHealingNeed(0, false);
        var to = enemy?.GameObjectId ?? 0;
        var distance = enemy is { } hostile
            ? Vector2.Distance(new(pos.X,pos.Z), new(hostile.Position.X,hostile.Position.Z)) -
              Math.Max(0, hostile.HitboxRadius)
            : float.PositiveInfinity;
        var hasEnemy = enemy is not null && float.IsFinite(distance);
        var canDamage = hasEnemy && distance <= 25;
        // Select the group lane with the same conservative shape and combat
        // cohort used at submission, so a rejected AoE cannot consume our best
        // candidate every frame. Self-centered damage still needs a local anchor.
        var areaDamage = gcd && need.Target == 0 && area && canDamage && enemy is { } areaAnchor &&
            XaiverPveTarget.IsAttackable(areaAnchor) &&
            XaiverOffensiveAoeGuard.AreaRoute(job, actor.Level);
        // A self-centered spell hits the confirmed local cohort, not the selected
        // anchor's center. The same native candidate/submission guard verifies the
        // individual spell's 5/8y radius; a distant selected boss cannot veto 3 local mobs.
        bool sageWaitForPreparation = false;
        Spell Ready(string name, ulong target, params string[] upgrades) => Resolve(manager, target, name, upgrades, stationary);
        Spell First(params Spell[] xs) => xs.FirstOrDefault(x => x.Valid);
        Spell Enemy(string name, params string[] upgrades) => canDamage ? Ready(name,to,upgrades) : default;
        Spell MaintainDot(uint[] statuses, string root, params string[] upgrades)
        {
            // HP is a conservative near-death heuristic, not an estimate of encounter duration.
            if (areaDamage || !canDamage || enemy is null || enemy.MaxHp == 0 || (double)enemy.CurrentHp / enemy.MaxHp < 0.30)
                return default;
            foreach (var s in enemy.StatusList)
                if (s.SourceId == actor.EntityId && Array.IndexOf(statuses, s.StatusId) >= 0 &&
                    (!float.IsFinite(s.RemainingTime) || s.RemainingTime > 2.5f))
                    return default;
            return Enemy(root, upgrades);
        }
        Spell Center(string name, params string[] upgrades) => Ready(name,Self,upgrades);
        bool OwnLiveStatus(uint status) => actor.StatusList.Any(s =>
            s.SourceId == actor.EntityId && s.StatusId == status && float.IsFinite(s.RemainingTime) && s.RemainingTime > 0);
        Spell SelfAreaDamage(string name, params string[] upgrades) =>
            areaDamage ? Center(name,upgrades) : default;

        if (job == 28)
        {
            // A living pet, Seraph, and Dissipation are not a lost fairy.
            var scholar = Plugin.JobGauges.Get<SCHGauge>();
            if (Plugin.SavedJobOptionConfiguration?.AutoSummonScholarFairy == false ||
                Plugin.BuddyList.PetBuddy is not null || scholar.SeraphTimer > 0 || (int)scholar.DismissedFairy > 0 || OwnLiveStatus(791))
                eosAbsentSince = 0;
            else if (eosAbsentSince == 0)
                eosAbsentSince = now;
        }

        Spell RecoverFairy() => Plugin.SavedJobOptionConfiguration?.AutoSummonScholarFairy != false &&
            eosAbsentSince != 0 && XaiverHealerLivePolicy.MayRecoverFairy(
            now - eosAbsentSince, lastEosAt == 0 ? long.MaxValue : now - lastEosAt)
            ? Ready("Summon Eos", actor.GameObjectId) : default;

        bool MayReserveEsuna() => gcd && XaiverOrdinaryGcdQueue.Active &&
            (job != 40 || !(sagePreparation.OwnsPreparation || sagePreparation.AwaitingConfirmation)) &&
            dispel.FindForSharedGcdReservation(manager, job, row).Target != 0;

        var action = default(Spell);
        var cleanse = default(XaiverDispelCandidate);
        if (need.Target != 0)
        {
            var t = need.Target;
            var prioritizeSingle = XaiverHealerLivePolicy.PrioritizeCriticalRecipient(need.Group, need.TargetHpPercent);
            action = ChooseTriage(t, need.Group && !prioritizeSingle);
            if (!action.Valid && prioritizeSingle)
                action = ChooseTriage(t, group: true);
            // A target-specific native failure or a pending direct-heal receipt
            // can leave the primary recipient without a legal action this poll.
            // Preserve the original group attempt, then try only single-target
            // candidates for other injured allies. Never retry a sent heal.
            if (!action.Valid)
            {
                var original = need;
                foreach (var alternate in needs.Skip(1))
                {
                    need = alternate;
                    action = ChooseTriage(need.Target, group: false);
                    if (action.Valid) break;
                    need = original;
                }
            }
            // Only after every higher-priority heal has failed to resolve:
            // still honour an explicitly opted-in, native-legal cleanse.
            if (!action.Valid && gcd &&
                (job != 40 || !(sagePreparation.OwnsPreparation || sagePreparation.AwaitingConfirmation)))
            {
                if ((cleanse = dispel.Find(manager, job)).Target != 0)
                    action = new(XaiverDispelPolicy.Esuna, cleanse.Target, "Esuna");
                else if (MayReserveEsuna())
                    return; // wait for the real GCD, never queue a role spell
            }
        }
        else if (job == 28 && weave && ChooseDissolveUnion() is { Valid: true } dissolve)
            action = dissolve;
        else if (gcd && (job != 40 || !(sagePreparation.OwnsPreparation || sagePreparation.AwaitingConfirmation)) &&
            (cleanse = dispel.Find(manager, job)).Target != 0)
        {
            action = new(XaiverDispelPolicy.Esuna, cleanse.Target, "Esuna");
        }
        else if (MayReserveEsuna())
            return; // the exact legal pending cleanse owns the real GCD handoff
        else if (hasEnemy && gcd)
        {
            action = job switch
            {
                24 => First(ChooseWhiteMageSpender(), MaintainDot(WhiteMageDots, "Aero","Aero II","Dia"),
                    SelfAreaDamage("Holy","Holy III"),
                    Enemy("Stone","Stone II","Stone III","Stone IV","Glare","Glare III")),
                28 => First(RecoverFairy(), MaintainDot(ScholarDots, "Bio","Bio II","Biolysis"),
                    SelfAreaDamage("Art of War","Art of War II"), Enemy("Ruin","Broil","Broil II","Broil III","Broil IV"),
                    Enemy("Ruin II")),
                33 => First(MaintainDot(AstrologianDots, "Combust","Combust II","Combust III"),
                    areaDamage ? Enemy("Gravity","Gravity II") : default, Enemy("Malefic","Malefic II","Malefic III","Malefic IV","Fall Malefic")),
                _ => ChooseSageDamage(),
            };
        }
        else if (hasEnemy)
            action = job switch
            {
                24 => First(Center("Presence of Mind"), distance <= 20 ? Center("Assize") : default),
                28 => ChooseScholarDamageWeave(),
                33 => ChooseAstrologianDamageWeave(),
                40 => First(Plugin.JobGauges.Get<SGEGauge>().Addersgall == 0 ? Center("Rhizomata") : default,
                    Enemy("Psyche")),
                _ => default,
            };

        else if (gcd && job == 28)
            action = RecoverFairy();
        else if (job == 28 && XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(
            hasEnemy, need.Target != 0, weave, Plugin.JobGauges.Get<SCHGauge>().Aetherflow))
            action = Center("Aetherflow");

        if (sageWaitForPreparation) return; // Wait for the real GCD; no alternate send.
        var targetlessCard = false;
        if (job == 33 && XaiverHealerLivePolicy.MayPlayTargetlessCard(hasEnemy, need.Target != 0,
            action.Valid, gcd, weave, cardTarget))
        {
            action = ChooseRequestedCard();
            targetlessCard = action.Valid;
        }

        // No hostile anchor is needed for MP recovery in an active healer support
        // session. Keep all ready heals and any planned GCD ahead of Lucid.
        if (XaiverMpRecovery.MayUseLucid(job, actor.Level, actor.CurrentMp, true,
                OwnLiveStatus(XaiverMpRecovery.LucidStatus), false, gcd, weave,
                protectPlannedAction: action.Valid && (need.Target != 0 || gcd || targetlessCard)))
        {
            var lucid = Ready(XaiverMpRecovery.LucidName, actor.GameObjectId);
            if (lucid.Valid) action = lucid;
        }

        var partyMitigationWindow = XaiverHealerLivePolicy.PartyMitigationWindow(weave, shortGcd, gcd,
            enemy is null, action.Valid, need.Target != 0, cardTarget != 0, mitigationGcdPending);
        if (partyMitigationWindow && need.Target == 0 && !targetlessCard && action.Row != XaiverMpRecovery.LucidRow &&
            (job != 40 || !(sagePreparation.OwnsPreparation || sagePreparation.AwaitingConfirmation ||
                Plugin.JobGauges.Get<SGEGauge>().Eukrasia)) &&
            XaiverPartyMitigationWeave.TryUse(manager, actor, partyMitigationWindow, now, stationary))
        {
            weavesUsed++;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            return;
        }

        // Healing, cleansing, urgent incoming damage, card/MP utility and committed
        // Eukrasia all retain priority. The optional potion may precede only an
        // exact native-ready burst starter before its damage window begins.
        if (medicineEffect is { } med && !Plugin.IsTraining &&
            Plugin.Condition[ConditionFlag.InCombat] && weave && canDamage && need.Target == 0 &&
            Plugin.GetBurstMedicineConfiguration() is { } medicineConfig &&
            XaiverMachinistMedicine.IsAutomaticEnabled(job, medicineConfig) &&
            XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0, shortGcd, remain, true, false))
        {
            var exactStarter = action.Valid && action.Row == med.Action && action.Name is
                "Presence of Mind" or "Chain Stratagem" or "Divination" or "Psyche";
            var optionalDamage = !action.Valid || exactStarter || action.Name is "Energy Drain" or "Baneful Impaction" or "Oracle" or "Lord of Crowns";
            var partyHealth = new List<(uint Hp, uint MaxHp)> { (actor.CurrentHp, actor.MaxHp) };
            for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
                if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && (ally.StatusFlags & StatusFlags.Hostile) == 0)
                {
                    if (ally.GameObjectId != actor.GameObjectId) partyHealth.Add((ally.CurrentHp, ally.MaxHp));
                }
                else partyHealth.Add((0, 0));
            var safety = XaiverHealerLivePolicy.MayUseMedicine(canDamage, need.Target != 0,
                Plugin.HealerMedicineDamageSoon(pos), !optionalDamage || cardTarget != 0 || targetlessCard ||
                    dispel.Find(manager, job).Target != 0,
                job == 40 && (sagePreparation.OwnsPreparation || sagePreparation.AwaitingConfirmation ||
                    Plugin.JobGauges.Get<SGEGauge>().Eukrasia), partyHealth);
            var mode = medicineConfig.MedicineStartFor(job);
            var prepare = safety && (XaiverMachinistMedicine.TimedDue(job,medicineConfig,medicineWindow,now,true) ||
                XaiverMachinistMedicine.CooldownDue(manager,job,medicineConfig,medicineWindow,now,true) ||
                XaiverMachinistMedicine.BurstMode(job,medicineConfig,medicineWindow) && actor.Level>=med.MinimumLevel &&
                Plugin.AllowsSkill(med.Action) && medicineWindow.MayPrepareHealerWindow(now, mode, exactStarter, true));
            if (prepare && TryObservedMedicine(manager, actor.GameObjectId, now))
            {
                XaiverMachinistMedicine.AcceptedWindow(job,medicineConfig,medicineWindow);
                weavesUsed++;
                return;
            }
        }

        if (!action.Valid || !Plugin.AllowsSkill(action.Row) ||
            !XaiverNativeHostileRange.OrdinaryGcdAllows(action.Row,action.Target) ||
            Plugin.TrainingBlocksSubmission(action.Row, action.Name, action.Target)) return;
        // Recheck the exact current accumulated charge immediately before the
        // existing sender; a consumed or unknown charge cannot suppress a heal/
        // damage slot solely because native status has not caught up.
        if (ExpectedHealerChargeMaximum(job, action.Row, actor.Level) > 1 &&
            (actor.ClassJob.RowId != job || !HasVerifiedHealerCharge(manager, action.Row, job, actor.Level))) return;
        if (action.Row == XaiverDispelPolicy.Esuna && !dispel.Confirm(manager, cleanse, action.Row, action.Target)) return;
        if (XaiverOrdinaryGcdQueue.Active && !XaiverOrdinaryGcdQueue.TrySubmit(manager, action.Row, action.Target)) return;
        if (!manager->UseAction(ActionType.Action, action.Row, action.Target))
        {
            XaiverLiveDiagnostics.SubmissionResult(false, action.Row);
            return;
        }
        XaiverLiveDiagnostics.SubmissionResult(true, action.Row);
        if (action.Row == XaiverDispelPolicy.Esuna) dispel.Accepted(cleanse, now);
        if (!Plugin.IsTeachingProbe && weave && action.Target == need.Target &&
            XaiverHealingReceiptPolicy.IsGuardedDirectHeal(job, action.Name))
            directHeals.Accepted(action.Target, need.TargetHpPercent, now);
        var offGcd = weave || targetlessCard || action.Row == XaiverMpRecovery.LucidRow;
        nextAttempt = now + (offGcd ? XaiverWeaveBudget.RetryMilliseconds : XaiverActionCadence.AcceptedScanMilliseconds);
        if (action.Name == "Summon Eos") lastEosAt = now;
        if (action.Row == XaiverHealerLivePolicy.DissolveUnionRow && !Plugin.IsTeachingProbe) lastUnionReleaseAt = now;
        if (job == 40)
        {
            if (action.Name == "Eukrasia")
                sagePreparation.Submitted(now);
            else if (action.Name.StartsWith("Eukrasian ", StringComparison.Ordinal))
                sagePreparation.Reset();
        }
        if (job == 33)
        {
            if (action.Name is "The Balance" or "The Spear")
                CancelCardRequest();
            else if (action.Name is "Astral Draw" or "Umbral Draw")
                cardDrawPendingUntil = now + 2_000;
        }
        if (weave) weavesUsed++;
        else if (!offGcd)
        {
            sageShortGcdRow = XaiverHealerLivePolicy.UsesSageShortNativeGcd(job, action.Name) ? action.Row : 0;
            localGcdRecastMilliseconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, action.Row);
            localGcdPending = true;
        }
        Plugin.Trace.Accepted(action.Row, action.Name, now);
        Status = $"已送出：{UiZhTw.Label(action.Name)}";

        Spell ChooseTriage(ulong target, bool group) => job switch
        {
            24 => ChooseWhiteMage(target, group, need.TargetHpPercent),
            28 => ChooseScholar(target, group),
            33 => ChooseAstrologian(target, group),
            _ => ChooseSage(target, group, need.TargetHpPercent),
        };
        bool MultiCharge(string name) => XaiverHealerLivePolicy.HasExtraHealingCharge(job, name, actor.Level);

        Spell ChooseWhiteMageSpender()
        {
            var misery = Plugin.JobGauges.Get<WHMGauge>().BloodLily >= 3 ? Enemy("Afflatus Misery") : default;
            foreach (var status in actor.StatusList)
            {
                if (status.SourceId != actor.EntityId || status.StatusId != SacredSightStatus ||
                    !float.IsFinite(status.RemainingTime) || status.RemainingTime <= 0) continue;
                var glare = Enemy("Glare IV");
                if (glare.Valid && (!misery.Valid || XaiverHealerLivePolicy.PrioritizeGlareIV(
                    status.RemainingTime, status.Param, ActionManager.GetAdjustedRecastTime(ActionType.Action, row) / 1000f)))
                    return glare;
                break;
            }
            return misery;
        }
        Spell ChooseWhiteMage(ulong t, bool group, double hp)
        {
            var lilies = Plugin.JobGauges.Get<WHMGauge>().Lily;
            if (!gcd)
                return First(XaiverHealerLivePolicy.UseBenediction(hp) ? Ready("Benediction",t) : default,
                    group && hasEnemy ? Center("Assize") : default,
                    directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) ? default :
                        MultiCharge("Tetragrammaton") ? Resolve(manager, t, "Tetragrammaton", [], stationary, charged: true)
                        : Ready("Tetragrammaton",t));
            var single = First(lilies > 0 ? Ready("Afflatus Solace",t) : default, Ready("Cure II",t), Ready("Cure",t));
            return group
                ? First(lilies > 0 ? Center("Afflatus Rapture") : default,
                    NeedsPartyRegenCoverage(actor, 150, 3880) ? Center("Medica II","Medica III") : default,
                    Center("Medica"), single)
                : single;
        }
        Spell ChooseDissolveUnion()
        {
            if (Plugin.SavedJobOptionConfiguration?.AutoDissolveScholarUnion != true ||
                actor.Level < 70 || !Plugin.Condition[ConditionFlag.InCombat] ||
                Plugin.IsTraining || lastUnionReleaseAt >= 0 && now - lastUnionReleaseAt < 1500 ||
                !Plugin.AllowsSkill(7437, XaiverHealerLivePolicy.DissolveUnionRow)) return default;
            var fairy = Plugin.BuddyList.PetBuddy?.GameObject as IBattleNpc;
            var ownFairy = fairy is { CurrentHp: > 0 } && fairy.OwnerId == actor.EntityId &&
                fairy.SubKind == (byte)BattleNpcSubKind.Pet ? fairy.EntityId : 0;
            var observed = new List<XaiverFeyUnionRecipient>(8);
            Add(actor);
            for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
                if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId != actor.GameObjectId &&
                    (ally.StatusFlags & StatusFlags.Hostile) == 0)
                    Add(ally);
            if (!XaiverHealerLivePolicy.MayDissolveOwnFeyUnion(actor.EntityId, ownFairy, false, observed) ||
                !XaiverHealerLivePolicy.MayDissolveOwnFeyUnion(actor.EntityId, ownFairy,
                    Plugin.ScholarTankbusterSoon(actor.Position), observed)) return default;
            // Verify native replacement on the actual Aetherpact button. The
            // sheet's Dissolve Union row is job 0/category 29, not a general spell.
            if (!rows.TryGetValue("Aetherpact", out var unionRow) || unionRow != 7437 ||
                manager->GetAdjustedActionId(unionRow) != XaiverHealerLivePolicy.DissolveUnionRow)
                return default;
            return Ready("Dissolve Union", actor.GameObjectId);

            void Add(IPlayerCharacter ally)
            {
                foreach (var status in ally.StatusList)
                    if (status.StatusId == XaiverHealerLivePolicy.FeyUnionRecipientStatus)
                        observed.Add(new(ally.GameObjectId, status.SourceId, status.RemainingTime,
                            ally.CurrentHp, ally.MaxHp, ally.IsDead));
            }
        }

        Spell ChooseScholar(ulong t, bool group)
        {
            var flow = Plugin.JobGauges.Get<SCHGauge>().Aetherflow;
            if (!gcd)
                return First(group && flow > 0 ? Center("Indomitability") : default,
                    group ? Center("Whispering Dawn") : default,
                    flow > 0
                        ? directHeals.Awaiting(t, need.TargetHpPercent, now, observe: !Plugin.IsTeachingProbe) ? default : Ready("Lustrate",t)
                        : Center("Aetherflow"));
            // Seraphism already applied by the player may transform either healing lane.
            // Only exact Scholar rows and native readiness authorize these follow-ups.
            var single = First(Ready("Adloquium",t,"Manifestation"), Ready("Physick",t));
            return group ? First(Center("Succor","Concitation","Accession"), single) : single;
        }
        Spell ChooseScholarDamageWeave()
        {
            var flow = Plugin.JobGauges.Get<SCHGauge>().Aetherflow;
            bool Active(float duration) => float.IsFinite(duration) && duration > 0;
            var awaitingImpact = actor.StatusList.Any(s => s.SourceId == actor.EntityId &&
                s.StatusId == ImpactImminentStatus && Active(s.RemainingTime));
            var alreadyChained = enemy is null || enemy.StatusList.Any(s =>
                s.StatusId == ChainStratagemStatus && (!float.IsFinite(s.RemainingTime) || Active(s.RemainingTime)));
            return First(awaitingImpact ? Enemy("Baneful Impaction") : default,
                !alreadyChained ? Enemy("Chain Stratagem") : default,
                // Refill at one reserved stack rather than waiting indefinitely to spend it.
                flow <= 1 ? Center("Aetherflow") : default,
                // Energy Drain never spends the final stack reserved for healing.
                flow > 1 ? Enemy("Energy Drain") : default);
        }
        Spell ChooseAstrologianDamageWeave()
        {
            var divination = false;
            var covered = false;
            foreach (var status in actor.StatusList)
            {
                // Check any source for overlap. A teammate's Divination can also cover our held Lord.
                if (status.StatusId != DivinationStatus) continue;
                covered |= XaiverHealerLivePolicy.DivinationBlocksRecast(status.RemainingTime);
                divination |= XaiverHealerLivePolicy.DivinationCoversCrown(status.RemainingTime);
            }
            var partyBuff = covered ? default : Center("Divination");
            if (partyBuff.Valid) return partyBuff;

            var requestedCard = ChooseRequestedCard();
            if (requestedCard.Valid) return requestedCard;

            // Read the actual PvE Divining proc, then verify the exact Oracle row natively.
            // This does not depend on whether the player has enabled hotbar action changes.
            var oracle = OwnLiveStatus(DiviningStatus) ? Enemy("Oracle") : default;
            if (oracle.Valid) return oracle;
            var divinationEnabled = rows.TryGetValue("Divination", out var buffRow) && Plugin.AllowsSkill(buffRow);
            var drawReady = now >= cardDrawPendingUntil && Center("Astral Draw", "Umbral Draw").Valid;
            if (!XaiverHealerLivePolicy.CanSpendLordOfCrowns(distance, divination, divinationEnabled, drawReady))
                return default;
            var crown = Center("Minor Arcana", "Lord of Crowns");
            return crown.Name is "Lord of Crowns" ? crown : default;
        }

        Spell ChooseRequestedCard()
        {
            if (cardTarget != 0)
            {
                if (now >= cardRequestUntil || Plugin.TargetManager.FocusTarget is not
                        IPlayerCharacter { IsTargetable: true, CurrentHp: > 0 } ally ||
                    ally.GameObjectId != cardTarget || !IsCardPartyMember(cardTarget))
                    CancelCardRequest();
                else
                {
                    var card = Ready("Play I", cardTarget, "The Balance", "The Spear");
                    if (card.Name is "The Balance" or "The Spear")
                    {
                        var activeId = card.Name == "The Balance" ? 3887u : 3889u;
                        if (!ally.StatusList.Any(s => s.StatusId == activeId &&
                            (!float.IsFinite(s.RemainingTime) || s.RemainingTime > 0)))
                            return card;
                    }
                    // A requested draw never overwrites utility cards or a held Minor Arcana.
                    if (now >= cardDrawPendingUntil && CardSlotEmpty("Play I") &&
                        CardSlotEmpty("Play II") && CardSlotEmpty("Play III") && CardSlotEmpty("Minor Arcana"))
                    {
                        var draw = Center("Astral Draw", "Umbral Draw");
                        if (draw.Valid) return draw;
                    }
                }
            }

            return default;
        }

        bool CardSlotEmpty(string slot) => rows.TryGetValue(slot, out var parent) &&
            manager->GetAdjustedActionId(parent) == parent;

        Spell ChooseAstrologian(ulong t, bool group)
        {
            if (!gcd)
            {
                var crown = group ? Center("Minor Arcana", "Lady of Crowns") : default;
                return First(crown.Name == "Lady of Crowns" ? crown : default,
                    group ? Center("Celestial Opposition") : default,
                    directHeals.Awaiting(t, need.TargetHpPercent, now, observe: !Plugin.IsTeachingProbe) ? default :
                        MultiCharge("Essential Dignity") ? Resolve(manager, t, "Essential Dignity", [], stationary, charged: true)
                        : Ready("Essential Dignity",t),
                    MultiCharge("Celestial Intersection") ? Resolve(manager, t, "Celestial Intersection", [], stationary, charged: true)
                        : Ready("Celestial Intersection",t),
                    !OwnLiveStatus(LightspeedStatus) &&
                    (!stationary || XaiverHealerLivePolicy.UseBenediction(need.TargetHpPercent))
                        ? Resolve(manager, Self, "Lightspeed", [], stationary, charged: true) : default);
            }
            return group ? First(NeedsPartyRegenCoverage(actor, 836, 3894)
                    ? Center("Aspected Helios", "Helios Conjunction") : default,
                    Center("Helios"), Ready("Benefic II",t), Ready("Benefic",t))
                : First(Ready("Benefic II",t), Ready("Benefic",t));
        }
        Spell ChooseSageDamage()
        {
            var sage = Plugin.JobGauges.Get<SGEGauge>();
            var phlegma = canDamage && distance <= 6
                ? Resolve(manager, to, "Phlegma", ["Phlegma II","Phlegma III"], stationary, charged: true) : default;
            var toxikon = sage.Addersting > 0 ? Enemy("Toxikon","Toxikon II") : default;
            // Only the verified transformed DoT can consume our own preparation. If the target
            // moved, no longer needs a DoT, or the player has prepared Eukrasia manually, Phlegma
            // and Toxikon are unchanged and can execute without spending the prepared spell.
            if (sage.Eukrasia)
                return First(sagePreparation.OwnsPreparation ? ChooseSageDot(true) : default, phlegma, toxikon,
                    sagePreparation.OwnsPreparation ? ChooseSageDot(true, finishPreparedCast: true) : default);
            if (sagePreparation.AwaitingConfirmation) return default; // submitted does not mean the state is present
            var dot = ChooseSageDot(false);
            // A legal Eukrasia setup may be excluded only by the shared
            // ordinary prequeue window. Do not substitute Dosis/Phlegma for it.
            if (sageWaitForPreparation) return default;
            return First(dot, phlegma,
                SelfAreaDamage("Dyskrasia","Dyskrasia II"),
                Enemy("Dosis","Dosis II","Dosis III"), toxikon);
        }
        Spell ChooseSageDot(bool armed, bool finishPreparedCast = false)
        {
            if (!canDamage || enemy is null || enemy.MaxHp == 0) return default;
            var prepMs = !armed && rows.TryGetValue("Eukrasia", out var prepRow)
                ? ActionManager.GetAdjustedRecastTime(ActionType.Action, prepRow) : 0;
            var refresh = XaiverHealerLivePolicy.SageDotPreparationThreshold(armed, prepMs);
            // This is caster-centered. Require three actual engaged, healthy-enough
            // targets in its exact footprint with our DoT due. The distant
            // selected enemy may remain unmarked after an AoE, so its status
            // cannot justify repeating the same AoE on already covered mobs.
            var wantArea = areaDamage && actor.Level >= 82 &&
                XaiverOffensiveAoeGuard.CandidateAllowed(37032) && HasThreeSageAreaDotNeeds(actor, refresh);
            if (wantArea)
            {
                var group = TryRoute(areaDot: true);
                if (group.Valid) return group;
            }
            // Single-target refresh keeps its original HP/status rules. A
            // disabled/unavailable group morph does not strand owned preparation.
            if (!finishPreparedCast && (double)enemy.CurrentHp / enemy.MaxHp < 0.30) return default;
            if (!finishPreparedCast && enemy.StatusList.Any(s => s.SourceId == actor.EntityId &&
                Array.IndexOf(SageDots, s.StatusId) >= 0 && (!float.IsFinite(s.RemainingTime) || s.RemainingTime > refresh)))
                return default;
            return TryRoute(areaDot: false);

            Spell TryRoute(bool areaDot)
            {
                var parent = areaDot ? "Dyskrasia II" : "Dosis";
                if (!rows.TryGetValue(parent, out var baseRow)) return default;
                var names = areaDot ? new[] { "Eukrasian Dyskrasia" } :
                    new[] { "Eukrasian Dosis","Eukrasian Dosis II","Eukrasian Dosis III" };
                if (armed)
                {
                    var chosen = Ready(parent, areaDot ? Self : to, names);
                    return chosen.Name != null && names.Contains(chosen.Name) ? chosen : default;
                }
                var desired = areaDot ? names[0] : actor.Level >= 82 ? names[2] : actor.Level >= 72 ? names[1] : names[0];
                if (actor.Level < 30 || actor.CurrentMp < 400 || !rows.TryGetValue(desired, out var final) ||
                    !Plugin.AllowsSkill(baseRow, final))
                    return default;
                var preparation = Center("Eukrasia");
                if (!preparation.Valid && XaiverOrdinaryGcdQueue.Active &&
                    rows.TryGetValue("Eukrasia", out var preparationRow) && preparationRow == 24290 &&
                    Plugin.AllowsSkill(preparationRow) && manager->GetAdjustedActionId(preparationRow) == preparationRow &&
                    manager->GetRecastGroup((int)ActionType.Action, preparationRow) is var preparationGroup &&
                    preparationGroup >= 0 && preparationGroup ==
                    manager->GetRecastGroup((int)ActionType.Action, row) &&
                    manager->GetActionStatus(ActionType.Action, preparationRow, Self, false) == 0)
                    sageWaitForPreparation = true;
                return preparation;
            }
        }
        bool CanApplyTaurochole(ulong recipient)
        {
            if (actor.GameObjectId == recipient) return IsUncovered(actor);
            for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
                if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId == recipient)
                    return IsUncovered(ally);
            return false;

            static bool IsUncovered(IPlayerCharacter ally) =>
                ally.IsTargetable && ally.CurrentHp > 0 &&
                !ally.StatusList.Any(s => (s.StatusId is 2618 or 2619) &&
                    (!float.IsFinite(s.RemainingTime) || s.RemainingTime > 0));
        }
        Spell ChooseSage(ulong t, bool group, double hp)
        {
            var sage = Plugin.JobGauges.Get<SGEGauge>();
            if (!gcd) return First(group && sage.Addersgall > 0 ? Center("Ixochole") : default,
                group ? Center("Physis", "Physis II") : default,
                sage.Addersgall > 0 && hp <= 45 && !directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) && CanApplyTaurochole(t)
                    ? Ready("Taurochole",t) : default,
                sage.Addersgall > 0
                    ? directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) ? default : Ready("Druochole",t)
                    : Center("Rhizomata"));
            // A manually armed Eukrasia state is not consumed by this preview.
            if (sage.Eukrasia)
            {
                if (!sagePreparation.OwnsPreparation) return default;
                var shield = group ? Center("Prognosis","Eukrasian Prognosis","Eukrasian Prognosis II") :
                    Ready("Diagnosis",t,"Eukrasian Diagnosis");
                return shield.Name is "Eukrasian Prognosis" or "Eukrasian Prognosis II" or "Eukrasian Diagnosis"
                    ? shield : default;
            }
            if (sagePreparation.AwaitingConfirmation) return default;
            return group ? First(Center("Prognosis"), Ready("Diagnosis",t)) : Ready("Diagnosis",t);
        }
    }

    private static bool HasThreeSageAreaDotNeeds(IPlayerCharacter actor, float refresh)
    {
        var due = new List<XaiverAoeEnemy>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc target || target.MaxHp == 0 ||
                (double)target.CurrentHp / target.MaxHp < 0.30 ||
                !XaiverTargetSelector.CanContinueAuto(actor, target) ||
                target.StatusList.Any(s => s.SourceId == actor.EntityId &&
                    Array.IndexOf(SageDots, s.StatusId) >= 0 &&
                    (!float.IsFinite(s.RemainingTime) || s.RemainingTime > refresh))) continue;
            due.Add(new(target.GameObjectId, new(target.Position.X, target.Position.Z), target.HitboxRadius));
        }
        // Reuse the same unique-ID conservative self-circle geometry and
        // minimum target count used for the actual native candidate/submission.
        return XaiverOffensiveAoePolicy.Allows(37032, new(actor.Position.X, actor.Position.Z), null, due.ToArray());
    }

    private unsafe bool TryObservedMedicine(ActionManager* manager, ulong target, long now)
    {
        if (target == 0 || now < nextMedicineAttempt) return false;
        nextMedicineAttempt = now + 1500;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return false;
        foreach (var row in XaiverMachinistMedicine.AvailableRows(job))
        {
            var item = XaiverBurstMedicineChoice.AvailableItemAction(row,
                inventory->GetInventoryItemCount(row, true) > 0,
                inventory->GetInventoryItemCount(row, false) > 0);
            if (item is not { } id) continue;
            if (manager->IsRecastTimerActive(ActionType.Item, id) ||
                manager->GetActionStatus(ActionType.Item, id, Self) != 0) return false;
            const string label = "意力爆發藥";
            if (Plugin.TrainingBlocksSubmission(row, label, target, itemProposal: true)) return false;
            if (!XaiverMachinistMedicine.ClaimCooldownRequest(job,medicineWindow,now,id)) return false;
            if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Item, id, Self, 65535), row))
                return false;
            nextMedicineAttempt = now + 5000;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            Plugin.Trace.Accepted(row, label, now, isItem: true);
            Status = $"已送出：{label}。";
            return true;
        }
        return false;
    }

    // Current official trait tiers and exact pinned PvE action rows. A learned
    // one-recast sync tier is still governed by ordinary native status, rather
    // than pretending the single-recast API has an accumulated charge counter.
    private static int ExpectedHealerChargeMaximum(uint job, uint row, int level) => (job, row) switch
    {
        (24, 3570) when level >= 60 => level >= 98 ? 2 : 1, // Tetragrammaton
        (33, 3614) when level >= 15 => level >= 98 ? 3 : level >= 78 ? 2 : 1, // Essential Dignity
        (33, 16556) when level >= 74 => level >= 88 ? 2 : 1, // Celestial Intersection
        (33, 3606) when level >= 6 => 2, // Lightspeed
        (40, 24289) when level >= 26 => 2, // Phlegma
        (40, 24307) when level >= 72 => 2, // Phlegma II
        (40, 24313) when level >= 82 => 2, // Phlegma III
        _ => 0,
    };

    private static unsafe bool HasVerifiedHealerCharge(ActionManager* manager, uint row, uint job, int level)
    {
        if (manager == null) return false;
        var expected = ExpectedHealerChargeMaximum(job, row, level);
        if (expected < 2) return false;
        var maximum = (int)ActionManager.GetMaxCharges(row, (uint)level);
        var current = (int)manager->GetCurrentCharges(row);
        // Missing/contradictory maximum cannot prove that a charged action
        // owns this slot; an actual positive partial or full count can.
        return maximum == expected && current >= 1 && current <= maximum;
    }

    private unsafe Spell Resolve(ActionManager* m, ulong target, string key, string[] upgrades, bool stationary, bool charged = false)
    {
        if (!rows.TryGetValue(key, out var baseRow)) return default;
        var adjusted = m->GetAdjustedActionId(baseRow);
        if (!Plugin.AllowsSkill(baseRow, adjusted)) return default;
        target = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);
        var name = adjusted == baseRow ? key : upgrades.FirstOrDefault(a => rows.TryGetValue(a, out var r) && adjusted == r);
        if (name is null || !XaiverCasterLivePolicy.CanBeginCast(ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted),stationary))
            return default;
        if (charged && (Plugin.ObjectTable.LocalPlayer is not { } chargeActor || chargeActor.ClassJob.RowId != job ||
            !HasVerifiedHealerCharge(m, adjusted, job, chargeActor.Level))) return default;
        if (XaiverTeachingForecast.Ready(m, adjusted, target)) return new(adjusted, target, name);
        if (!XaiverNativeHostileRange.OrdinaryGcdAllows(adjusted,target)) return default;
        var nativeRejected = XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action, adjusted, target), adjusted) != 0;
        var observedCharges = nativeRejected && charged ? (int)m->GetCurrentCharges(adjusted) : 0;
        if (!XaiverChargeReadiness.Allows(!nativeRejected, charged, observedCharges,
            observedCharges > 0 && m->GetActionStatus(ActionType.Action, adjusted, target, false) == 0))
            return default;
        return new(adjusted,target,name);
    }
    private readonly record struct Spell(uint Row, ulong Target, string Name) { public bool Valid => Row != 0; }
}
