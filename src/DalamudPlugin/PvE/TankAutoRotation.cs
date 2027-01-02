using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class TankAutoRotation : IRotation
{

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

    bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (job == XaiverTankJob.Gunbreaker && Plugin.JobGauges.Get<GNBGauge>().AmmoComboStep != 0)
            return false;
        if (job == XaiverTankJob.Paladin && Plugin.ObjectTable.LocalPlayer is { } actor &&
            actor.StatusList.Any(status => status.RemainingTime > 0 &&
                status.StatusId is SupplicationReadyStatus or SepulchreReadyStatus))
            return false;
        area = areaMode;
        return true;
    }

    void IRotation.Update(IPlayerCharacter player, IBattleNpc? enemy)
    {
        if (enemy is not null) Update(player, enemy);
        else { saltStability.Reset(); saltTarget = null; pullShieldRecovery.Reset(); }
    }

    private const ulong Self = 0xE000_0000;
    private const uint FightOrFlightStatus = 76;
    private const uint GoringBladeReadyStatus = 3847;
    private const uint DivineMightStatus = 2673;
    private const uint RequiescatStatus = 1368;
    private const uint ConfiteorReadyStatus = 3019;
    private const uint AtonementReadyStatus = 1902;
    private const uint SupplicationReadyStatus = 3827;
    private const uint SepulchreReadyStatus = 3828;
    private const uint SurgingTempestStatus = 2677;
    private const uint WarriorRuinationReadyStatus = 3834;
    private const uint WarriorWrathfulStatus = 3901;
    private const uint GunbreakerReadyToRipStatus = 1842;
    private const uint GunbreakerReadyToTearStatus = 1843;
    private const uint GunbreakerReadyToGougeStatus = 1844;
    private const uint GunbreakerReadyToBlastStatus = 2686;
    private const uint GunbreakerReadyToRazeStatus = 3839;
    private const uint BloodfestStatus = 5051;
    private const int DefensiveMpReserve = 3000;
    private const uint ScornStatus = 3837;
    private const uint TheBlackestNightAction = 7393;
    private const uint DarkKnightBloodWeaponStatus = 742;
    private const uint DarkKnightSaltedEarthStatus = 749;
    private const uint DarkKnightLowDeliriumStatus = 1972;
    private const uint DarkKnightEnhancedDeliriumStatus = 3836;
    private const uint BladeOfHonorReadyStatus = 3831;
    private const uint ReadyToReignStatus = 3840;
    private const uint ReadyToBreakStatus = 3886;

    private readonly Dictionary<string, uint> rows = new(StringComparer.Ordinal);
    private XaiverTankJob job;
    private bool area;
    private readonly XaiverObservedMedicineWindow medicineWindow = new();
    private long drkTeamPull=-1;
    private readonly HashSet<int> drkTeamMedicineSlots=new();
    private long nextMedicineAttempt;
    private long nextDefenseAttempt;
    private readonly XaiverTankDefenseReceipt defenseReceipt = new();
    private readonly XaiverTankPullDefenseNative pullDefense = new();
    private readonly XaiverTankPullShieldRecovery pullShieldRecovery = new();
    // Deliberately not reset by Start/Stop: pending activation must survive same-actor reentry.
    private readonly XaiverTankStanceReceipt stanceReceipt = new();
    private long nextStancePoll;
    private long nextAttempt;
    private readonly XaiverActionRejectionBackoff rejectedActions = new();
    private int weavesUsed;
    private float lastGcdElapsed;
    private readonly XaiverDrkGcdQueueCycle earlyDrkGcd = new();
    private readonly XaiverCasterMovement paladinMovement = new();
    private readonly XaiverDrkSaltNative saltStability = new();
    private IBattleNpc? saltTarget;
    internal void ResetSaltObservation() { saltStability.Reset(); saltTarget = null; }
    public string Status { get; private set; } = "關閉";

    public bool Start(uint jobRow, bool areaMode)
    {
        if (XaiverRotationEngine.FindPve(jobRow) is not { Adapter: XaiverPveAdapterKind.Tank, TankJob: { } nativeJob } rules)
            return false;
        job = nativeJob;
        var baseJob = rules.BaseJobRow;
        rows.Clear();
        var expected = rules.ActionNames.ToHashSet(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in XaiverLocalActionRows.KnownPveRows())
        {
            if (a.IsPvP) continue;
            if (XaiverLocalActionRows.Key(a) is not { } name) continue;
            if (a.ClassJob.RowId != jobRow && a.ClassJob.RowId != baseJob &&
                !(a.ClassJob.RowId == 0 && XaiverTankActionRows.IsKnownTransformation(
                    jobRow, a.RowId, a.ClassJobCategory.RowId, name)))
                continue;
            if (expected.Contains(name) && !rows.TryAdd(name, a.RowId))
                ambiguous.Add(name);
        }
        foreach (var name in ambiguous)
            rows.Remove(name);
        if (!rows.ContainsKey(rules.StarterAction))
        {
            Status = "無法驗證該職業的起手技能，未啟動。";
            return false;
        }
        area = areaMode;
        nextAttempt = 0;
        rejectedActions.Reset();
        medicineWindow.Reset(false);
        drkTeamPull=-1; drkTeamMedicineSlots.Clear();
        nextMedicineAttempt = 0;
        nextDefenseAttempt = 0;
        defenseReceipt.Reset();
        pullDefense.Reset();pullShieldRecovery.Reset();
        weavesUsed = 0;
        lastGcdElapsed = 0;
        earlyDrkGcd.Reset();
        paladinMovement.Reset();
        saltStability.Reset(); saltTarget = null;
        Status = area ? "已啟動坦克群體模式（預覽）。" : "已啟動坦克單體模式（預覽）。";
        return true;
    }

    public void Stop(string reason) { saltStability.Reset(); saltTarget = null; defenseReceipt.Reset(); pullDefense.Reset(); pullShieldRecovery.Reset(); medicineWindow.Reset(false); rejectedActions.Reset(); Status = reason; }

    public unsafe void Update(IPlayerCharacter actor, IBattleNpc? target, bool mitigationOnly = false)
    {
        if (target is null) mitigationOnly = true;
        // Use the same scoped footprint rule for candidates and native submission. Timeline is not in this scope.
        using var paladinAoe = job == XaiverTankJob.Paladin
            ? XaiverOffensiveAoeGuard.Begin(actor, target, paladinRotation: true)
            : job == XaiverTankJob.Gunbreaker
                ? XaiverOffensiveAoeGuard.Begin(actor, target, gunbreakerRotation: true)
                : job == XaiverTankJob.DarkKnight
                    ? XaiverOffensiveAoeGuard.Begin(actor, target, darkKnightRotation: true)
                    : (XaiverOffensiveAoeGuard.Scope?)null;
        var area = this.area && XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level);
        // A manually selected anchor must be close for self-centred attacks.
        var separation = target is null ? float.PositiveInfinity : Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(target.Position.X, target.Position.Z));
        var toHitbox = target is null ? float.PositiveInfinity : Math.Max(0, separation - Math.Max(0, target.HitboxRadius));
        var near = XaiverMeleeUptime.TankNear(toHitbox, area);
        var beyondApproachBuffer = XaiverMeleeUptime.BeyondApproachBuffer(toHitbox);
        var outsideMelee = XaiverMeleeUptime.OutsideMeleeReach(toHitbox);
        // A self-circle pack is proved by the exact engaged-enemy geometry above,
        // not by whether the selected enemy is itself within five yalms.
        var outerPack = area && outsideMelee &&
            target is not null && (target.StatusFlags & StatusFlags.InCombat) != 0 && toHitbox <= 20;
        var paladinRanged = job == XaiverTankJob.Paladin && float.IsFinite(toHitbox) && toHitbox <= 25;
        var darkKnightRanged = job == XaiverTankJob.DarkKnight && float.IsFinite(toHitbox) && toHitbox <= 20;
        var canUseShortRangedAnchor = target is not null && outsideMelee && (job is XaiverTankJob.Warrior or XaiverTankJob.Gunbreaker) &&
            XaiverTankBurstPreparation.MayUseRangedAnchor(toHitbox, 20, XaiverVisibleRangedEngagement.RangedEngaged(actor,target));
        // Keep utility/defensive processing alive inside the approach band, even when no attack can land.
        var withinApproachBuffer = float.IsFinite(toHitbox) && !beyondApproachBuffer;
        if (!mitigationOnly && !near && !withinApproachBuffer && !paladinRanged && !darkKnightRanged && !canUseShortRangedAnchor)
        {
            Status = "目標不在近戰範圍，請靠近後再試。";
            XaiverLiveDiagnostics.Gate(XaiverDecisionReason.PlannerRangeGate);
            // The visible selected enemy can remain alive outside every offensive
            // lane. This is not a reason to suppress the existing independent
            // native self-buster/raidwide selector. Demote only a positively
            // identified distant visible target to the existing targetless defense
            // path, before pull/queue/attack observation. Do not change selection.
            var maximumOffensiveReach = job == XaiverTankJob.Paladin ? 25 : 20;
            if (target is null || !float.IsFinite(toHitbox) || toHitbox <= maximumOffensiveReach ||
                !float.IsFinite(target.HitboxRadius) || target.HitboxRadius < 0 || target.Address == 0 ||
                Plugin.TargetManager.Target is not IBattleNpc visible ||
                visible.GameObjectId != target.GameObjectId || visible.Address != target.Address ||
                !XaiverPveTarget.CanDamage(visible)) return;
            mitigationOnly = true;
            target = null;
        }
        var now = Environment.TickCount64;
        var jobRow = actor.ClassJob.RowId;
        saltTarget = !mitigationOnly && job == XaiverTankJob.DarkKnight ? target : null;
        // Observe across normal cadence/busy/GCD gates, without holding any other action.
        var saltSettled = saltStability.Observe(actor, saltTarget, now);
        // If the ordinary controller would have had no offensive target, retain
        // its independent targetless defense path; never borrow the new ranged
        // evidence for pull/raidwide/buster predicates.
        var rangedTargetlessDefense = XaiverVisibleRangedEngagement.TargetlessDefense;
        if(mitigationOnly||rangedTargetlessDefense)pullDefense.Reset();
        var pullProof=mitigationOnly||rangedTargetlessDefense?null:pullDefense.Read(actor,target,now);
        // Observe the exact granted pull evidence and own native shield before
        // cadence, animation lock or GCD gates. Do not infer a shield from UseAction.
        var confirmedPullProof=pullProof is {} sample && sample.Fresh(sample.Scope,sample.Options,now,actor.CurrentHp,actor.MaxHp)
            ? pullProof : null;
        var ownTbn=jobRow==32?OwnTbnRemaining(actor):null;
        var earlyBrokenTbn=pullShieldRecovery.Active && pullShieldRecovery.Observe(confirmedPullProof,now,ownTbn);

        var medicineEffect = XaiverMedicineEffects.For(jobRow);
        var medicineSeconds = 0f;
        if (medicineEffect is { } effect)
        {
            if (effect.GaugeShadow && actor.Level >= effect.MinimumLevel)
                medicineSeconds = Plugin.JobGauges.Get<DRKGauge>().ShadowTimeRemaining / 1000f;
            else if (!effect.GaugeShadow)
                foreach (var status in actor.StatusList)
                    if (status.SourceId == actor.EntityId && status.StatusId == effect.Status)
                    {
                        medicineSeconds = status.RemainingTime;
                        break;
                    }
            medicineWindow.Observe(now, medicineSeconds, effect.Duration);
        }
        var stationary = job != XaiverTankJob.Paladin ||
            paladinMovement.Observe(actor.Position, now).Stationary;
        if (now < nextAttempt && !Plugin.IsTeachingProbe)
            return;
        var m = ActionManager.Instance();
        if (XaiverTankRuntimeDiagnostics.BusyReason(m, actor, now) is { } busy)
        {
            XaiverLiveDiagnostics.Gate(busy);
            nextAttempt = now + 16;
            return;
        }
        nextAttempt = now + XaiverActionCadence.PollMilliseconds;
        var first = job switch
        {
            XaiverTankJob.Paladin => "Fast Blade", XaiverTankJob.Warrior => "Heavy Swing",
            XaiverTankJob.DarkKnight => "Hard Slash", _ => "Keen Edge"
        };
        // This row reads the GCD clock only; skill switches still gate all outgoing actions.
        if (!rows.TryGetValue(first, out var gcdReference) || gcdReference == 0)
        {
            Status = "無法讀取坦克的公共冷卻。";
            XaiverLiveDiagnostics.Gate(XaiverDecisionReason.SkillData);
            return;
        }
        bool gcd = XaiverTeachingForecast.NextGcd(m, gcdReference) || !m->IsRecastTimerActive(ActionType.Action, gcdReference);
        var cycle = gcd ? 0 : m->GetRecastTime(ActionType.Action, gcdReference);
        var elapsed = gcd ? 0 : m->GetRecastTimeElapsed(ActionType.Action, gcdReference);
        var remaining = XaiverTeachingForecast.WeaveRemaining(cycle - elapsed, m->AnimationLock);
        if (XaiverTankRuntimeDiagnostics.GcdRemainingReason(remaining) is { } gcdReason)
        {
            XaiverLiveDiagnostics.Gate(gcdReason);
            return;
        }
        if (gcd || XaiverWeaveBudget.ObservedNewCycle(lastGcdElapsed, elapsed))
        {
            weavesUsed = 0;
            earlyDrkGcd.Reset();
        }
        lastGcdElapsed = elapsed;
        // Do not use the prequeue lane when a timeline is armed or the user is training;
        // the original native-ready dispatch remains unchanged in those scopes.
        bool earlyGcd = !gcd && !earlyDrkGcd.Attempted && !mitigationOnly && target is not null &&
            job == XaiverTankJob.DarkKnight && actor.Level == 70 && !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
            !Plugin.TimelinePlayback.IsArmed && !Plugin.TimelinePlayback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.Active &&
            !XaiverVisibleRangedEngagement.Active &&
            XaiverDrkNativeGcdQueue.InWindow(cycle, elapsed, Plugin.GcdQueueAheadSeconds) && XaiverDrkNativeGcdQueue.StableUntilHandoff(m->Combo.Timer, remaining);
        var ordinaryEarly = !mitigationOnly && (job != XaiverTankJob.DarkKnight || actor.Level != 70) &&
            !(job == XaiverTankJob.DarkKnight &&
                XaiverDrkDeliriumQueuePriority.ShouldWait(m,actor,target,near || outerPack,area,gcdReference,
                    name=>rows.GetValueOrDefault(name))) &&
            !XaiverVisibleRangedEngagement.Active && XaiverOrdinaryGcdQueue.TryOpen(m, gcdReference);
        gcd |= earlyGcd || ordinaryEarly;
        var weave = !gcd && XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd: XaiverWeaveBudget.IsShortCycle(cycle), animationLock: XaiverTeachingForecast.WeaveLock(m->AnimationLock));
        if (!gcd && !weave)
        { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.NoWeaveWindow); XaiverMitigationObservation.Gate(actor,now,XaiverMitigationJournal.Diagnostic.NoWeave,tank:true);XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseWeave);return; }

        if (!mitigationOnly && target is not null && weave && XaiverJobUtilityWeave.Find(m, actor, target) is { } utility)
        {
            if (Submit(m, new(utility.Row, utility.Target, utility.Name), weave: true, weaveReference: gcdReference))
            {
                weavesUsed++;
                return;
            }
            if (Plugin.IsTraining) return;
        }

        var singleTarget = target?.GameObjectId ?? 0;
        var visibleAtEntry = Plugin.TargetManager.Target?.GameObjectId ?? 0;
        // Continuation and a committed Gunbreaker combo retain their legal weave, except an urgent verified self-buster.
        // Utility/mitigation already had first priority; no use during teaching or out of combat.
        var continuationPending = job == XaiverTankJob.Gunbreaker &&
            (Plugin.JobGauges.Get<GNBGauge>().AmmoComboStep != 0 || actor.StatusList.Any(status =>
                status.SourceId == actor.EntityId && status.RemainingTime > 0 && status.StatusId is
                    GunbreakerReadyToRipStatus or GunbreakerReadyToTearStatus or GunbreakerReadyToGougeStatus or
                    GunbreakerReadyToBlastStatus or GunbreakerReadyToRazeStatus));
        // Only a current native event lease can pass the ordinary timeline
        // exclusion. A failed typed selection never falls through to ordinary
        // mitigation or BMR prediction.
        var timelineOwnsDefense = Plugin.TimelinePlayback.IsArmed ||
            Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active;
        var gigaflare = timelineOwnsDefense && !Plugin.TimelineExecutor.Active
            ? Plugin.TimelinePlayback.PartyRaidwideLease(actor.GameObjectId,jobRow,now) : null;
        if(timelineOwnsDefense && gigaflare is null)
            XaiverMitigationObservation.Gate(actor,now,XaiverMitigationJournal.Diagnostic.Timeline,tank:true);
        // Observational only: report the same existing gates before the selector.
        if (timelineOwnsDefense && gigaflare is null)
            XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseTimeline);
        else if (now < nextDefenseAttempt && !earlyBrokenTbn)
            XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseCadence);
        else if (!weave && !mitigationOnly && !rangedTargetlessDefense)
            XaiverMitigationObservation.TankGate(actor,now,XaiverDecisionReason.TankDefenseWeave);
        if ((now >= nextDefenseAttempt || earlyBrokenTbn) && XaiverTankDefensePolicy.Legal(
                (Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(jobRow) == true ||
                 Plugin.SavedJobOptionConfiguration?.AutoTankRaidwideFor(jobRow) == true ||
                 Plugin.SavedJobOptionConfiguration?.AutoReprisalFor(jobRow) == true),
                Plugin.Condition[ConditionFlag.InCombat], Plugin.IsTraining || Plugin.IsTeachingProbe,
                timelineOwnsDefense && gigaflare is null,
                XaiverTankDefensePolicy.DefenseWindow(weave, gcd, mitigationOnly || rangedTargetlessDefense, target is not null && !rangedTargetlessDefense,
                    mitigationOnly && target is not null && XaiverPveTarget.HasConfirmedInvulnerability(target)), false) &&
            XaiverTankDefenseWeave.Find(m, actor, now, defenseReceipt, targetless: target is null || rangedTargetlessDefense, continuationPending: continuationPending, gigaflare: gigaflare,
                pullProof:pullProof,pullSelected:rangedTargetlessDefense?0:target?.GameObjectId??0) is { } defense &&
            (now >= nextDefenseAttempt || defense.Event is null && earlyBrokenTbn))
        {
            // Complete the lease immediately when native submission succeeds.
            // Do not mark a failed send, and never hand ownership to BMR.
            if (gigaflare is { } pending &&
                (Plugin.TimelinePlayback.PartyRaidwideLease(actor.GameObjectId,jobRow,now) != pending ||
                 XaiverTankDefenseWeave.Find(m, actor, now, defenseReceipt, targetless: target is null || rangedTargetlessDefense,
                     continuationPending: continuationPending, gigaflare: pending) != defense))
                return;
            if (gigaflare is null && defense.Event is {BossModOnly:false} ordinaryEvent &&
                (XaiverNativeDamageEventSpec.IsExactRange100Raidwide(ordinaryEvent.Action) ||
                 (target is null || rangedTargetlessDefense) && XaiverNativeDamageEventSpec.IsNewOrdinaryAid(ordinaryEvent.Action)) &&
                XaiverTankDefenseWeave.Find(m,actor,now,defenseReceipt,targetless:target is null || rangedTargetlessDefense,continuationPending:continuationPending)!=defense)
                return;
            // A trash-only Reprisal is distinct from the original exact raidwide
            // event. Recheck the same visible target, native state, proof, and
            // safe pack immediately before the sole original sender.
            if (defense.Event is null && defense.Move.Row==7535 &&
                (target is null || mitigationOnly || rangedTargetlessDefense || visibleAtEntry!=target.GameObjectId ||
                 Plugin.TargetManager.Target?.GameObjectId!=visibleAtEntry ||
                 XaiverTankDefenseWeave.Find(m,actor,Environment.TickCount64,defenseReceipt,
                    continuationPending:continuationPending,pullProof:pullProof,pullSelected:visibleAtEntry)!=defense))
                return;
            if (Submit(m, new(defense.Move.Row, defense.Move.Target, defense.Move.Name), weave: true, weaveReference: weave ? gcdReference : 0,
                onAccepted: gigaflare is { } acceptedLease
                    ? () => XaiverTankDefenseWeave.CompleteTypedAcceptance(acceptedLease,now,defenseReceipt,defense.Event)
                    : null, independentDefense: defense))
            {
            // Await the native buff/debuff, never stack a second mitigation during the same short cast.
            if (defense.Event is { } accepted)
            {
                if (gigaflare is null) defenseReceipt.Accepted(accepted,defense.MatchedBmrRaidwide);
                XaiverMitigationObservation.Tank(actor,accepted,now,XaiverMitigationJournal.Decision.Accepted,
                    "原生技能提交成功，不代表傷害已命中。",defense.Move.Row);
                // MatchedBmrRaidwide is from the actual selection sample and
                // only latches an overlapping impact, not any unrelated hint.
            }
            nextDefenseAttempt = now + 5000;
            pullShieldRecovery.Reset();
            if(defense.Event is null && defense.Move.Row==TheBlackestNightAction)
                pullShieldRecovery.Arm(confirmedPullProof,now,ownTbn);
            weavesUsed++;
            return;
            }
            if (defense.Event is { } rejected)
                XaiverMitigationObservation.Tank(actor,rejected,now,XaiverMitigationJournal.Decision.Rejected,
                    "原生技能未接受提交。",defense.Move.Row);
        }
        if (mitigationOnly) return;
        if (target is null) return;
        if (weave && !continuationPending && TryPrepareStance(actor, now, weave: true, weaveReference: gcdReference))
        {
            weavesUsed++;
            return;
        }

        var source = actor.EntityId;
        var mp = (int)actor.CurrentMp;
        if (mp is < 0 or > 10000)
            return;
        // User elapsed-time mode is independent of a burst starter but retains
        // ordinary defense, stance, continuation, target and full item-weave gates.
        if (near && weave && !continuationPending && !Plugin.IsTraining &&
            Plugin.Condition[ConditionFlag.InCombat] && Plugin.GetBurstMedicineConfiguration() is { } timedConfig &&
            (XaiverMachinistMedicine.TimedDue(jobRow,timedConfig,medicineWindow,now,
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed!=0,XaiverWeaveBudget.IsShortCycle(cycle),remaining,true,false)) ||
             XaiverMachinistMedicine.CooldownDue(m,jobRow,timedConfig,medicineWindow,now,
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed!=0,XaiverWeaveBudget.IsShortCycle(cycle),remaining,true,false))) &&
            TryObservedMedicine(m,actor.GameObjectId,now,jobRow,gcdReference))
        {
            if(XaiverMachinistMedicine.TimedMode(jobRow,timedConfig))medicineWindow.Timed.Accepted();
            weavesUsed++;return;
        }

        var previous = m->Combo.Timer > 0 ? m->Combo.Action : 0;
        var single = default(ResolvedAction);
        var group = default(ResolvedAction);
        var choices = new Dictionary<XaiverTankIntent, ResolvedAction>();
        var align60 = Plugin.TankAlign60For(actor.ClassJob.RowId);
        int gauge = 0, capacity = 100;
        int reservedMp = DefensiveMpReserve;
        bool free = false, darkArts = false, burst = false;
        bool? cartridgePressure = null;
        bool Known(string name) => rows.ContainsKey(name);
        float Remaining(uint id) => actor.StatusList.Where(s => s.SourceId == source && s.StatusId == id &&
            float.IsFinite(s.RemainingTime) && s.RemainingTime > 0).Select(s => s.RemainingTime).DefaultIfEmpty(0).Max();
        bool Own(uint id) => Remaining(id) > 0;
        bool Prior(string name) => rows.GetValueOrDefault(name) is uint row && row != 0 && previous == row;
        ResolvedAction Ready(string name, ulong on, params string[] upgrades) =>
            GetReady(m, on, name, false, upgrades, earlyGcd ? gcdReference : 0);
        ResolvedAction RankedReady(string parent, string upgrade, int unlockLevel, ulong on)
        {
            if (actor.Level < unlockLevel)
                return Ready(parent, on);
            return ProvenFollowup(parent, upgrade, on);
        }
        ResolvedAction ProvenFollowup(string parent, string upgrade, ulong on)
        {
            // Use the alternate exact row only after the caller proves the rank/proc/stage.
            // The native status API still validates range, unlocks, recast, and the target.
            if (!rows.TryGetValue(parent, out var baseRow) || !rows.TryGetValue(upgrade, out var upgradedRow) ||
                !Plugin.AllowsSkill(baseRow, upgradedRow))
                return default;
            var adjusted = Ready(parent, on, upgrade);
            if (adjusted.Name == upgrade) return adjusted;
            var direct = Ready(upgrade, on);
            return direct.Name == upgrade ? direct : default;
        }
        // Only exact current non-hotbar morphs from the existing priority lanes may
        // defer a speculative ordinary filler. Never grant native queue eligibility,
        // invent a stage, change target, or use a disabled/unready morph.
        bool WaitMorphedGcd(string parent, string next, uint root, uint expected,
            int minimumLevel, ulong on)
        {
            if (!ordinaryEarly || actor.Level < minimumLevel || target is null ||
                rows.GetValueOrDefault(parent) != root || rows.GetValueOrDefault(next) != expected ||
                m->GetAdjustedActionId(root) != expected || !Plugin.AllowsSkill(root, expected) ||
                !XaiverPveTarget.CanDamage(target) ||
                !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(expected, out var data) ||
                data.RowId != expected || data.ClassJob.RowId != 0 || data.ClassJobLevel != minimumLevel ||
                data.ClassJobCategory.RowId != (jobRow == 19 ? 20u : 22u) ||
                data.IsPvP || data.IsPlayerAction || data.IsRoleAction || data.AffectsPosition || data.TargetArea ||
                data.Cast100ms != 0 || data.ActionCategory.RowId is not (2 or 3) ||
                XaiverLocalActionRows.Key(data) != next) return false;
            on = XaiverOffensiveAoeGuard.ResolveTarget(expected, on);
            if (!XaiverNativeHostileRange.Allows(expected, on) ||
                !XaiverOffensiveAoeGuard.CandidateAllowed(expected) ||
                (on == Self ? !data.CanTargetSelf : !data.CanTargetHostile)) return false;
            var shared = m->GetRecastGroup((int)ActionType.Action, gcdReference);
            var primary = m->GetRecastGroup((int)ActionType.Action, expected);
            var additional = m->GetAdditionalRecastGroup(ActionType.Action, expected);
            if (shared < 0 || primary != shared && additional != shared) return false;
            var separate = primary == shared ? additional : primary;
            if (separate >= 0 && separate != shared)
            {
                var cooldown = m->GetRecastGroupDetail(separate);
                if (cooldown == null || cooldown->IsActive) return false;
            }
            return m->GetActionStatus(ActionType.Action, expected, on, false) == 0;
        }
        ResolvedAction RangedAnchor() =>
            canUseShortRangedAnchor && !continuationPending ? Ready(job == XaiverTankJob.Warrior ? "Tomahawk" : "Lightning Shot", singleTarget) : default;
        if (!near && !outerPack && canUseShortRangedAnchor && !continuationPending)
        {
            if (gcd && !Submit(m, RangedAnchor())) Status = "目前沒有可用的坦克遠距技能。";
            return;
        }
        bool TryPaladinRangedFiller()
        {
            if (job != XaiverTankJob.Paladin || !paladinRanged || !outsideMelee) return false;
            var engaged = XaiverVisibleRangedEngagement.RangedEngaged(actor,target);
            var rangedOptions = Plugin.PaladinRangedOptions;
            var holy = rangedOptions.HasFlag(XaiverPaladinRangedOptions.HolySpirit)
                ? Ready("Holy Spirit", singleTarget) : default;
            var holyLegal = holy.IsValid && XaiverTankBurstPreparation.MayCastRangedHolySpirit(actor.Level, engaged, toHitbox,
                ActionManager.GetAdjustedCastTime(ActionType.Action, holy.Id), stationary);
            var shieldFallback = XaiverPaladinRangedPolicy.MayFallbackToShieldLob(rangedOptions, holyLegal);
            // A valid preferred cast retains ownership of this attempt. Do not
            // double-submit another GCD after a native rejection or changed gate.
            if (holyLegal) return Submit(m, holy);
            return shieldFallback && XaiverTankBurstPreparation.MayUseRangedAnchor(toHitbox, 20, engaged) &&
                Submit(m, Ready("Shield Lob", singleTarget));
        }
        float EnabledCooldown(string name)
        {
            var action = Resolve(m, name, []);
            if (!action.IsValid) return float.PositiveInfinity;
            if (!m->IsRecastTimerActive(ActionType.Action, action.Id)) return 0;
            return m->GetRecastTime(ActionType.Action, action.Id) -
                   m->GetRecastTimeElapsed(ActionType.Action, action.Id);
        }
        float RawCooldown(uint row)
        {
            if (row == 0) return float.PositiveInfinity;
            if (!m->IsRecastTimerActive(ActionType.Action, row)) return 0;
            var left = m->GetRecastTime(ActionType.Action, row) - m->GetRecastTimeElapsed(ActionType.Action, row);
            return float.IsFinite(left) && left >= 0 ? left : float.PositiveInfinity;
        }
        bool? ReadQuestUnlock(uint row)
        {
            if (row == 0 || !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(row, out var action) || action.IsPvP)
                return null;
            var link = action.UnlockLink.RowId;
            if (link == 0) return true;
            var ui = UIState.Instance();
            return ui == null ? null : ui->IsUnlockLinkUnlockedOrQuestCompleted(link);
        }
        bool UnlockedQuestAction(uint row) => ReadQuestUnlock(row) == true;
        void Add(XaiverTankIntent intent, string name, ulong on, params string[] upgrades)
        {
            if (Ready(name, on, upgrades) is { IsValid: true } a)
                choices[intent] = a;
        }

        bool TryPrepareTankBurst(ResolvedAction selected)
        {
            if (medicineEffect is not { } prepMed || actor.Level < prepMed.MinimumLevel || !near || continuationPending ||
                !selected.IsValid || selected.Id != prepMed.Action || !weave || Plugin.IsTraining ||
                !Plugin.Condition[ConditionFlag.InCombat] || !Plugin.AllowsSkill(prepMed.Action) ||
                Plugin.GetBurstMedicineConfiguration() is not { } prepConfig ||
                !XaiverMachinistMedicine.IsAutomaticEnabled(jobRow, prepConfig) ||
                !XaiverMachinistMedicine.BurstMode(jobRow,prepConfig,medicineWindow) ||
                !medicineWindow.MayPrepareSelectedWindow(now, prepConfig.MedicineStartFor(jobRow), true,
                    XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0,
                        XaiverWeaveBudget.IsShortCycle(cycle), remaining, true, false)) ||
                !TryObservedMedicine(m, actor.GameObjectId, now, jobRow, gcdReference)) return false;
            medicineWindow.AcceptedPreparation();
            weavesUsed++;
            return true;
        }

        switch (job)
        {
            case XaiverTankJob.Paladin:
                gauge = Plugin.JobGauges.Get<PLDGauge>().OathGauge;
                single = Prior("Riot Blade") ? RankedReady("Rage of Halone", "Royal Authority", 60, singleTarget) :
                    Prior("Fast Blade") && Known("Riot Blade") ? Ready("Riot Blade", singleTarget) : Ready(first, singleTarget);
                // A new Lv60+ Paladin may still be quest-locked to the original rank.
                // Only exact native Riot -> Rage evidence can recover that combo;
                // do not downgrade an unlocked/disabled/unready Royal Authority.
                if (gcd && !single.IsValid && Prior("Riot Blade") &&
                    XaiverTankQuestSyncNative.ReadyRageAfterLockedRoyal(m, actor, target,
                        rows.GetValueOrDefault("Rage of Halone"), rows.GetValueOrDefault("Royal Authority")))
                    single = Ready("Rage of Halone", singleTarget);
                if (near || outerPack)
                    group = Prior("Total Eclipse") && Known("Prominence") ? Ready("Prominence", Self) : Ready("Total Eclipse", Self);
                var recast = ActionManager.GetAdjustedRecastTime(ActionType.Action, gcdReference) / 1000f;
                var divineMight = Remaining(DivineMightStatus);
                var requiescatActive = Own(RequiescatStatus);
                var paladinFiller = area && group.IsValid ? group.Name : single.Name;
                var spendDivineMight = XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(actor.Level,
                    divineMight, recast, paladinFiller == "Royal Authority", paladinFiller == "Prominence");
                if (actor.Level >= 64)
                {
                    if (requiescatActive || spendDivineMight || (!near && divineMight > 0))
                        Add(XaiverTankIntent.HolySpirit, "Holy Spirit", singleTarget);
                    if (near && actor.Level >= 72 && (divineMight > 0 || requiescatActive))
                        Add(XaiverTankIntent.HolyCircle, "Holy Circle", Self);
                }
                if (gcd)
                {
                    if (WaitMorphedGcd("Confiteor", "Blade of Faith", 16459, 25748, 90, singleTarget) ||
                        WaitMorphedGcd("Confiteor", "Blade of Truth", 16459, 25749, 90, singleTarget) ||
                        WaitMorphedGcd("Confiteor", "Blade of Valor", 16459, 25750, 90, singleTarget)) return;
                    var spell = actor.Level >= 80 ? Ready("Confiteor", singleTarget, "Blade of Faith", "Blade of Truth", "Blade of Valor") : default;
                    if (actor.Level >= 80 && spell.Name is not ("Blade of Faith" or "Blade of Truth" or "Blade of Valor"))
                    {
                        // Sustained combo history can recover a stale hotbar adjustment without guessing a blade.
                        var expectedBlade = Prior("Confiteor") ? "Blade of Faith" : Prior("Blade of Faith") ? "Blade of Truth"
                            : Prior("Blade of Truth") ? "Blade of Valor" : null;
                        spell = expectedBlade is not null && actor.Level >= 90 ? ProvenFollowup("Confiteor", expectedBlade, singleTarget) :
                            Own(ConfiteorReadyStatus) ? Ready("Confiteor", singleTarget) : default;
                    }
                    if (spell.IsValid && Submit(m, spell)) return;
                    var goring = Remaining(GoringBladeReadyStatus);
                    var preferGoringToSmallPack = area && near && goring > 0 && actor.Level is >= 68 and < 72 &&
                        XaiverTankBurstPreparation.MayUseSyncedPaladinGoringBlade(actor.Level,
                            CountEngagedSplash(actor, target, actor.Position, 5, limit: 4));
                    var useGoring = near && XaiverTankBurstPreparation.MayUseGoringBlade(area && !preferGoringToSmallPack, goring,
                        Own(FightOrFlightStatus), recast);
                    var lastDivineGcd = near && mp >= 1000 &&
                        XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(divineMight, recast) &&
                        !(area && choices.ContainsKey(XaiverTankIntent.HolyCircle));
                    // An expiring proc beats Goring inside the buff window, unless both are expiring.
                    if (lastDivineGcd && !(useGoring && XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(goring, recast)) &&
                        Submit(m, choices.GetValueOrDefault(XaiverTankIntent.HolySpirit))) return;
                    var follow = actor.Level >= 76 && near && !area
                        ? Own(SepulchreReadyStatus) ? ProvenFollowup("Atonement", "Sepulchre", singleTarget) :
                          Own(SupplicationReadyStatus) ? ProvenFollowup("Atonement", "Supplication", singleTarget) :
                          Own(AtonementReadyStatus) ? Ready("Atonement", singleTarget) : default
                        : default;
                    var waitingFollow = actor.Level >= 76 && near && !area
                        ? Own(SepulchreReadyStatus) && WaitMorphedGcd("Atonement", "Sepulchre", 16460, 36919, 76, singleTarget) ? "Sepulchre" :
                          Own(SupplicationReadyStatus) && WaitMorphedGcd("Atonement", "Supplication", 16460, 36918, 76, singleTarget) ? "Supplication" : null
                        : null;
                    var saveFollow = useGoring && (follow.IsValid || waitingFollow is not null) && XaiverTankWindowPolicy.SavePaladinFollowup(
                        (waitingFollow ?? follow.Name) switch
                        {
                            "Sepulchre" => Remaining(SepulchreReadyStatus),
                            "Supplication" => Remaining(SupplicationReadyStatus),
                            "Atonement" => Remaining(AtonementReadyStatus),
                            _ => 0,
                        }, goring, Remaining(FightOrFlightStatus), recast);
                    if (saveFollow && waitingFollow is not null) return;
                    if (saveFollow && Submit(m, follow)) return;
                    if (useGoring && Submit(m, Ready("Goring Blade", singleTarget))) return;
                    if (waitingFollow is not null) return;
                    if (!saveFollow && follow.IsValid && Submit(m, follow)) return;
                }
                var fightOrFlight = rows.GetValueOrDefault("Fight or Flight");
                var alignMagicBurst = align60 && fightOrFlight != 0 && Plugin.AllowsSkill(fightOrFlight);
                var honor = default(ResolvedAction);
                var honorSeconds = Remaining(BladeOfHonorReadyStatus);
                if (weave && honorSeconds > 0 &&
                    Plugin.AllowsSkill(rows.GetValueOrDefault("Requiescat"), rows.GetValueOrDefault("Imperator")))
                {
                    honor = Ready("Requiescat", singleTarget, "Blade of Honor");
                    if (!honor.IsValid) honor = Ready("Imperator", singleTarget, "Blade of Honor");
                    if (honor.Name != "Blade of Honor") honor = Ready("Blade of Honor", singleTarget);
                }
                if (weave)
                {
                    var requiescat = rows.GetValueOrDefault("Requiescat");
                    var requiescatSoon = align60 && actor.Level is >= 68 and < 72 && toHitbox > 3 &&
                        EnabledCooldown("Requiescat") is >= 0 and <= 3 && UnlockedQuestAction(requiescat);
                    var physicalBurst = XaiverTankBurstPreparation.MayStartSyncedPaladinFightOrFlight(actor.Level,
                        toHitbox, requiescatSoon) ? Ready("Fight or Flight", Self) : default;
                    var magicBurst = actor.Level >= 68 && XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(
                        actor.Level, alignMagicBurst, Own(FightOrFlightStatus),
                        actor.Level is >= 68 and < 72 ? RawCooldown(fightOrFlight) : float.PositiveInfinity)
                        ? RankedReady("Requiescat", "Imperator", 96, singleTarget) : default;
                    var honorReady = honor.Name == "Blade of Honor" ? honor : default;
                    var honorFirst = XaiverTankBurstPreparation.ShouldUsePaladinHonorBeforeFightOrFlight(
                        physicalBurst.IsValid, Own(FightOrFlightStatus), honorSeconds, recast);
                    if ((!honorFirst || !honorReady.IsValid) && TryPrepareTankBurst(physicalBurst)) return;
                    if (TryOffGcd(m, gcdReference, honorFirst ? honorReady : default, physicalBurst,
                            honorFirst ? default : honorReady, magicBurst,
                            near && actor.Level >= 50 ? Ready("Circle of Scorn", Self) : default,
                            RankedReady("Spirits Within", "Expiacion", 86, singleTarget))) return;
                }
                if (!near && !outerPack)
                {
                    // A confirmed Divine Might/Requiescat cast is part of the rotation.
                    // The optional ranged filler must not suppress it outside the melee circle.
                    if (gcd && mp >= 1000 &&
                        choices.TryGetValue(XaiverTankIntent.HolySpirit, out var buffedHolySpirit) &&
                        Submit(m, buffedHolySpirit)) return;
                    if (gcd && !TryPaladinRangedFiller())
                        Status = "目標在近戰範圍外，目前沒有可用的遠距技能。";
                    return;
                }
                break;

            case XaiverTankJob.Warrior:
                gauge = Plugin.JobGauges.Get<WARGauge>().BeastGauge;
                free = actor.Level >= 70 && Own(1177);
                var tempest = Remaining(SurgingTempestStatus);
                var eyeAvailable = actor.Level >= 50 && UnlockedQuestAction(rows.GetValueOrDefault("Storm's Eye")) &&
                    Resolve(m, "Storm's Eye", []).IsValid;
                var mythrilAvailable = actor.Level >= 40 && UnlockedQuestAction(rows.GetValueOrDefault("Mythril Tempest")) &&
                    Resolve(m, "Mythril Tempest", []).IsValid;
                var singleTempestRoute = eyeAvailable && Resolve(m, "Maim", []).IsValid && Resolve(m, first, []).IsValid;
                var groupTempestRoute = area && mythrilAvailable && Resolve(m, "Overpower", []).IsValid;
                var canEstablishTempest = singleTempestRoute || groupTempestRoute;
                area = XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(
                    area, singleTempestRoute, groupTempestRoute, tempest);
                var canBeginWarriorBurst = XaiverTankBurstPreparation.MayStartWarriorBurst(canEstablishTempest, tempest > 0);
                var canActivateWarriorBurst = XaiverTankBurstPreparation.MayActivateWarriorBurst(canEstablishTempest, tempest);
                burst = !free && canActivateWarriorBurst;
                single = Prior("Maim") ? Ready(tempest <= 12 && eyeAvailable
                        ? "Storm's Eye" : "Storm's Path", singleTarget) :
                    Prior("Heavy Swing") && Known("Maim") ? Ready("Maim", singleTarget) : Ready(first, singleTarget);
                // A known and enabled Eye may still fail the native availability check.
                // Preserve the Maim finisher rather than dropping straight to Heavy Swing.
                if (gcd && !area && XaiverTankWindowPolicy.TryWarriorPath(actor.Level, Prior("Maim"),
                        tempest <= 12 && eyeAvailable, single.IsValid))
                    single = Ready("Storm's Path", singleTarget);
                group = Prior("Overpower") && mythrilAvailable ? Ready("Mythril Tempest", Self) : Ready("Overpower", Self);
                var warriorGcdSeconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, gcdReference) / 1000f;
                var refreshCombo = area ? group : single;
                // Lv70 Mythril Tempest grants Tempest but no gauge until its Lv74 trait.
                var refreshRouteReady = refreshCombo.IsValid && (area
                    ? groupTempestRoute : singleTempestRoute) &&
                    refreshCombo.Name is "Heavy Swing" or "Maim" or "Storm's Eye" or "Overpower" or "Mythril Tempest";
                var refreshGaugeGain = refreshCombo.Name is "Maim" or "Storm's Eye" ? 10 : 0;
                var refreshBeforePaidSpender = gcd && XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(
                    actor.Level, tempest, warriorGcdSeconds, refreshRouteReady, free, gauge, refreshGaugeGain);
                // Do not strand three observed Inner Release stacks when Tempest expired or wasn't applied.
                if ((free || canBeginWarriorBurst || gauge >= 90) && !refreshBeforePaidSpender)
                {
                    string[] singleRanks = actor.Level >= 80 ? ["Fell Cleave", "Inner Chaos"] :
                        actor.Level >= 54 ? ["Fell Cleave"] : [];
                    string[] areaRanks = actor.Level >= 72 ? ["Decimate", "Chaotic Cyclone"] :
                        actor.Level >= 60 ? ["Decimate"] : [];
                    if (actor.Level >= 35) Add(XaiverTankIntent.BeastSingleSpender, "Inner Beast", singleTarget, singleRanks);
                    // A real rejection of the optional paid Fell Cleave may yield
                    // to the already valid combo; never abandon free/proc spenders
                    // or overcap the gauge to recover an unproven fallback.
                    if (gcd && !area && !free && !Own(1897) && gauge >= 50 && single.IsValid &&
                        choices.TryGetValue(XaiverTankIntent.BeastSingleSpender, out var paid) &&
                        XaiverOptionalHostileGcdRetry.ShouldYield(m, rejectedActions, paid.Id, paid.Target,
                            single.Id, single.Target, now, gauge, 20, protectedSequence: false))
                        choices.Remove(XaiverTankIntent.BeastSingleSpender);
                    if (actor.Level >= 45) Add(XaiverTankIntent.BeastAreaSpender, "Steel Cyclone", Self, areaRanks);
                }
                string[] burstRanks = actor.Level >= 70 ? ["Inner Release"] : [];
                if (canActivateWarriorBurst)
                    Add(XaiverTankIntent.InnerRelease, "Berserk", Self, burstRanks);
                if (weave && actor.Level >= 50 && canBeginWarriorBurst && GetReady(m, Self, "Infuriate", true, []) is { IsValid: true } infuriate)
                {
                    var max = ActionManager.GetMaxCharges(infuriate.Id, actor.Level);
                    var charges = ReadyChargeCount(m, infuriate);
                    var capSoon = XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(
                        actor.Level, gauge, (int)m->GetCurrentCharges(infuriate.Id), max,
                        m->GetRecastTime(ActionType.Action, infuriate.Id),
                        m->GetRecastTimeElapsed(ActionType.Action, infuriate.Id), warriorGcdSeconds, free, tempest > 0) ||
                        XaiverTankBurstPreparation.HigherWarriorInfuriateChargeAtRisk(
                            actor.Level, gauge, (int)m->GetCurrentCharges(infuriate.Id), max,
                            m->GetRecastTime(ActionType.Action, infuriate.Id),
                            m->GetRecastTimeElapsed(ActionType.Action, infuriate.Id),
                            warriorGcdSeconds, free, tempest > 0, Own(1897));
                    if ((XaiverTankBurstPreparation.MaySpendInfuriate(gauge, charges, max,
                        actor.Level >= 72 && Own(1897), free, Own(86), tempest > 0) || capSoon) &&
                        TryOffGcd(m, gcdReference, infuriate)) return;
                }
                // Primal Rend is a movement action and remains manual. Only accept its verified non-movement follow-up.
                if (gcd && Own(WarriorRuinationReadyStatus) && actor.Level >= 100 &&
                    Plugin.AllowsSkill(rows.GetValueOrDefault("Primal Rend"), rows.GetValueOrDefault("Primal Ruination")))
                {
                    if (WaitMorphedGcd("Primal Rend", "Primal Ruination", 25753, 36925, 100, singleTarget)) return;
                    var ruination = Ready("Primal Rend", singleTarget, "Primal Ruination");
                    if (ruination.Name != "Primal Ruination") ruination = Ready("Primal Ruination", singleTarget);
                    if (ruination.Name == "Primal Ruination" && Submit(m, ruination)) return;
                }
                // The existing gauge-spender lane owns an observed Nascent Chaos.
                // Do not replace its legal transformed action with an ordinary queued combo.
                if (gcd && gauge >= 50 && Own(1897) && (free || canBeginWarriorBurst || gauge >= 90) &&
                    !refreshBeforePaidSpender &&
                    (area && WaitMorphedGcd("Steel Cyclone", "Chaotic Cyclone", 51, 16463, 72, Self) ||
                     (!area || !choices.ContainsKey(XaiverTankIntent.BeastAreaSpender)) &&
                     WaitMorphedGcd("Inner Beast", "Inner Chaos", 49, 16465, 80, singleTarget))) return;
                // A manual Rend or expired Tempest must not strand an already earned non-movement follow-up.
                if (weave && Own(WarriorWrathfulStatus) && actor.Level >= 96 &&
                    Plugin.AllowsSkill(rows.GetValueOrDefault("Berserk"), rows.GetValueOrDefault("Inner Release")))
                {
                    var wrath = Ready("Inner Release", Self, "Primal Wrath");
                    if (wrath.Name != "Primal Wrath") wrath = Ready("Primal Wrath", Self);
                    if (wrath.Name == "Primal Wrath" && TryOffGcd(m, gcdReference, wrath)) return;
                }
                if (weave && canBeginWarriorBurst)
                {
                    var upheaval = actor.Level >= 64 ? Ready("Upheaval", singleTarget) : default;
                    var orogeny = area && actor.Level >= 86 && Known("Orogeny") && (!upheaval.IsValid ||
                        XaiverTankBurstPreparation.PreferOrogeny(area, CountEngagedSplash(actor, target, actor.Position, 5)))
                        ? Ready("Orogeny", Self) : default;
                    var holdWarriorDamage = actor.Level >= 70 && canActivateWarriorBurst &&
                        XaiverTankBurstPreparation.HoldForSixtySecondBurst(align60, free, EnabledCooldown("Inner Release"));
                    var warriorStarter = canActivateWarriorBurst ? Ready("Berserk", Self, burstRanks) : default;
                    if (TryPrepareTankBurst(warriorStarter)) return;
                    if (TryOffGcd(m, gcdReference, warriorStarter,
                        holdWarriorDamage ? default : orogeny, holdWarriorDamage ? default : upheaval)) return;
                }
                break;

            case XaiverTankJob.DarkKnight:
                var dark = Plugin.JobGauges.Get<DRKGauge>();
                gauge = dark.Blood;
                if (XaiverTankRuntimeDiagnostics.DrkGaugeReason(gauge) is { } gaugeReason)
                {
                    XaiverLiveDiagnostics.Gate(gaugeReason);
                    return;
                }
                darkArts = dark.HasDarkArts;
                var darksideSeconds = dark.DarksideTimeRemaining / 1000f;
                var shadowActive = actor.Level >= 80 && dark.ShadowTimeRemaining > 0;
                var shadowCooldown = actor.Level >= 80 ? EnabledCooldown("Living Shadow") : float.PositiveInfinity;
                float partySeconds = 0;
                foreach (var status in actor.StatusList)
                    partySeconds = XaiverBurstWindow.SelectObservedPartyBuffSeconds(partySeconds, status.StatusId, status.RemainingTime);
                var darkBurst = shadowActive || partySeconds > 0;
                var teamPhase=Plugin.TimelinePlayback.ObservedUcobPhase;
                var teamElapsed=Plugin.ObservedCombatElapsed(actor.GameObjectId,now);
                bool teamScope=actor.Level==70 && Plugin.ClientState.TerritoryType==XaiverUcobDrkMitigation.Territory &&
                    Plugin.TimelinePlayback.DrkTeamBurstActive && !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
                    teamElapsed is >=0 && (teamPhase!=0 || target.BaseId==XaiverUcobRaidPreview.Twintania);
                if(teamScope&&teamElapsed is long e&&drkTeamPull!=now-e)
                {drkTeamPull=now-e;drkTeamMedicineSlots.Clear();}
                bool observedTeamBurst=teamScope&&XaiverUcobDrkTeamBurst.InTeamBurst(
                    actor.StatusList.Select(s=>(s.StatusId,s.RemainingTime)),
                    target.StatusList.Select(s=>(s.StatusId,s.RemainingTime)));
                bool holdTeamOpening=Plugin.TimelinePlayback.ObserveDrkTeamOpening(teamScope,teamElapsed,observedTeamBurst);
                // Keep Darkside, ordinary combo, paid overcap relief and mitigation live. The
                // V4 profile holds only offensive starters, never the rotation itself.

                var bloodWeapon = Own(DarkKnightBloodWeaponStatus);
                var lowDelirium = actor.Level >= 68 && Own(DarkKnightLowDeliriumStatus);
                if (earlyGcd && !XaiverDrkNativeGcdQueue.StableUntilHandoff(Remaining(DarkKnightLowDeliriumStatus), remaining)) return;
                var enhancedDelirium = actor.Level >= 96 && Own(DarkKnightEnhancedDeliriumStatus);
                var cut = near && actor.Level >= 62 ? actor.Level >= 96
                    ? Ready("Bloodspiller", singleTarget, "Scarlet Delirium", "Comeuppance", "Torcleaver")
                    : Ready("Bloodspiller", singleTarget) : default;
                var sweep = (near || outerPack) && actor.Level >= 64 ? actor.Level >= 96
                    ? Ready("Quietus", Self, "Impalement") : Ready("Quietus", Self) : default;
                var morphObserved = cut.Name is "Scarlet Delirium" or "Comeuppance" or "Torcleaver" || sweep.Name == "Impalement";
                free = XaiverDarkKnightPolicy.HasFreeDelirium(lowDelirium, enhancedDelirium, morphObserved);
                if (!XaiverDarkKnightPolicy.AllowsObservedSpender(actor.Level,cut.Id,enhancedDelirium||lowDelirium,morphObserved)) cut=default;
                if (!XaiverDarkKnightPolicy.AllowsObservedSpender(actor.Level,sweep.Id,enhancedDelirium||lowDelirium,morphObserved)) sweep=default;
                single = near && Prior("Syphon Strike") ? Ready("Souleater", singleTarget) :
                    near && Prior("Hard Slash") && Known("Syphon Strike") ? Ready("Syphon Strike", singleTarget) :
                    near ? Ready(first, singleTarget) : default;
                if (!single.IsValid && near)
                    single = Ready(first, singleTarget);
                group = near || outerPack ? (Prior("Unleash") && Known("Stalwart Soul")
                    ? Ready("Stalwart Soul", Self) : Ready("Unleash", Self)) : default;
                if (outerPack && !group.IsValid) group = Ready("Unleash", Self);
                if (XaiverDrkUnmendFallback.MayPlan(actor,target,visibleAtEntry,gcd,
                    toHitbox,single.IsValid,
                    area && group.IsValid && XaiverOffensiveAoeGuard.CandidateAllowed(group.Id)))
                    single = Ready("Unmend", singleTarget);

                var scornSeconds = Remaining(ScornStatus);
                // Do not let Scorn consume the last free-stack window merely
                // because Scarlet is the first link or the current route is AoE.
                var readyFree = free && (cut.IsValid || area && sweep.IsValid);
                var freeStatus = actor.StatusList.FirstOrDefault(s=>s.SourceId==source &&
                    s.StatusId==DarkKnightEnhancedDeliriumStatus && float.IsFinite(s.RemainingTime) && s.RemainingTime>0);
                var freeSeconds = Remaining(DarkKnightEnhancedDeliriumStatus);
                var freeStacks = freeStatus?.Param ?? 0;
                if (gcd && actor.Level >= 100 && scornSeconds > 0 &&
                    XaiverDarkKnightPolicy.MayPrioritizeScorn(readyFree,freeSeconds,freeStacks,scornSeconds,
                        ActionManager.GetAdjustedRecastTime(ActionType.Action,gcdReference)/1000f) &&
                    Submit(m, Ready("Disesteem", singleTarget))) return;
                var nextFiller = area && group.IsValid ? group.Name : single.Name;
                var bloodOnNext = (bloodWeapon ? 10 : 0) +
                    (nextFiller is "Souleater" or "Stalwart Soul" ? 20 : 0);
                var spendBlood = XaiverDarkKnightPolicy.MaySpendBlood(gauge, free, darkBurst, holdTeamOpening ? 0 : shadowCooldown, bloodOnNext);
                if (gcd && !spendBlood && near && gauge > 70 && !free && !bloodWeapon &&
                    actor.Level >= 62 && (cut.IsValid || (area && sweep.IsValid)))
                {
                    var generator = Resolve(m, "Blood Weapon", ["Delirium"]);
                    if (generator.IsValid && generator.Name == (actor.Level >= 68 ? "Delirium" : "Blood Weapon") &&
                        m->GetActionStatus(ActionType.Action, generator.Id, Self, false) == 0)
                        spendBlood = XaiverTankWindowPolicy.MakeBloodRoom(actor.Level, gauge, free, bloodWeapon,
                            RawCooldown(generator.Id), ActionManager.GetAdjustedRecastTime(ActionType.Action, gcdReference) / 1000f);
                }
                if (spendBlood)
                {
                    // Only paid, ordinary Bloodspiller may yield. A free
                    // Delirium or enhanced chain is still owned by its original planner.
                    if (cut.IsValid && !(gcd && !area && !free && !lowDelirium && !enhancedDelirium &&
                        gauge >= 50 && single.IsValid &&
                        XaiverOptionalHostileGcdRetry.ShouldYield(m, rejectedActions, cut.Id, cut.Target,
                            single.Id, single.Target, now, gauge, Math.Max(bloodOnNext,
                                single.Name == "Souleater" ? 30 : 10), protectedSequence: false)))
                        choices[XaiverTankIntent.Bloodspiller] = cut;
                    if (sweep.IsValid) choices[XaiverTankIntent.Quietus] = sweep;
                }

                var carve = near ? Ready("Carve and Spit", singleTarget) : default;
                var splashTargets = weave && area && carve.IsValid && Known("Abyssal Drain")
                    ? CountEngagedSplash(actor, target, target.Position, 5) : 0;
                var drain = area && XaiverDarkKnightPolicy.PreferAbyssalDrain(area, splashTargets, carve.IsValid)
                    ? Ready("Abyssal Drain", singleTarget) : default;
                if (weave && near && actor.Level >= 68 && !bloodWeapon &&
                    XaiverTankBurstPreparation.HoldForSixtySecondBurst(align60, darkBurst || lowDelirium || enhancedDelirium,
                        EnabledCooldown("Delirium")))
                    carve = drain = default;
                // A level-synced character may not have completed the level 70 job quest.
                // Unknown quest data keeps the normal manual mitigation reserve.
                var defensiveQuest = weave && actor.Level >= 70 && mp is >= 3000 and < 6000 && !darkArts
                    ? ReadQuestUnlock(TheBlackestNightAction) : null;
                var reserveOptions = Plugin.SavedJobOptionConfiguration;
                var manualReserve = reserveOptions?.DarkKnightReserveMp ?? true;
                // Only the last paid 3000 MP needs this expensive per-frame
                // probe. No new sender, no prediction from the timeline clock,
                // and no fallback to ordinary defense when a timeline owns it.
                var confirmedTbnDemand = !manualReserve && defensiveQuest == true &&
                    (timelineOwnsDefense
                        ? Plugin.TimelineExecutor.HasVerifiedDrkTbnDemand(Plugin.TimelinePlayback, actor, m, now)
                        : reserveOptions?.AutoTankDefenseJobs?.Contains(jobRow) == true &&
                          XaiverTankDefenseWeave.HasVerifiedDrkTbnDemand(m, actor, now, nextDefenseAttempt,
                              defenseReceipt, rejectedActions.IsBlocked(TheBlackestNightAction, actor.GameObjectId, now)));
                var reserve = XaiverDarkKnightPolicy.MitigationReserve(actor.Level, defensiveQuest,
                    manualReserve, confirmedTbnDemand);
                reservedMp = reserve;
                var nextMp = (bloodWeapon || free ? 600 : 0) +
                    (nextFiller is "Syphon Strike" or "Stalwart Soul" ? 600 : 0) + (carve.IsValid || drain.IsValid ? 600 : 0);
                var edge = actor.Level >= 40 ? RankedReady("Edge of Darkness", "Edge of Shadow", 74, singleTarget) : default;
                var flood = actor.Level >= 30 ? RankedReady("Flood of Darkness", "Flood of Shadow", 74, singleTarget) : default;
                // The Unleash circle cannot prove that the actual Flood line hits three targets.
                if (flood.IsValid && !XaiverOffensiveAoeGuard.CandidateAllowed(flood.Id)) flood = default;
                // Before Edge is learned, only a legal Flood can establish Darkside.
                var spendMp = area && flood.IsValid ? flood : edge.IsValid ? edge :
                    actor.Level < 40 ? flood : default;
                var maySpendMp = XaiverDarkKnightPolicy.MaySpendMp(mp, reserve, darkArts, darkBurst,
                    darksideSeconds, holdTeamOpening?0:shadowCooldown, nextMp);
                if (weave && maySpendMp && (darksideSeconds <= 3 || mp + nextMp > 10_000) &&
                    TryOffGcd(m, gcdReference, spendMp)) return;

                var shadow = actor.Level >= 90 && darksideSeconds > 0 ? GetReady(m, singleTarget, "Shadowbringer", true, []) : default;
                var shadowCharges = ReadyChargeCount(m, shadow);
                var shadowMaxCharges = shadow.IsValid ? (int)ActionManager.GetMaxCharges(shadow.Id, actor.Level) : 0;
                if (shadow.IsValid && !XaiverDarkKnightPolicy.MaySpendShadowbringer(
                    shadowCharges, shadowMaxCharges, darkBurst, shadowCooldown)) shadow = default;
                // In an actually observed burst, release only the first capped charge earlier.
                // The remaining charge keeps ordinary priority, so both cannot delay Carve/Drain.
                var prioritizeShadow = shadow.IsValid && darkBurst && shadowCharges == 2 && shadowMaxCharges == 2;
                var saltReady = near && Own(DarkKnightSaltedEarthStatus);
                var saltFollowup = saltReady && actor.Level >= 86 ? Ready("Salt and Darkness", Self) : default;
                var salt = near && !saltReady && (saltSettled || Plugin.IsTeachingProbe || Plugin.IsTraining) ? Ready("Salted Earth", Self) : default;
                var delirium = near && !bloodWeapon && !lowDelirium && !enhancedDelirium
                    ? RankedReady("Blood Weapon", "Delirium", 68, Self) : default;
                if (weave && delirium.IsValid && actor.Level is >= 68 and < 80 && gauge > 70)
                {
                    // The shared GCD clock is still running. Verify a real next paid spender
                    // with recast excluded; never delay for a disabled, rejected or out-of-range row.
                    bool CanPayBlood(string name, ulong on)
                    {
                        var action = Resolve(m, name, []);
                        return action.IsValid && XaiverNativeHostileRange.Allows(action.Id, on) &&
                            !rejectedActions.IsBlocked(action.Id, on, now) &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(action.Id) &&
                            m->GetActionStatus(ActionType.Action, action.Id, on, false) == 0;
                    }
                    if (XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(actor.Level, gauge,
                        CanPayBlood("Bloodspiller", singleTarget) || area && CanPayBlood("Quietus", Self)))
                        delirium = default;
                }
                // The final Bahamut can be targetable a few seconds before the
                // first Morn readbar completes stage identification. P4's
                // verified two adds are distinct; use current attackable
                // Bahamut plus the prior stage for a bounded non-sending hold.
                int potPhase=teamPhase==4 && target.BaseId==XaiverUcobRaidPreview.Bahamut && XaiverPveTarget.IsAttackable(target)?5:teamPhase;
                var teamSlot=XaiverUcobDrkTeamBurst.MedicineSlot(teamScope,potPhase,teamElapsed,observedTeamBurst);
                var timelineItem=Plugin.TimelinePlayback.ExplicitDrkMedicineRow(teamScope,potPhase,teamElapsed);
                var teamConfig=Plugin.GetBurstMedicineConfiguration();
                // Preserve independently selected elapsed/cooldown modes and their activation latches.
                // A direct V5 medicine node owns only the original burst-mode item.
                var teamBurstMode=teamConfig is not null && XaiverMachinistMedicine.BurstMode(jobRow,teamConfig,medicineWindow);
                var teamEnabled=teamBurstMode && (timelineItem.HasValue ? timelineItem.Value!=0 &&
                    XaiverBurstMedicineChoice.AllowsAutomatic(jobRow,Plugin.CombatOptionsFor(jobRow),true) :
                    teamConfig is not null && XaiverMachinistMedicine.IsAutomaticEnabled(jobRow,teamConfig));
                var laterSlot=potPhase==3?2:potPhase==5?3:0;
                if(laterSlot!=0 && delirium.IsValid && teamBurstMode &&
                    XaiverUcobDrkTeamBurst.HoldMedicineStarter(teamScope,potPhase,teamElapsed,observedTeamBurst,
                        drkTeamMedicineSlots.Contains(laterSlot),
                        XaiverUcobDrkTeamBurst.AllowsMedicineHold(timelineItem,teamEnabled)) &&
                    TeamMedicineReady(m,jobRow,timelineItem))
                    {delirium=default;carve=drain=salt=default;}

                // Prefer the timeline's explicit medicine when present; preserve the
                // original saved selection, permission and timing for legacy V4.
                var teamStart=timelineItem.HasValue ? XaiverMedicineStart.Opening :
                    teamConfig?.MedicineStartFor(jobRow) ?? XaiverMedicineStart.Opening;
                if(teamSlot!=0 && teamBurstMode &&
                    XaiverUcobDrkTeamBurst.MayPrepareMedicine(teamSlot,teamStart,
                        drkTeamMedicineSlots.Contains(teamSlot),delirium.IsValid,
                        weave && near && !continuationPending && XaiverMachinistLivePolicy.MayUseBurstMedicine(
                            weavesUsed!=0,XaiverWeaveBudget.IsShortCycle(cycle),remaining,true,false),teamEnabled) &&
                    TryObservedMedicine(m,actor.GameObjectId,now,jobRow,gcdReference,timelineItem))
                {drkTeamMedicineSlots.Add(teamSlot);weavesUsed++;return;}
                var livingShadow = actor.Level >= 80 ? Ready("Living Shadow", Self) : default;
                if (weave && TryPrepareTankBurst(livingShadow)) return;
                // Preserve Living Shadow, active ground follow-up and Delirium first.
                // Only the capped first Shadowbringer in a real burst can precede
                // Carve/Drain; its remaining charge still follows Carve and new Salt.
                // Exactly one candidate position per charge; ordinary weave gate unchanged.
                if (weave && TryOffGcd(m, gcdReference, livingShadow,
                    saltFollowup, delirium, prioritizeShadow ? shadow : default, drain, carve,
                    salt, prioritizeShadow ? default : shadow, maySpendMp ? spendMp : default)) return;
                break;

            case XaiverTankJob.Gunbreaker:
                var gun = Plugin.JobGauges.Get<GNBGauge>();
                var gnbOptions = Plugin.GunbreakerQuickOptions;
                var noMercyEnabled = Resolve(m, "No Mercy", []).IsValid;
                var noMercyCooldown = EnabledCooldown("No Mercy");
                gauge = gun.Ammo;
                var bloodfestSeconds = Remaining(BloodfestStatus);
                var bloodfest = bloodfestSeconds > 0;
                capacity = XaiverTankBurstPreparation.LiveCartridgeCapacity(actor.Level, gauge, bloodfest);
                var noMercySeconds = Remaining(1831);
                burst = noMercySeconds > 0;
                single = Prior("Brutal Shell") ? Ready("Solid Barrel", singleTarget) :
                    Prior("Keen Edge") && Known("Brutal Shell") ? Ready("Brutal Shell", singleTarget) : Ready(first, singleTarget);
                group = Prior("Demon Slice") && Known("Demon Slaughter") ? Ready("Demon Slaughter", Self) : Ready("Demon Slice", Self);
                ResolvedAction ReadyContinuation(int unlock, uint proc, string actionName, ulong on) =>
                    actor.Level >= unlock && Own(proc) ? ProvenFollowup("Continuation", actionName, on) : default;
                var continueGunbreaker = ReadyContinuation(96, GunbreakerReadyToRazeStatus, "Fated Brand", Self);
                if (!continueGunbreaker.IsValid) continueGunbreaker = ReadyContinuation(70, GunbreakerReadyToRipStatus, "Jugular Rip", singleTarget);
                if (!continueGunbreaker.IsValid) continueGunbreaker = ReadyContinuation(70, GunbreakerReadyToTearStatus, "Abdomen Tear", singleTarget);
                if (!continueGunbreaker.IsValid) continueGunbreaker = ReadyContinuation(70, GunbreakerReadyToGougeStatus, "Eye Gouge", singleTarget);
                if (!continueGunbreaker.IsValid) continueGunbreaker = ReadyContinuation(86, GunbreakerReadyToBlastStatus, "Hypervelocity", singleTarget);
                // Another weaponskill cancels this proc. Try the verified follow-up even if the
                // prior weave was missed; if unavailable/rejected, never stall the next GCD.
                if (XaiverTankBurstPreparation.UseGunbreakerContinuationBeforeGcd(gcd, weave, continueGunbreaker.IsValid) &&
                    TryOffGcd(m, weave ? gcdReference : 0, continueGunbreaker)) return;

                if (gcd)
                {
                    // Ordinary prequeue intentionally excludes these committed transformed GCDs.
                    // A basic filler must not steal their slot solely because the shared recast
                    // is still running. The actual native-ready path below remains authoritative.
                    if (ordinaryEarly && actor.Level >= (gun.AmmoComboStep is 1 or 2 ? 60 : 100) &&
                        XaiverTankBurstPreparation.GunbreakerNativeCombo(gun.AmmoComboStep) is { } handoff &&
                        rows.TryGetValue(handoff.Root, out var handoffRoot) &&
                        rows.TryGetValue(handoff.Next, out var handoffNext) &&
                        Plugin.AllowsSkill(handoffRoot, handoffNext)) return;
                    // The native ammo step includes BOTH chains: 1/2 Gnashing and 3/4 Reign.
                    if (actor.Level >= (gun.AmmoComboStep is 1 or 2 ? 60 : 100) &&
                        XaiverTankBurstPreparation.GunbreakerNativeCombo(gun.AmmoComboStep) is { } comboState &&
                        Submit(m, ProvenFollowup(comboState.Root, comboState.Next, singleTarget))) return;
                    // During a state-list lag, only an exact adjusted follow-up may be used.
                    var fangChain = actor.Level >= 60
                        ? Ready("Gnashing Fang", singleTarget, "Savage Claw", "Wicked Talon") : default;
                    if ((fangChain.Name is "Savage Claw" or "Wicked Talon") && Submit(m, fangChain)) return;
                    var reignChain = actor.Level >= 100
                        ? Ready("Reign of Beasts", singleTarget, "Noble Blood", "Lion Heart") : default;
                    if ((reignChain.Name is "Noble Blood" or "Lion Heart") && Submit(m, reignChain)) return;
                    if (outsideMelee && gun.AmmoComboStep != 0)
                    {
                        // Preserve a committed chain while the next native link is out of range;
                        // never substitute Lightning Shot or an unrelated basic/AoE GCD.
                        Status = "槍刃已開始連段，等待可命中的下一段技能。";
                        return;
                    }
                }
                Add(XaiverTankIntent.BurstStrike, "Burst Strike", singleTarget);
                if (actor.Level >= 72) Add(XaiverTankIntent.FatedCircle, "Fated Circle", Self);
                if (actor.Level >= 90) Add(XaiverTankIntent.DoubleDown, "Double Down", Self);
                var fang = actor.Level >= 60 ? GetReady(m, singleTarget, "Gnashing Fang", true, []) : default;
                if (fang.IsValid && !XaiverTankBurstPreparation.PreferGunbreakerFatedCircle(
                        actor.Level, area, choices.ContainsKey(XaiverTankIntent.FatedCircle)))
                    choices[XaiverTankIntent.GnashingFang] = fang;
                var reignSeconds = actor.Level >= 100 ? Remaining(ReadyToReignStatus) : 0;
                var sonicSeconds = actor.Level >= 54 ? Remaining(ReadyToBreakStatus) : 0;
                var nextGcd = ActionManager.GetAdjustedRecastTime(ActionType.Action, gcdReference) / 1000f;
                // These original priority branches must not lose their GCD slot
                // solely because the ordinary queue excludes special actions.
                // Wait only for a native exact current candidate that will still
                // be valid at handoff: no speculative submission or queue extension.
                bool WaitGunbreakerSpecialGcd(string name, uint row, int minimumLevel, ulong on, bool prioritySurvives = true, bool independentDoubleDown = false)
                {
                    if (!ordinaryEarly || !prioritySurvives || actor.ClassJob.RowId != 37 || actor.Level < minimumLevel ||
                        gun.AmmoComboStep != 0 || target is null || !XaiverPveTarget.CanDamage(target) ||
                        rows.GetValueOrDefault(name) != row || m->GetAdjustedActionId(row) != row ||
                        !Plugin.AllowsSkill(row) ||
                        !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(row, out var data) ||
                        data.RowId != row || data.ClassJob.RowId != 37 || data.ClassJobCategory.RowId != 149 ||
                        data.ClassJobLevel != minimumLevel || !data.IsPlayerAction || data.IsPvP ||
                        data.IsRoleAction || data.AffectsPosition || data.TargetArea || data.Cast100ms != 0 ||
                        data.ActionCategory.RowId != 3 || XaiverLocalActionRows.Key(data) != name ||
                        data.CanTargetSelf != (row == 25760) || data.CanTargetHostile != (row == 36937) ||
                        !float.IsFinite(remaining) || remaining <= 0) return false;
                    if (row == 25760 && (name != "Double Down" || gauge < 2 ||
                            !independentDoubleDown && (!float.IsFinite(noMercySeconds) || noMercySeconds <= remaining + .10f)) ||
                        row == 36937 && (name != "Reign of Beasts" ||
                            !float.IsFinite(reignSeconds) || reignSeconds <= remaining + .10f) ||
                        row is not (25760 or 36937)) return false;
                    on = XaiverOffensiveAoeGuard.ResolveTarget(row, on);
                    if (!XaiverNativeHostileRange.Allows(row, on) || !XaiverOffensiveAoeGuard.CandidateAllowed(row) ||
                        (on == Self ? !data.CanTargetSelf : !data.CanTargetHostile)) return false;
                    var shared = m->GetRecastGroup((int)ActionType.Action, gcdReference);
                    var primary = m->GetRecastGroup((int)ActionType.Action, row);
                    var additional = m->GetAdditionalRecastGroup(ActionType.Action, row);
                    if (shared < 0) return false;
                    if (row == 25760)
                    {
                        // Exact Double Down has its independent 60s recast and
                        // the shared GCD as an additional group.
                        if (primary < 0 || primary == shared || additional != shared) return false;
                        var cooldown = m->GetRecastGroupDetail(primary);
                        if (cooldown == null || cooldown->IsActive) return false;
                    }
                    else if (primary != shared || additional >= 0) return false;
                    return m->GetActionStatus(ActionType.Action, row, on, false) == 0;
                }
                var nextCombo = area && group.IsValid ? group : single;
                cartridgePressure = gun.AmmoComboStep == 0 && XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(
                    gauge, capacity, nextCombo.Name is "Solid Barrel" or "Demon Slaughter", bloodfestSeconds, nextGcd);
                if (gun.AmmoComboStep == 0 && !burst && XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(
                        gnbOptions.HasFlag(XaiverGunbreakerQuickOption.SpendCartridges), gauge, noMercyEnabled, noMercyCooldown))
                    cartridgePressure = true;
                var doubleDown = Resolve(m, "Double Down", []);
                var bankForDoubleDown = gcd && near && gun.AmmoComboStep == 0 && doubleDown.IsValid &&
                    XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(actor.Level, gauge,
                        nextCombo.Name is "Solid Barrel" or "Demon Slaughter", noMercySeconds, nextGcd, RawCooldown(doubleDown.Id));
                if (bankForDoubleDown || gun.AmmoComboStep != 0)
                {
                    choices.Remove(XaiverTankIntent.BurstStrike);
                    choices.Remove(XaiverTankIntent.FatedCircle);
                    choices.Remove(XaiverTankIntent.GnashingFang);
                    choices.Remove(XaiverTankIntent.DoubleDown);
                }
                if (gcd && gun.AmmoComboStep == 0 && XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(reignSeconds, nextGcd) &&
                    (WaitGunbreakerSpecialGcd("Reign of Beasts", 36937, 100, singleTarget) ||
                     Submit(m, Ready("Reign of Beasts", singleTarget)))) return;
                if (gcd && gun.AmmoComboStep == 0 && XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(sonicSeconds, nextGcd) &&
                    Submit(m, Ready("Sonic Break", singleTarget))) return;
                // Protect the charge before ordinary burst priorities, but never break a
                // running chain or an expiring proc, nor bypass the selected AoE route.
                if (gcd && !bankForDoubleDown && gun.AmmoComboStep == 0 && gauge >= 1 &&
                    choices.ContainsKey(XaiverTankIntent.GnashingFang) &&
                    XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(
                        (int)m->GetCurrentCharges(fang.Id), (int)ActionManager.GetMaxCharges(fang.Id, actor.Level),
                        m->GetRecastTime(ActionType.Action, fang.Id),
                        m->GetRecastTimeElapsed(ActionType.Action, fang.Id), nextGcd))
                {
                    // Gnashing/Reign are deliberately excluded from the ordinary prequeue.
                    // A verified charged Fang must not lose its next slot to a queued filler:
                    // retry the same native-ready selection after the shared GCD opens.
                    if (ordinaryEarly) return;
                    if (!area && XaiverTankWindowPolicy.ProtectReignBeforeFang(actor.Level, gun.AmmoComboStep,
                            reignSeconds, sonicSeconds, gauge, noMercySeconds, nextGcd) &&
                        Submit(m, Ready("Reign of Beasts", singleTarget))) return;
                    if (Submit(m, fang)) return;
                }
                if (gcd && gun.AmmoComboStep == 0 && reignSeconds > 0 && (burst || !noMercyEnabled) &&
                    gnbOptions.HasFlag(XaiverGunbreakerQuickOption.PreferReign) &&
                    (WaitGunbreakerSpecialGcd("Reign of Beasts", 36937, 100, singleTarget,
                         !noMercyEnabled || noMercySeconds > remaining + .10f) ||
                     Submit(m, Ready("Reign of Beasts", singleTarget)))) return;
                // An individually permitted Double Down may outlive its No Mercy
                // master/partner. Only positively suppressed No Mercy releases
                // alignment; a cooldown or missing native row is not suppression.
                var independentDoubleDown = !noMercyEnabled && rows.GetValueOrDefault("No Mercy") == 16138 &&
                    !Plugin.AllowsSkill(16138);
                if (gcd && gun.AmmoComboStep == 0 && (burst || independentDoubleDown) && gauge >= 2 &&
                    (WaitGunbreakerSpecialGcd("Double Down", 25760, 90, Self, independentDoubleDown: independentDoubleDown) ||
                     Submit(m, choices.GetValueOrDefault(XaiverTankIntent.DoubleDown)))) return;
                if (gcd && gun.AmmoComboStep == 0 && reignSeconds > 0 && (burst || reignSeconds <= 8 ||
                    !noMercyEnabled || noMercyCooldown >= reignSeconds) &&
                    (WaitGunbreakerSpecialGcd("Reign of Beasts", 36937, 100, singleTarget,
                         noMercySeconds > remaining + .10f || reignSeconds <= 8 ||
                         !noMercyEnabled || noMercyCooldown >= reignSeconds) ||
                     Submit(m, Ready("Reign of Beasts", singleTarget)))) return;
                if (gcd && gun.AmmoComboStep == 0 && sonicSeconds > 0 &&
                    (burst || sonicSeconds <= 3) && Submit(m, Ready("Sonic Break", singleTarget))) return;
                if (gcd && actor.Level >= (area ? 96 : 86) && !bloodfest &&
                    XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(
                        gauge, capacity, burst, noMercyCooldown, EnabledCooldown("Bloodfest")))
                {
                    var spender = area ? choices.GetValueOrDefault(XaiverTankIntent.FatedCircle) : default;
                    if (!spender.IsValid) spender = choices.GetValueOrDefault(XaiverTankIntent.BurstStrike);
                    if (Submit(m, spender)) return;
                }
                // Bloodfest draws from the current hostile target and produces additional temporary cartridges.
                var refill = XaiverTankBurstPreparation.MayUseBloodfest(actor.Level, gauge, bloodfest)
                    ? Ready("Bloodfest", singleTarget) : default;
                var canStartNoMercy = XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(actor.Level, toHitbox, area);
                var noMercyReady = weave && canStartNoMercy ? Ready("No Mercy", Self) : default;
                var willRefillInBurst = weave && canStartNoMercy && refill.IsValid &&
                    (noMercyCooldown > 0 || noMercyReady.IsValid) && XaiverTankBurstPreparation.HoldGunbreakerBloodfest(
                        gnbOptions.HasFlag(XaiverGunbreakerQuickOption.DelayBloodfest), burst, noMercyCooldown);
                if (willRefillInBurst) refill = default;
                if (weave)
                {
                    var comboGenerator = area
                        ? (Prior("Demon Slice") ? Resolve(m, "Demon Slaughter", []) : default)
                        : (Prior("Brutal Shell") ? Resolve(m, "Solid Barrel", []) : default);
                    var generatorTarget = comboGenerator.Name == "Demon Slaughter" ? Self : singleTarget;
                    var generatorNext = comboGenerator.IsValid && gun.AmmoComboStep == 0 &&
                        m->GetActionStatus(ActionType.Action, comboGenerator.Id, generatorTarget, false) == 0;
                    var delayNoMercy = XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(
                        actor.Level, gauge, refill.IsValid || willRefillInBurst, generatorNext);
                    var holdGunbreakerDamage = canStartNoMercy && !delayNoMercy &&
                        XaiverTankBurstPreparation.HoldForSixtySecondBurst(align60, burst, noMercyCooldown);
                    var bowShock = actor.Level >= 62 && !holdGunbreakerDamage ? Ready("Bow Shock", Self) : default;
                    if (!refill.IsValid && !burst && !delayNoMercy && canStartNoMercy && TryPrepareTankBurst(noMercyReady)) return;
                    if (TryOffGcd(m, gcdReference,
                        refill, burst || delayNoMercy || !canStartNoMercy ? default : noMercyReady,
                        bowShock, holdGunbreakerDamage ? default : RankedReady("Danger Zone", "Blasting Zone", 80, singleTarget))) return;
                }
                break;
        }

        if (gauge < 0 || gauge > capacity)
            return;
        // A disabled, rejected or level-synced follow-up must not leave a whole mode idle.
        // Ranged DRK may reach this fallback with Unmend as its only valid anchor action.
        // Do not recreate an empty melee/self-centred candidate after its per-job range check.
        if (near && !single.IsValid) single = Ready(first, singleTarget);
        if (near && !group.IsValid)
        {
            var groupStarter = job switch
            {
                XaiverTankJob.Paladin => "Total Eclipse", XaiverTankJob.Warrior => "Overpower",
                XaiverTankJob.DarkKnight => "Unleash", _ => "Demon Slice",
            };
            group = Ready(groupStarter, Self);
        }
        if (single.IsValid) choices[XaiverTankIntent.SingleCombo] = single;
        if (group.IsValid) choices[XaiverTankIntent.AreaCombo] = group;
        var state = new XaiverTankCombatState(job, true, true, area, gcd, weave, burst, gauge, capacity,
            mp, reservedMp, free, darkArts, false, false, cartridgePressure);
        var plan = XaiverTankRotation.Evaluate(state, choices.Keys.ToHashSet());
        bool TryDrkRangedFallback(ResolvedAction rejected = default)
        {
            if (job != XaiverTankJob.DarkKnight || target is null || !gcd ||
                rows.GetValueOrDefault("Unmend") != XaiverDrkUnmendFallback.Row) return false;
            var checkedAt=Environment.TickCount64;
            var protectedSequence = rejected.Name is "Scarlet Delirium" or "Comeuppance" or "Torcleaver" or "Impalement" ||
                free && rejected.Name is "Bloodspiller" or "Quietus";
            // A stale ordinary group candidate can be vetoed before UseAction (no native
            // rejection receipt). Re-observe its exact footprint instead of treating that as a legal group action.
            var freshAreaLoss = XaiverDrkUnmendFallback.OrdinaryAreaFiller(rejected.Id,rejected.Target) &&
                !XaiverOffensiveAoeGuard.SubmissionAllowed(rejected.Id,rejected.Target);
            return XaiverDrkUnmendFallback.Ready(m,actor,target,visibleAtEntry,gcdReference,
                rejected.Id,rejected.Target,protectedSequence,rejectedActions,checkedAt,freshAreaLoss) &&
                Submit(m,new(XaiverDrkUnmendFallback.Row,singleTarget,"Unmend"));
        }
        if (gcd)
        {
            if (!choices.TryGetValue(plan.Gcd, out var action))
            {
                if (earlyGcd || ordinaryEarly) return; // Wait for actual native readiness instead of inventing a filler.
                if (TryDrkRangedFallback()) return;
                if (TryPaladinRangedFiller() || Submit(m, RangedAnchor())) return;
                Status = "公共冷卻已就緒，但沒有可用的坦克技能。請檢查距離、等級同步和技能開關。";
            }
            else if (!Submit(m, action, queueReference: earlyGcd ? gcdReference : 0, queueVisibleTarget: visibleAtEntry))
            {
                if (earlyGcd || ordinaryEarly) return; // Native queue denial/expiry is not a normal rejection or a ranged fallback.
                if (TryDrkRangedFallback(action)) return; // Exact DRK alternative, including 3–4y.
                // The 5-yalm area band includes space outside 3-yalm weaponskill range.
                // Keep the chosen teaching hint, and never replace a valid in-range melee GCD.
                if ((job == XaiverTankJob.DarkKnight ? beyondApproachBuffer : outsideMelee) &&
                    !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
                    (TryPaladinRangedFiller() || Submit(m, RangedAnchor()))) return;
                Status = "遊戲未接受技能，請檢查目標距離與目前狀態。";
            }
        }
        if (weave && choices.TryGetValue(plan.OffGcd, out var off) && Submit(m, off, weave: true, weaveReference: gcdReference)) weavesUsed++;
    }

    private static bool HasTankStance(IPlayerCharacter actor, XaiverTankStance stance) =>
        // Permanent statuses may expose zero remaining time. Presence alone vetoes a toggle.
        actor.StatusList.Any(status => status.StatusId == stance.Status);

    internal void ObserveStance(IPlayerCharacter actor)
    {
        if (XaiverTankStancePolicy.For(actor.ClassJob.RowId) is { } stance)
            stanceReceipt.Observe(actor.GameObjectId, actor.ClassJob.RowId, HasTankStance(actor, stance));
    }

    internal unsafe bool TryPrepareStance(IPlayerCharacter actor, long now, bool weave = false, bool standalone = false, uint weaveReference = 0)
    {
        var row = actor.ClassJob.RowId;
        if (XaiverTankStancePolicy.For(row) is not { } stance ||
            (!standalone && !Plugin.RotationEnabledFor(row)) ||
            !XaiverTankStancePolicy.Enabled(row, Plugin.SavedJobOptionConfiguration?.AutoTankStanceJobs) ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || Plugin.ClientState.IsPvP ||
            // A loaded/armed timeline is not a live sender. The frame owner, retry and
            // native queue/lock gates still prevent simultaneous skill submissions.
            Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending || !Plugin.ClientState.IsLoggedIn ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.Condition[ConditionFlag.Unconscious] ||
            actor.CurrentHp == 0 || actor.IsCasting || XaiverManualChannel.Active(actor) || now < nextStancePoll ||
            (!weave && !standalone && Plugin.Condition[ConditionFlag.InCombat]))
            return false;
        nextStancePoll = now + 200;
        var hasStance = HasTankStance(actor, stance);
        stanceReceipt.Observe(actor.GameObjectId, row, hasStance);
        if (hasStance || stanceReceipt.Pending(actor.GameObjectId, row) || actor.Level < stance.MinimumLevel)
            return false;
        var actions = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (!actions.TryGetRow(stance.Action, out var action) || !action.CanTargetSelf || action.CanTargetHostile ||
            action.TargetArea || XaiverLocalActionRows.Key(action) != stance.Key || action.ClassJobLevel > actor.Level)
            return false;
        var unlock = action.UnlockLink.RowId;
        var ui = UIState.Instance();
        if (unlock != 0 && (ui == null || !ui->IsUnlockLinkUnlockedOrQuestCompleted(unlock)))
            return false;
        var statuses = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Status>();
        if (!statuses.TryGetRow(stance.Status, out _)) return false;
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0)
            return false;
        if (standalone)
        {
            var clock = XaiverTankStancePolicy.StandaloneGcdRow(row);
            var expectedStarter = XaiverRotationEngine.FindPve(row)?.StarterAction;
            if (clock == 0 || expectedStarter == null || !actions.TryGetRow(clock, out var clockAction) ||
                XaiverLocalActionRows.Key(clockAction) != expectedStarter ||
                manager->IsRecastTimerActive(ActionType.Action, clock))
                return false; // Do not clip a manually used GCD while the rotation is off.
        }
        var adjusted = manager->GetAdjustedActionId(stance.Action);
        // Native adjusted row MUST be the ON action. No release or unknown morph is ever submitted.
        var nativeReady = adjusted == stance.Action && !manager->IsRecastTimerActive(ActionType.Action, stance.Action) &&
            manager->GetActionStatus(ActionType.Action, stance.Action, Self) == 0;
        if (!XaiverTankStancePolicy.CanActivate(row, actor.Level, true, hasStance, adjusted, nativeReady,
                stanceReceipt.Pending(actor.GameObjectId, row)) ||
            !Submit(manager, new(stance.Action, Self, stance.Key), weave: weave, weaveReference: weaveReference,
                onAccepted: () => stanceReceipt.Accepted(actor.GameObjectId, row)))
            return false;
        return true;
    }

    private static int CountEngagedSplash(IPlayerCharacter actor, IBattleNpc anchor, Vector3 center, float radius, int limit = 3)
    {
        var count = 0;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { IsTargetable: true, CurrentHp: > 0 } enemy ||
                !float.IsFinite(enemy.HitboxRadius))
                continue;
            var separation = Vector3.Distance(center, enemy.Position);
            if (!float.IsFinite(separation) || separation - Math.Max(0, enemy.HitboxRadius) > radius)
                continue;
            // Count the positively verified primary target; other mobs must be fighting our party.
            if (enemy.GameObjectId == anchor.GameObjectId ? !XaiverPveTarget.IsAttackable(enemy) :
                !XaiverTargetSelector.CanContinueAuto(actor, enemy))
                continue;
            if (++count >= limit) break;
        }
        return count;
    }

    private unsafe bool TryOffGcd(ActionManager* manager, uint gcdReference, params ResolvedAction[] actions)
    {
        foreach (var action in actions)
            if (action.IsValid && Submit(manager, action, weave: true, weaveReference: gcdReference))
            {
                weavesUsed++;
                return true;
            }
        return false;
    }

    private unsafe ResolvedAction Resolve(ActionManager* manager, string name, string[] upgrades)
    {
        // Resolve only known English data rows. Never pass an unexpected adjusted action to the client.
        if (!rows.TryGetValue(name, out var baseId))
            return default;
        var adjusted = manager->GetAdjustedActionId(baseId);
        if (!Plugin.AllowsSkill(baseId, adjusted)) return default;
        if (adjusted == baseId)
            return new(adjusted, 0, name);
        foreach (var upgrade in upgrades)
            if (rows.TryGetValue(upgrade, out var id) && adjusted == id)
                return new(adjusted, 0, upgrade);
        return default;
    }

    // These are the three charged actions explicitly owned by this tank adapter.
    // Native status zero is not a charge count. Require a current learned job/row
    // and a positive count within the native level-synced maximum (1 or 2).
    private static unsafe bool HasVerifiedTankCharge(ActionManager* manager, uint row, uint job, uint level)
    {
        if (manager == null || (row, job) switch
            { (52u, 21u) => level < 50, (25757u, 32u) => level < 90,
              (16146u, 37u) => level < 60, _ => true }) return false;
        var maximum = (int)ActionManager.GetMaxCharges(row, level);
        var current = (int)manager->GetCurrentCharges(row);
        return maximum is 1 or 2 && current >= 1 && current <= maximum;
    }

    private unsafe ResolvedAction GetReady(ActionManager* manager, ulong target, string name, bool charged, string[] upgrades, uint queueReference = 0)
    {
        var action = Resolve(manager, name, upgrades);
        target = XaiverOffensiveAoeGuard.ResolveTarget(action.Id, target);
        if (!action.IsValid || !XaiverNativeHostileRange.Allows(action.Id, target))
            return default;
        if (!Plugin.IsTeachingProbe && rejectedActions.IsBlocked(action.Id, target, Environment.TickCount64) &&
                XaiverNativeHostileRange.IsAbility(action.Id))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRejectionBackoff, action.Id);
            return default;
        }
        if (charged && (Plugin.ObjectTable.LocalPlayer is not { } chargeActor ||
            !HasVerifiedTankCharge(manager, action.Id, chargeActor.ClassJob.RowId, chargeActor.Level)))
            return default;
        if (XaiverTeachingForecast.Ready(manager, action.Id, target)) return action with { Target = target };
        if (queueReference != 0 && XaiverDrkNativeGcdQueue.Ready(manager, Plugin.ObjectTable.LocalPlayer, queueReference, action.Id, target, Environment.TickCount64, Plugin.GcdQueueAheadSeconds))
            return action with { Target = target };
        var nativeReady = XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action.Id, target), action.Id) == 0;
        if (charged)
        {
            // Standard native readiness already validates recast. An observed partial charge is
            // the only alternate path, and the native check must still accept every other condition.
            if (!nativeReady && (manager->GetCurrentCharges(action.Id) == 0 ||
                manager->GetActionStatus(ActionType.Action, action.Id, target, false) != 0))
                return default;
        }
        else if (!nativeReady || manager->IsRecastTimerActive(ActionType.Action, action.Id))
            return default;
        return action with { Target = target };
    }

    private static unsafe int ReadyChargeCount(ActionManager* manager, ResolvedAction action) =>
        action.IsValid ? Math.Max(0, (int)manager->GetCurrentCharges(action.Id)) : 0;

    private static unsafe bool TeamMedicineReady(ActionManager* manager,uint jobRow,uint? timelineItem=null)
    {
        var inventory=InventoryManager.Instance();
        if(inventory==null)return false;
        foreach(var row in XaiverMachinistMedicine.AvailableRows(jobRow,timelineItem))
        {
            var item=XaiverBurstMedicineChoice.AvailableItemAction(row,inventory->GetInventoryItemCount(row,true)>0,
                inventory->GetInventoryItemCount(row,false)>0);
            if(item is { } id && !manager->IsRecastTimerActive(ActionType.Item,id)&&
                manager->GetActionStatus(ActionType.Item,id,Self)==0)return true;
        }
        return false;
    }

    private unsafe bool TryObservedMedicine(ActionManager* manager, ulong target, long now, uint jobRow, uint gcdReference,uint? timelineItem=null)
    {
        if (XaiverVisibleRangedEngagement.Active || target == 0 || now < nextMedicineAttempt) return false;
        nextMedicineAttempt = now + 1500;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return false;
        foreach (var row in XaiverMachinistMedicine.AvailableRows(jobRow,timelineItem))
        {
            var item = XaiverBurstMedicineChoice.AvailableItemAction(row,
                inventory->GetInventoryItemCount(row, true) > 0,
                inventory->GetInventoryItemCount(row, false) > 0);
            if (item is not { } id) continue;
            if (manager->IsRecastTimerActive(ActionType.Item, id) ||
                manager->GetActionStatus(ActionType.Item, id, Self) != 0) return false;
            const string label = "力量爆發藥";
            if (Plugin.TrainingBlocksSubmission(row, label, target, itemProposal: true)) return false;
            if (XaiverTankWeaveHandoff.Blocked(manager, Plugin.ObjectTable.LocalPlayer, gcdReference, weavesUsed, Environment.TickCount64, medicine: true) is { } block)
            { XaiverLiveDiagnostics.Gate(block); return false; }
            if (!XaiverMachinistMedicine.ClaimCooldownRequest(jobRow,medicineWindow,now,id,timelineItem)) return false;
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

    private unsafe bool Submit(ActionManager* manager, ResolvedAction action, bool weave = false, System.Action? onAccepted = null, uint weaveReference = 0, uint queueReference = 0, ulong queueVisibleTarget = 0, XaiverTankDefenseWeave.Defense? independentDefense = null)
    {
        // Only the already verified original defense selector may enter here
        // independently. Its exact move and target must still match this send.
        var originalDefense = independentDefense is { } d &&
            XaiverVisibleRangedEngagement.IndependentDefenseMatches(action.Id,action.Target,action.Name,
                d.Move.Row,d.Move.Target,d.Move.Name,d.Event is not null);
        if (action.Id == XaiverDrkSaltStability.Action && !Plugin.IsTeachingProbe && !Plugin.IsTraining &&
            !saltStability.Observe(Plugin.ObjectTable.LocalPlayer, saltTarget, Environment.TickCount64)) return false;
        if (!action.IsValid || !Plugin.AllowsSkill(action.Id) ||
            (!originalDefense && !XaiverVisibleRangedEngagement.SubmissionAllowed(manager,action.Id,action.Target)) ||
            !XaiverNativeHostileRange.Allows(action.Id, action.Target)) return false;
        // The narrowly proven visible-engagement alternative must still hold at
        // the final dispatch. Ordinary native flag, row and safety gates remain intact.
        // Re-observe the same exact charged row at the sole sender. A stale
        // planner sample may not invent a charge after it was consumed.
        if (action.Id is 52 or 25757 or 16146 &&
            (Plugin.ObjectTable.LocalPlayer is not { } chargeActor ||
             !HasVerifiedTankCharge(manager, action.Id, chargeActor.ClassJob.RowId, chargeActor.Level))) return false;
        if (action.Id == XaiverDrkUnmendFallback.Row &&
            !XaiverDrkUnmendFallback.SubmissionEngaged(action.Target)) return false;
        if (!Plugin.IsTeachingProbe && rejectedActions.IsBlocked(action.Id, action.Target, Environment.TickCount64))
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRejectionBackoff, action.Id);
            return false;
        }
        if (queueReference != 0 && (weave || earlyDrkGcd.Attempted ||
            (Plugin.TargetManager.Target?.GameObjectId ?? 0) != queueVisibleTarget ||
            !XaiverDrkNativeGcdQueue.Ready(manager, Plugin.ObjectTable.LocalPlayer,
                queueReference, action.Id, action.Target, Environment.TickCount64, Plugin.GcdQueueAheadSeconds))) return false;
        if (Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)) return false;
        if (weave && weaveReference != 0 && XaiverTankWeaveHandoff.Blocked(manager, Plugin.ObjectTable.LocalPlayer, weaveReference, weavesUsed, Environment.TickCount64) is { } block)
        { XaiverLiveDiagnostics.Gate(block); return false; }
        if (XaiverOrdinaryGcdQueue.Active && !XaiverOrdinaryGcdQueue.TrySubmit(manager, action.Id, action.Target)) return false;
        if (queueReference != 0 && !earlyDrkGcd.TryMark()) return false; // One prequeue attempt per observed cycle.
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, action.Id, action.Target), action.Id))
        {
            // Keep polling at the normal cadence; only this actually rejected native row/target may wait.
            if (!Plugin.IsTeachingProbe && queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record(action.Id, action.Target, Environment.TickCount64);
            return false;
        }
        onAccepted?.Invoke(); // Receipt before subsequent trace/display work.
        nextAttempt = Environment.TickCount64 + (weave ? XaiverWeaveBudget.RetryMilliseconds : XaiverActionCadence.AcceptedScanMilliseconds);
        if (!weave && queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) weavesUsed = 0;
        Plugin.Trace.Accepted(action.Id, action.Name, Environment.TickCount64);
        Status = $"已送出：{UiZhTw.Label(action.Name)}";
        return true;
    }

    // A status with unknown source/duration is neither absence nor proof.
    // An observed 1178 from another player cannot grant a local receipt exception.
    private static float? OwnTbnRemaining(IPlayerCharacter actor)
    {
        var found=false;float value=0;
        foreach(var status in actor.StatusList)
        {
            if(status.StatusId!=1178) continue;
            if(found || status.SourceId!=actor.EntityId || !float.IsFinite(status.RemainingTime) || status.RemainingTime<=0)
                return null;
            found=true;value=status.RemainingTime;
        }
        return value;
    }

    private readonly record struct ResolvedAction(uint Id, ulong Target, string Name)
    {
        public bool IsValid => Id != 0;
    }
}
