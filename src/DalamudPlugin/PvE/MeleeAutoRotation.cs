using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Enums;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class MeleeAutoRotation : IRotation
{
    bool IRotation.Halted => IsHalted;

    bool IRotation.Start(XaiverRotationActivation activation)
    {
        var started = Start(activation.Job, activation.Area);
        if (started && activation.Job == 41)
            viperOpenedAt = activation.Resuming ? -1 : activation.EncounterStartedAt;
        if (started && activation.Job == 30)
        {
            ninjaOpenedAt = activation.Resuming || !activation.ObservedPull ? -1 : activation.EncounterStartedAt;
            ninjaPhantomOpening = new(activation.ObservedPull && !activation.Resuming && activation.EncounterStartedAt >= 0);
        }
        if (started && activation.Job == 34)
            samuraiOpenedAt = activation.Resuming || !activation.ObservedPull ? -1 : activation.EncounterStartedAt;
        if (started && activation.Job == 39)
            reaperOpenedAt = activation.Resuming || !activation.ObservedPull ? -1 : activation.EncounterStartedAt;
        medicineWindow.Reset(started && XaiverMedicineEffects.For(activation.Job) is not null &&
            activation.ObservedPull && !activation.Resuming && activation.EncounterStartedAt >= 0);
        XaiverMachinistMedicine.ActivateTimed(medicineWindow,activation,started);
        return started;
    }

    void IRotation.Update(IPlayerCharacter player, IBattleNpc? enemy)
    {
        if (enemy is not null) Update(player, enemy);
        else if (samuraiOpening.Active && !Plugin.IsTeachingProbe) samuraiOpening.Abort();
    }

    unsafe bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (area == areaMode) return true;
        if (Plugin.ObjectTable.LocalPlayer is not { } actor) return false;

        bool HasOwnStatus(uint row) => actor.StatusList.Any(status => status.StatusId == row &&
            status.SourceId == actor.EntityId && float.IsFinite(status.RemainingTime) && status.RemainingTime > 0);
        switch (job)
        {
            case 20 when HasOwnStatus(110): // Perfect Balance
            case 39 when HasOwnStatus(XaiverReaperPolicy.Enshrouded) || HasOwnStatus(XaiverReaperPolicy.SoulReaver) ||
                         HasOwnStatus(XaiverReaperPolicy.Executioner) || Plugin.JobGauges.Get<RPRGauge>().LemureShroud > 0:
                return false;
            case 30:
                var manager = ActionManager.Instance();
                if (KeepTargetForMudra || tcjPendingUntil > Environment.TickCount64 ||
                    kassatsuPendingUntil > Environment.TickCount64 || HasOwnStatus(496) || HasOwnStatus(497) ||
                    HasOwnStatus(XaiverNinjaTenChiJin.ActiveStatus) || manager == null ||
                    rows.TryGetValue("Ninjutsu", out var ninjutsu) && manager->GetAdjustedActionId(ninjutsu) != ninjutsu)
                    return false;
                break;
            case 34 when HasOwnStatus(1233) || HasOwnStatus(2959): // A committed Meikyo/Ogi sequence.
                return false;
            case 41:
                var viper = Plugin.JobGauges.Get<VPRGauge>();
                if (HasOwnStatus(3670) || viper.AnguineTribute > 0 || viper.SerpentCombo != 0 ||
                    viper.DreadCombo is DreadCombo.Dreadwinder or DreadCombo.HuntersCoil or DreadCombo.SwiftskinsCoil or
                        DreadCombo.PitOfDread or DreadCombo.HuntersDen or DreadCombo.SwiftskinsDen)
                    return false;
                break;
        }
        area = areaMode;
        return true;
    }

    private const ulong Self = 0xE000_0000;
    private readonly Dictionary<string, uint> rows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> unlockLevels = new(StringComparer.Ordinal);
    private readonly HashSet<uint> tcjVariants = new();
    private uint job;
    private string gcdStarter = "";
    private bool area;
    private readonly XaiverObservedMedicineWindow medicineWindow = new();
    private long nextMedicineAttempt;
    private ulong medicineObservedTarget;
    private long nextAttempt;
    private readonly XaiverActionRejectionBackoff rejectedActions = new();
    private readonly XaiverActionRejectionBackoff lowDragoonSurgeBackoff = new();
    private long lowDragoonSurgePendingUntil;
    private int weavesUsed;
    private int monkRangedChakraBefore;
    private long monkRangedChakraAcceptedAt = -1;
    private float lastRemaining;
    private string? lastWeaponskill;
    private uint lastWeaponskillId;
    private long lastWeaponskillAt;
    private ulong lastPositionForecastTarget;
    private ulong dragoonLastWeaponskillTarget;
    private ulong monkLastWeaponskillTarget;
    private ulong samuraiLastWeaponskillTarget;
    private byte viperFollowupStage;
    private ulong viperLastWeaponskillTarget;
    private long viperLastTwinAt;
    private int viperUsedTwinLanes;
    private uint viperLastFollowupId;
    private long viperFollowupSince, viperLastFollowupAt;
    private long viperOpenedAt;
    private bool viperUsedOpeningVice;
    private long trueNorthPendingUntil;
    private int reaperReapedAtStack, reaperSpentAtStack;
    private int reaperWeaveAcceptedAtStack;
    private bool reaperSacrificiumAccepted;
    private long reaperOpenedAt = -1;
    private long reaperVoidWaitAt, reaperEntryPendingUntil, reaperPerfectioPendingUntil, reaperExecutionerPendingUntil;
    private long samuraiOpenedAt = -1;
    private readonly XaiverSamuraiOpeningSequence samuraiOpening = new();
    private readonly XaiverSamuraiQuickPolicy.OpeningGcdGate samuraiOpeningGcds = new();
    private int samuraiOpeningTendoPairs;
    private bool samuraiOpeningMeikyoObserved;
    private long samuraiRepeatWaitAt = -1;
    private long samuraiHiganbanaPendingUntil;
    private ulong samuraiHiganbanaTarget;
    private int reaperVoidWaitStack;
    private XaiverReaperMovementObservation reaperMovement;
    private XaiverMudraProgress mudra;
    private XaiverMudraRoute mudraRoute;
    private long mudraStart, mudraRetryAfter;
    private ulong mudraTarget, mudraRangeRejectedTarget;
    private uint mudraRangeRejectedRow;
    private ulong suitonBurstTarget;
    private long suitonBurstUntil;
    private bool awaitingSuitonStatus;
    private ulong tcjTarget;
    private long tcjPendingUntil;
    private XaiverNinjaOpeningGcdGate ninjaPhantomOpening = new(false);
    private long ninjaOpenedAt, ninjaTeamPendingUntil, ninjaStrikePendingUntil;
    private ulong ninjaStrikePendingTarget, ninjaTeamPendingTarget;
    private long ninjaDreamReadySince;
    private long ninjaNinkiPendingUntil;
    private int ninjaNinkiBefore, ninjaNinkiDelta;
    private long kassatsuPendingUntil, kassatsuSpendPendingUntil;
    private bool mudraPowered;
    private uint tcjLastSubmitted;
    private bool tcjArea;
    internal bool KeepTargetForMudra => mudra != XaiverMudraProgress.Inactive || tcjTarget != 0 ||
        tcjPendingUntil > Environment.TickCount64;
    internal bool IsHalted { get; private set; }
    public string Status { get; private set; } = "關閉";

    public bool Start(uint selectedJob, bool areaMode)
    {
        if (XaiverRotationEngine.FindPve(selectedJob) is not { Adapter: XaiverPveAdapterKind.Melee } rules)
            return false;
        rows.Clear();
        unlockLevels.Clear();
        tcjVariants.Clear();
        var required = rules.ActionNames.ToHashSet(StringComparer.Ordinal);
        var baseJob = rules.BaseJobRow;
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in XaiverLocalActionRows.KnownPveRows())
        {
            if (a.IsPvP) continue;
            if (XaiverLocalActionRows.Key(a) is not { } nativeName) continue;
            if (a.RowId == XaiverPositional.TrueNorthAction && a.IsRoleAction && nativeName == "True North")
            {
                rows.TryAdd(nativeName, a.RowId);
                unlockLevels[nativeName] = a.ClassJobLevel;
                continue;
            }
            if (selectedJob == 30 && XaiverNinjaTenChiJin.VerifyVariant(a.RowId, nativeName, a.ClassJobCategory.RowId, a.IsPvP))
            {
                tcjVariants.Add(a.RowId);
                continue;
            }
            if (selectedJob == 30 && nativeName == "Ten Chi Jin" &&
                (a.RowId != XaiverNinjaTenChiJin.ActionRow || a.ClassJobCategory.RowId != 92)) continue;
            var verified = XaiverMeleeActionRows.NativeException(selectedJob, a.RowId, a.ClassJobCategory.RowId,
                nativeName, a.IsPvP);
            if (verified is null && a.ClassJob.RowId != selectedJob && a.ClassJob.RowId != baseJob) continue;
            var name = verified ?? nativeName;
            if (!required.Contains(name)) continue;
            // The same English name also exists on the adjusted PvE mudra rows.
            if (selectedJob == 30 && name is ("Ten" or "Chi" or "Jin") &&
                a.RowId is not (2259 or 2261 or 2263)) continue;
            // Avoid same-name Ten Chi Jin variants; TCJ variants are validated separately above.
            if (selectedJob == 30 && name == "Fuma Shuriken" && a.RowId != 2265) continue;
            if (selectedJob == 30 && name == "Katon" && a.RowId != 2266) continue;
            if (selectedJob == 30 && name == "Raiton" && a.RowId != 2267) continue;
            if (selectedJob == 30 && name == "Suiton" && a.RowId != 2271) continue;
            if (selectedJob == 30 && name == "Trick Attack" && a.RowId != 2258) continue;
            if (selectedJob == 30 && name == "Kunai's Bane" && a.RowId != 36958) continue;
            if (rows.TryAdd(name, a.RowId)) unlockLevels[name] = a.ClassJobLevel;
            else ambiguous.Add(name);
        }
        foreach (var name in ambiguous)
            rows.Remove(name);
        if (!rows.ContainsKey(rules.StarterAction))
        {
            Status = "無法驗證該近戰職業的起手技能，未啟動。";
            return false;
        }
        ninjaOpenedAt = -1;
        ninjaPhantomOpening = new(false);
        ninjaTeamPendingUntil = ninjaStrikePendingUntil = 0;
        ninjaStrikePendingTarget = ninjaTeamPendingTarget = 0;
        ninjaDreamReadySince = -1;
        ninjaNinkiPendingUntil = 0;
        ninjaNinkiBefore = ninjaNinkiDelta = 0;
        job = selectedJob;
        gcdStarter = rules.StarterAction;
        area = areaMode;
        nextAttempt = 0;
        rejectedActions.Reset();
        lowDragoonSurgeBackoff.Reset();
        lowDragoonSurgePendingUntil = 0;
        medicineWindow.Reset(false);
        nextMedicineAttempt = 0;
        medicineObservedTarget = 0;
        weavesUsed = 0;
        monkRangedChakraBefore = 0;
        monkRangedChakraAcceptedAt = -1;
        lastRemaining = 0;
        lastWeaponskill = null;
        lastWeaponskillId = 0;
        lastWeaponskillAt = 0;
        lastPositionForecastTarget = 0;
        dragoonLastWeaponskillTarget = 0;
        monkLastWeaponskillTarget = 0;
        samuraiLastWeaponskillTarget = 0;
        viperFollowupStage = 0;
        viperLastWeaponskillTarget = 0;
        viperLastTwinAt = 0;
        viperUsedTwinLanes = 0;
        viperLastFollowupId = 0;
        viperFollowupSince = viperLastFollowupAt = 0;
        viperOpenedAt = -1;
        viperUsedOpeningVice = false;
        trueNorthPendingUntil = 0;
        reaperReapedAtStack = reaperSpentAtStack = 0;
        reaperWeaveAcceptedAtStack = 0;
        reaperSacrificiumAccepted = false;
        reaperOpenedAt = -1;
        reaperVoidWaitAt = reaperEntryPendingUntil = reaperPerfectioPendingUntil = reaperExecutionerPendingUntil = 0;
        samuraiOpenedAt = -1;
        samuraiOpening.Reset();
        samuraiOpeningGcds.Reset();
        samuraiOpeningTendoPairs = 0;
        samuraiOpeningMeikyoObserved = false;
        samuraiRepeatWaitAt = -1;
        samuraiHiganbanaPendingUntil = 0;
        samuraiHiganbanaTarget = 0;
        reaperVoidWaitStack = 0;
        reaperMovement = default;
        mudra = XaiverMudraProgress.Inactive;
        mudraRetryAfter = 0;
        mudraRangeRejectedTarget = 0;
        mudraRangeRejectedRow = 0;
        mudraTarget = 0;
        ClearSuitonBurst();
        ClearTenChiJin();
        kassatsuPendingUntil = kassatsuSpendPendingUntil = 0;
        mudraPowered = false;
        IsHalted = false;
        Status = "已啟動近戰自動循環（預覽）。";
        return true;
    }

    public void Stop(string reason)
    {
        rejectedActions.Reset();
        lowDragoonSurgeBackoff.Reset();
        lowDragoonSurgePendingUntil = 0;
        medicineWindow.Reset(false);
        Status = reason;
        mudra = XaiverMudraProgress.Inactive;
        mudraRetryAfter = 0;
        mudraRangeRejectedTarget = 0;
        mudraRangeRejectedRow = 0;
        mudraTarget = 0;
        ClearSuitonBurst();
        ClearTenChiJin();
        kassatsuPendingUntil = kassatsuSpendPendingUntil = 0;
        mudraPowered = false;
        IsHalted = false;
    }

    private void ClearTenChiJin()
    {
        tcjTarget = 0;
        tcjPendingUntil = 0;
        tcjLastSubmitted = 0;
        tcjArea = false;
    }

    private bool TenChiJinVariantAllowed(uint row)
    {
        var name = XaiverNinjaTenChiJin.VariantName(row);
        return name is not null && tcjVariants.Contains(row) &&
            rows.TryGetValue(name, out var normal) && Plugin.AllowsSkill(normal, row) &&
            Plugin.AllowsSkill(XaiverNinjaTenChiJin.Slot(row), row);
    }

    private bool CanTenChiJinRoute(bool useArea) =>
        useArea ? TenChiJinVariantAllowed(XaiverNinjaTenChiJin.FumaJin) &&
            TenChiJinVariantAllowed(XaiverNinjaTenChiJin.Katon) && TenChiJinVariantAllowed(XaiverNinjaTenChiJin.Doton) &&
            XaiverOffensiveAoeGuard.CandidateAllowed(XaiverNinjaTenChiJin.Katon) &&
            XaiverOffensiveAoeGuard.CandidateAllowed(XaiverNinjaTenChiJin.Doton)
            : TenChiJinVariantAllowed(XaiverNinjaTenChiJin.FumaTen) &&
            TenChiJinVariantAllowed(XaiverNinjaTenChiJin.Raiton) && TenChiJinVariantAllowed(XaiverNinjaTenChiJin.Suiton);

    private void ClearSuitonBurst()
    {
        suitonBurstTarget = 0;
        suitonBurstUntil = 0;
        awaitingSuitonStatus = false;
    }

    private void RecoverNinjaMudra(string reason)
    {
        mudra = XaiverMudraProgress.Inactive;
        mudraTarget = 0;
        mudraPowered = false;
        Status = reason;
        // The ordinary Ninja gate still waits for a neutral native Ninjutsu slot.
        // Never complete a mismatched route on a new target or send an unverified spell.
    }

    public unsafe void Update(IPlayerCharacter actor, IBattleNpc target)
    {
        var area = this.area && XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level);
        var now = Environment.TickCount64;
        var medicineEffect = XaiverMedicineEffects.For(job);
        var medicineSeconds = 0f;
        if (medicineEffect is { } effect)
        {
            if (effect.OnTarget)
            {
                if (medicineObservedTarget != 0 && medicineObservedTarget != target.GameObjectId)
                    medicineWindow.Reset(false,preserveTimed:true);
                medicineObservedTarget = target.GameObjectId;
            }
            var statusList = effect.OnTarget ? target.StatusList : actor.StatusList;
            foreach (var status in statusList)
                if (status.SourceId == actor.EntityId && status.StatusId == effect.Status)
                {
                    medicineSeconds = status.RemainingTime;
                    break;
                }
            medicineWindow.Observe(now, medicineSeconds, effect.Duration);
        }
        float ReadDistance() => Vector2.Distance(new(actor.Position.X, actor.Position.Z),
            new(target.Position.X, target.Position.Z)) - Math.Max(0, target.HitboxRadius);
        var scopedPositionDistance = job is 20 or 34 ? ReadDistance() : (float?)null;
        // Invalidate a prior verified goal even during a queue/animation lock or far-range
        // repeat hold; none of those early returns may leave an obsolete direction active.
        if (scopedPositionDistance is float observedDistance && !Plugin.IsTeachingProbe &&
            Plugin.WantsPositionalForecast(job) && !XaiverMonkSamuraiPositionals.InReach(observedDistance))
            Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now);
        var reaperTiming = job == 39;
        var reaperStationary = reaperTiming && reaperMovement.Observe(actor.Position, now);
        var observedReaper = reaperTiming ? Plugin.JobGauges.Get<RPRGauge>() : null;
        var activeShroudPoll = observedReaper is { LemureShroud: > 0 } ||
            observedReaper is { EnshroudedTimeRemaining: > 0 };
        if (now < nextAttempt && !Plugin.IsTeachingProbe)
            return;
        var viperTiming = job == 41;
        var ninjaTiming = job == 30;
        var monkTiming = job == 20;
        nextAttempt = now + (viperTiming ? XaiverViperTiming.CandidatePollMilliseconds :
            monkTiming ? XaiverMonkTiming.PollMilliseconds : XaiverActionCadence.PollMilliseconds);
        if (ninjaTiming) nextAttempt = now + XaiverNinjaBurstPolicy.PollMilliseconds;
        if (reaperTiming) nextAttempt = now + (activeShroudPoll
            ? XaiverReaperPolicy.ShroudPollMilliseconds : XaiverReaperPolicy.CandidatePollMilliseconds);
        var m = ActionManager.Instance();
        if (ninjaTiming && m != null && !Plugin.IsTeachingProbe)
            ninjaPhantomOpening.Observe(m->LastHandledActionSequence);
        if (m == null || m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock) || (m->AnimationLock > 0 && !XaiverTeachingForecast.Active) ||
            (actor.StatusFlags & StatusFlags.IsCasting) != 0)
        {
            if (monkTiming && scopedPositionDistance is > XaiverMeleeUptime.MeleeReach and <= XaiverMonkRangedChakra.MaximumRange &&
                Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.MonkRangedChakra))
                XaiverLiveDiagnostics.Gate(m == null ? XaiverDecisionReason.HostUnavailable :
                    m->ActionQueued ? XaiverDecisionReason.NativeQueuePending :
                    !float.IsFinite(m->AnimationLock) ? XaiverDecisionReason.NativeInvalidAnimationLock :
                    m->AnimationLock > 0 && !XaiverTeachingForecast.Active ? XaiverDecisionReason.AnimationLock :
                    (actor.StatusFlags & StatusFlags.IsCasting) != 0 ? XaiverDecisionReason.NativeCasting :
                    XaiverDecisionReason.NativeConfirmationPending);
            if (m != null) ForecastPosition(m, actor, target, now, area);
            if (monkTiming) nextAttempt = now + XaiverMonkTiming.BusyPollMilliseconds;
            return;
        }
        var distance = scopedPositionDistance ?? ReadDistance();
        if (!float.IsFinite(distance)) return;
        var near = XaiverMeleeUptime.InMeleeReach(distance);
        var dragoonOuterLine = !XaiverVisibleRangedEngagement.Active && job == 22 && XaiverDragoonPolicy.CanUseOuterLine(area, near, distance);
        var engaged = (target.StatusFlags & StatusFlags.InCombat) != 0;
        var rangedEngaged = XaiverVisibleRangedEngagement.RangedEngaged(actor,target);
        var outerArea = XaiverMeleeUptime.MayUseOuterArea(job, distance, area, engaged);
        var monkMeditatesAtRange = job == 20 && !Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.NoMeditation) &&
            Plugin.Condition[ConditionFlag.InCombat] && XaiverMonkMeditation.OutOfReach(distance, area);
        var enemy = target.GameObjectId;
        var source = actor.EntityId;
        float Remaining(uint id, bool onTarget = false)
        {
            var statuses = onTarget ? target.StatusList : actor.StatusList;
            foreach (var s in statuses)
                if (s.StatusId == id && s.SourceId == source && float.IsFinite(s.RemainingTime) && s.RemainingTime > 0)
                    return s.RemainingTime;
            return 0;
        }
        bool Known(string name) => rows.ContainsKey(name) &&
            (!unlockLevels.TryGetValue(name, out var unlock) || unlock <= actor.Level);
        bool Enabled(string name, bool automaticBurst = true) => Known(name) && rows.TryGetValue(name, out var enabledId) &&
            Plugin.AllowsSkill(enabledId, automaticBurst: automaticBurst);
        float? CooldownLeft(string name)
        {
            if (!Enabled(name) || !rows.TryGetValue(name, out var id) || !m->IsRecastTimerActive(ActionType.Action, id))
                return null;
            var left = m->GetRecastTime(ActionType.Action, id) - m->GetRecastTimeElapsed(ActionType.Action, id);
            return float.IsFinite(left) && left > 0 ? left : null;
        }
        bool Prev(params string[] names) => m->Combo.Timer > 0 &&
            names.Any(n => rows.TryGetValue(n, out var id) && id == m->Combo.Action);
        ActionChoice Target(string action, params string[] upgrades) => Ready(m, enemy, action, upgrades);
        ActionChoice Around(string action, params string[] upgrades) => Ready(m, Self, action, upgrades);
        ActionChoice Area(string action, params string[] upgrades) => area ? Around(action, upgrades) : default;
        // Compare the exact selected row before it can block a legal alternative.
        ActionChoice WithCurrentFootprint(ActionChoice candidate) =>
            candidate.IsValid && XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Id) ? candidate : default;
        ActionChoice First(params ActionChoice[] actions) => actions.FirstOrDefault(a => a.IsValid);

        var meikyoActive = job == 34 && Remaining(XaiverSamuraiQuickPolicy.MeikyoActive) > 0;
        if (job == 34 && XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(actor.Level, Plugin.IsTeachingProbe,
                Plugin.Condition[ConditionFlag.InCombat], meikyoActive) && Enabled("Meikyo Shisui"))
        {
            var prep = Around("Meikyo Shisui");
            if (prep.Id == XaiverSamuraiQuickPolicy.MeikyoShisui)
            {
                // Read-only: never route a pre-pull suggestion through native submission.
                Plugin.ObserveReadOnlyTeachingHint(prep.Id, prep.Name, now);
                return;
            }
        }
        if (!near && job != 30 && !dragoonOuterLine && !monkMeditatesAtRange &&
            !XaiverMeleeUptime.MayUseRangedOpportunity(job, distance, near, true, rangedEngaged))
        {
            Status = "目前目標超出已核對的近戰／遠距技能範圍，或未確認交戰。";
            return;
        }

        // Mudra and Ten Chi Jin explicitly supersede ordinary positional weaponskills.
        // Cancel a prior BossMod goal before the stationary TCJ sequence sees a movement frame.
        void BlockNinjaPosition()
        {
            if (!Plugin.IsTeachingProbe && Plugin.WantsPositionalForecast(job))
                Plugin.PositionalHint.Observe(job, enemy, null, now);
        }
        if (job == 30)
        {
            if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)
            {
                BlockNinjaPosition();
                if (tcjTarget == 0)
                {
                    tcjTarget = enemy;
                    tcjArea = area && distance <= XaiverNinjaTenChiJin.DotonDistance &&
                        Remaining(XaiverNinjaTenChiJin.DotonStatus) <= 0 && CanTenChiJinRoute(true);
                }
                tcjPendingUntil = 0;
                if (tcjTarget != enemy || distance > XaiverNinjaTenChiJin.MaxTargetDistance ||
                    !Enabled("Ten Chi Jin", automaticBurst: false)) return;

                var row = XaiverNinjaTenChiJin.Next(m->GetAdjustedActionId(XaiverNinjaTenChiJin.Ten),
                    m->GetAdjustedActionId(XaiverNinjaTenChiJin.Chi),
                    m->GetAdjustedActionId(XaiverNinjaTenChiJin.Jin), tcjArea, tcjLastSubmitted);
                if (!TenChiJinVariantAllowed(row) || row == XaiverNinjaTenChiJin.Doton &&
                    distance > XaiverNinjaTenChiJin.DotonDistance) return;
                var on = row == XaiverNinjaTenChiJin.Doton ? Self : enemy;
                var sequenceBeforeTcj = m->LastUsedActionSequence;
                if (m->GetActionStatus(ActionType.Action, row, on) == 0 &&
                    Submit(m, new(row, on, XaiverNinjaTenChiJin.VariantName(row)!), XaiverNinjaBurstPolicy.AfterInputMilliseconds))
                {
                    tcjLastSubmitted = row;
                    lastWeaponskill = XaiverNinjaTenChiJin.VariantName(row);
                    if (!Plugin.IsTeachingProbe) ninjaPhantomOpening.Submitted(sequenceBeforeTcj, m->LastUsedActionSequence);
                    lastWeaponskillId = row;
                    lastWeaponskillAt = now;
                    if (row == XaiverNinjaTenChiJin.Suiton)
                    {
                        suitonBurstTarget = enemy;
                        suitonBurstUntil = now + 3500;
                        awaitingSuitonStatus = true;
                    }
                }
                return;
            }
            if (tcjPendingUntil > now)
            {
                BlockNinjaPosition();
                return;
            }
            if (XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(tcjTarget != 0, tcjLastSubmitted,
                    now - lastWeaponskillAt, XaiverNinjaBurstPolicy.HasNativeTenChiJinMorph(
                        m->GetAdjustedActionId(XaiverNinjaTenChiJin.Ten),
                        m->GetAdjustedActionId(XaiverNinjaTenChiJin.Chi),
                        m->GetAdjustedActionId(XaiverNinjaTenChiJin.Jin))))
            {
                // Preserve a verified stage briefly if the native replacement survives
                // a stale status snapshot. Don't send until active status is observed.
                BlockNinjaPosition();
                return;
            }
            if (tcjTarget != 0) ClearTenChiJin();
        }

        ActionChoice MudraInput(string name)
        {
            if (!Enabled(name) || !rows.TryGetValue(name, out var root)) return default;
            var adjusted = m->GetAdjustedActionId(root);
            return XaiverMeleeLivePolicy.IsVerifiedMudraId(name, adjusted) && Plugin.AllowsSkill(root, adjusted)
                ? new(adjusted, Self, name) : default;
        }

        if (job == 30 && mudra != XaiverMudraProgress.Inactive)
        {
            BlockNinjaPosition();
            var mudraAge = now - mudraStart;
            if (rows.TryGetValue("Ninjutsu", out var recoveryRoot))
            {
                var nativeStage = m->GetAdjustedActionId(recoveryRoot);
                if (mudraTarget == enemy && XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(
                    mudra, nativeStage, Remaining(496) > 0, mudraAge))
                {
                    mudraRetryAfter = now + XaiverNinjaBurstPolicy.MudraRecoveryBackoffMilliseconds;
                    RecoverNinjaMudra("首次結印未確認，恢復普通循環並短暫延後重新結印。");
                    return;
                }
                if (XaiverNinjaBurstPolicy.MayClearOwnedRabbit(mudra, mudraTarget == enemy, nativeStage, mudraAge) &&
                    rows.TryGetValue("Rabbit Medium", out var rabbit) && rabbit == XaiverNinjaBurstPolicy.RabbitMediumAction &&
                    Enabled("Ninjutsu") && Enabled("Rabbit Medium") && Plugin.AllowsSkill(recoveryRoot, rabbit))
                {
                    // A confirmed failed owned route can only recover the actual Rabbit, never resume its inputs.
                    // Keep ownership through a native readiness/rejection delay, within the original 4.5s deadline.
                    mudra = XaiverMudraProgress.AwaitingRabbit;
                    if (m->GetActionStatus(ActionType.Action, rabbit, Self) == 0 &&
                        Submit(m, new(rabbit, Self, "Rabbit Medium"), XaiverNinjaBurstPolicy.AfterNinjutsuMilliseconds, recoveryRoot))
                    {
                        lastWeaponskill = "Rabbit Medium";
                        lastWeaponskillId = rabbit;
                        lastWeaponskillAt = now;
                        mudraRetryAfter = now + XaiverNinjaBurstPolicy.MudraRecoveryBackoffMilliseconds;
                        RecoverNinjaMudra("已解除失敗結印，恢復普通循環。");
                    }
                    return;
                }
            }
            if (mudra == XaiverMudraProgress.AwaitingRabbit)
            {
                RecoverNinjaMudra("失敗結印已變更或不再安全，等待遊戲重置後續接。");
                return;
            }
            if (distance > XaiverNinjaTenChiJin.MaxTargetDistance && mudraTarget == enemy && now - mudraStart <= 4500)
                return;
            if (mudraTarget != enemy)
            {
                RecoverNinjaMudra("結印期間目標已變更，等待遊戲重置結印後續接。");
                return;
            }
            if (now - mudraStart > 4500)
            {
                RecoverNinjaMudra("未確認結印狀態，等待遊戲重置結印後續接。");
                return;
            }
            if (!Enabled("Ninjutsu") || !Enabled(XaiverMeleeLivePolicy.MudraResult(mudraRoute)))
            {
                RecoverNinjaMudra("結印所需技能已停用，等待遊戲重置結印後續接。");
                return;
            }
            // Observe interim forms without submitting them, even when the player has disabled
            // those damage spells (for example Raiton while building Suiton).
            var jutsuRoot = rows["Ninjutsu"];
            var jutsuId = m->GetAdjustedActionId(jutsuRoot);
            var jutsuName = new[] { "Ninjutsu","Fuma Shuriken","Raiton","Katon","Hyosho Ranryu","Goka Mekkyaku","Suiton","Huton","Rabbit Medium" }
                .FirstOrDefault(name => rows.TryGetValue(name, out var id) && id == jutsuId);
            if (jutsuName is null) return;
            var step = XaiverMeleeLivePolicy.NextMudra(mudra, mudraRoute, jutsuName);
            var sequenceBeforeJutsu = m->LastUsedActionSequence;
            if (step == XaiverMudraDecision.Reject)
            {
                RecoverNinjaMudra("結印狀態與預期不符，等待遊戲重置結印後續接。");
            }
            else if (step is XaiverMudraDecision.EnterTen or XaiverMudraDecision.EnterChi or XaiverMudraDecision.EnterJin)
            {
                var input = MudraInput(step == XaiverMudraDecision.EnterTen ? "Ten" :
                    step == XaiverMudraDecision.EnterChi ? "Chi" : "Jin");
                if (input.IsValid && m->GetActionStatus(ActionType.Action, input.Id, Self, false) == 0 &&
                    Submit(m, input with { Target = Self }, XaiverNinjaBurstPolicy.AfterInputMilliseconds))
                    mudra = mudra == XaiverMudraProgress.AwaitingSecond
                        ? XaiverMudraProgress.AwaitingThird : XaiverMudraProgress.AwaitingSecond;
            }
            else if (step == XaiverMudraDecision.Cast && Plugin.AllowsSkill(jutsuRoot, jutsuId) &&
                     XaiverNativeHostileRange.ConfirmedVeto(jutsuId, enemy))
            {
                // Keep owned sequence until native readiness returns or original deadline expires.
                // After neutral, don't repeatedly spend mudra on this same positively rejected result.
                mudraRangeRejectedTarget = enemy;
                mudraRangeRejectedRow = jutsuId;
            }
            else if (step == XaiverMudraDecision.Cast && Plugin.AllowsSkill(jutsuRoot, jutsuId) &&
                     m->GetActionStatus(ActionType.Action, jutsuId, enemy) == 0 &&
                     Submit(m, new(jutsuId, enemy, jutsuName), XaiverNinjaBurstPolicy.AfterNinjutsuMilliseconds, jutsuRoot))
            {
                lastWeaponskill = jutsuName;
                if (!Plugin.IsTeachingProbe) ninjaPhantomOpening.Submitted(sequenceBeforeJutsu, m->LastUsedActionSequence);
                lastWeaponskillId = jutsuId;
                lastWeaponskillAt = now;
                if (XaiverMeleeLivePolicy.MudraThird(mudraRoute) is not null)
                {
                    suitonBurstTarget = enemy;
                    suitonBurstUntil = now + 3500;
                    awaitingSuitonStatus = true;
                }
                if (mudraRangeRejectedTarget == enemy && mudraRangeRejectedRow == jutsuId)
                {
                    mudraRangeRejectedTarget = 0;
                    mudraRangeRejectedRow = 0;
                }
                if (mudraPowered) kassatsuSpendPendingUntil = now + 900;
                mudraPowered = false;
                mudra = XaiverMudraProgress.Inactive;
                mudraTarget = 0;
            }
            return;
        }

        // The owned Mudra/TCJ paths above already resolved or returned. A
        // player-started native sequence (including a morph before its status)
        // must also be protected before common role utilities, party mitigation,
        // medicine or ordinary job actions can interrupt it.
        if (job == 30 && XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))
        {
            BlockNinjaPosition();
            return;
        }

        var firstName = gcdStarter;
        var referenceId = rows[firstName];
        bool gcd = XaiverTeachingForecast.NextGcd(m, referenceId) || !m->IsRecastTimerActive(ActionType.Action, referenceId);
        var baseCycle = gcd ? 0 : m->GetRecastTime(ActionType.Action, referenceId);
        var remaining = gcd ? 0 : baseCycle - m->GetRecastTimeElapsed(ActionType.Action, referenceId);
        if (!float.IsFinite(remaining)) return;
        bool recentWeaponskill = lastWeaponskillId != 0 && now - lastWeaponskillAt <= 4000;
        float? viperMeasuredCycle = null;
        var reaperObservedCycle = reaperTiming && !gcd ? baseCycle : float.NaN;
        var recentReaping = reaperTiming && recentWeaponskill && XaiverReaperPolicy.IsReaping(lastWeaponskill);
        var nativeReapingRemaining = float.NaN;
        var recentNinjutsu = ninjaTiming && recentWeaponskill && now - lastWeaponskillAt <= 1900 &&
            XaiverNinjaBurstPolicy.IsNinjutsuGcd(lastWeaponskillId);
        var ninjaMeasuredCycle = float.NaN;
        if (recentWeaponskill && (recentNinjutsu || XaiverMeleeLivePolicy.HasMeleeSpecialRecast(job, lastWeaponskill)) &&
            m->IsRecastTimerActive(ActionType.Action, lastWeaponskillId))
        {
            var time = m->GetRecastTime(ActionType.Action, lastWeaponskillId);
            var extra = time - m->GetRecastTimeElapsed(ActionType.Action, lastWeaponskillId);
            if (float.IsFinite(time) && float.IsFinite(extra) && time is > 0 and <= 4 && extra > 0)
            {
                // Preserve both native gates. In particular a ready base combo row
                // isn't a free weaponskill during a special Reaping/Generation recast.
                if (!XaiverTeachingForecast.Gcd) gcd = false;
                // Ninja's verified ninjutsu rows share group 58 with Spinning Edge.
                // Read the accepted row's actual cycle instead of its 2.5s proxy.
                remaining = recentNinjutsu && time <= 1.75f ? extra : Math.Max(remaining, extra);
                if (recentNinjutsu) ninjaMeasuredCycle = time;
                if (viperTiming)
                {
                    viperMeasuredCycle = time;
                    remaining = XaiverViperTiming.NativeWeaveRemaining(remaining, extra);
                }
                if (reaperTiming) reaperObservedCycle = time;
                if (recentReaping) nativeReapingRemaining = extra;
            }
        }
        if (recentReaping && !gcd)
            remaining = XaiverReaperPolicy.ReapingWeaveRemaining(remaining, nativeReapingRemaining, now - lastWeaponskillAt);
        remaining = XaiverTeachingForecast.WeaveRemaining(remaining, m->AnimationLock);
        var weaveLock = XaiverTeachingForecast.WeaveLock(m->AnimationLock);
        if (gcd || remaining > lastRemaining + 0.15f) weavesUsed = 0;
        lastRemaining = remaining;
        // Do not treat special recasts or an ongoing shroud as the ordinary reference clock.
        var ordinaryEarly = !recentNinjutsu && !recentReaping && !viperMeasuredCycle.HasValue &&
            !(observedReaper is { LemureShroud: > 0 } || observedReaper is { EnshroudedTimeRemaining: > 0 }) &&
            !XaiverVisibleRangedEngagement.Active && XaiverOrdinaryGcdQueue.TryOpen(m, referenceId);
        gcd |= ordinaryEarly;
        // These transformation GCDs can run shorter than the ordinary melee clock.
        bool shortGcd = (baseCycle > 0 && XaiverWeaveBudget.IsShortCycle(baseCycle)) || recentNinjutsu || reaperTiming && XaiverReaperPolicy.UseSingleWeave(reaperObservedCycle,
                recentWeaponskill ? lastWeaponskill : null) ||
            viperTiming && XaiverViperTiming.UseSingleWeave(Plugin.JobGauges.Get<VPRGauge>().AnguineTribute,
                recentWeaponskill ? lastWeaponskill : null, viperMeasuredCycle);
        if (!gcd && monkTiming && shortGcd && weavesUsed == 1 &&
            XaiverMonkLivePolicy.CanConsiderSecondWeave(recentWeaponskill && monkLastWeaponskillTarget == enemy,
                baseCycle, remaining, weaveLock))
            shortGcd = false;
        var observedViperStage = viperTiming ? (byte)Plugin.JobGauges.Get<VPRGauge>().SerpentCombo : (byte)0;
        var pairedViperWeave = !gcd && viperTiming && XaiverViperTiming.CanUseTwinWeave(
            observedViperStage, recentWeaponskill ? lastWeaponskill : null, viperMeasuredCycle,
            viperLastWeaponskillTarget == enemy, weavesUsed, remaining, weaveLock);
        // Locked mudra / Ten Chi Jin sequences have already returned; reserve short-cycle windows for their rotation.
        var reaperGauge = observedReaper;
        var reaperStackAtDecision = reaperGauge?.LemureShroud ?? 0;
        var reaperInShroud = reaperGauge is not null && (reaperGauge.LemureShroud > 0 ||
            reaperGauge.EnshroudedTimeRemaining > 0 || Remaining(XaiverReaperPolicy.Enshrouded) > 0);
        if (reaperTiming && !reaperInShroud)
        {
            if (now < reaperEntryPendingUntil) return;
            reaperVoidWaitAt = 0;
            reaperVoidWaitStack = 0;
            reaperReapedAtStack = reaperSpentAtStack = 0;
            reaperWeaveAcceptedAtStack = 0;
            reaperSacrificiumAccepted = false;
        }
        var waitingForShroudStack = recentReaping &&
            XaiverReaperPolicy.WaitForReapConfirmation(reaperReapedAtStack, reaperStackAtDecision, now - lastWeaponskillAt);
        var ninjaNinjutsuWindow = ninjaTiming && XaiverNinjaBurstPolicy.MeasuredNormalNinjutsu(lastWeaponskillId, ninjaMeasuredCycle);
        bool weave = !gcd && (ninjaNinjutsuWindow
            ? XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(weavesUsed, remaining, weaveLock)
            : XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd, weaveLock));
        var shroudWindow = reaperInShroud &&
            XaiverReaperPolicy.CanUseShroudWindow(gcd, reaperStackAtDecision, reaperWeaveAcceptedAtStack,
                waitingForShroudStack, weavesUsed, remaining, weaveLock, shortGcd);
        if (reaperInShroud) weave = shroudWindow;
        if (ordinaryEarly) weave = false; // A shared GCD queue window owns the lane, even if a special weave was observed.
        if (!gcd && !weave && !pairedViperWeave)
        {
            if (monkTiming && !near && distance <= XaiverMonkRangedChakra.MaximumRange &&
                Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.MonkRangedChakra))
                XaiverLiveDiagnostics.Gate(XaiverDecisionReason.NoWeaveWindow);
            ForecastPosition(m, actor, target, now, area);
            return;
        }

        if (weave && (!(reaperInShroud || ninjaNinjutsuWindow) ||
                      XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd, weaveLock)) &&
            (!viperTiming || observedViperStage == 0) &&
            XaiverJobUtilityWeave.FindInterrupt(m, actor, target) is { } crowdControl)
        {
            if (Submit(m, new(crowdControl.Row, crowdControl.Target, crowdControl.Name), XaiverWeaveBudget.RetryMilliseconds))
            {
                weavesUsed++;
                if (reaperInShroud)
                    reaperWeaveAcceptedAtStack = reaperStackAtDecision;
                return;
            }
            if (Plugin.IsTraining) return;
        }

        if (weave && !shortGcd && !reaperInShroud && observedViperStage == 0 &&
            XaiverJobUtilityWeave.Find(m, actor, target, considerInterrupt: false) is { } utility)
        {
            if (Submit(m, new(utility.Row, utility.Target, utility.Name), XaiverWeaveBudget.RetryMilliseconds))
            {
                weavesUsed++;
                return;
            }
            if (Plugin.IsTraining) return;
        }

        if (!XaiverVisibleRangedEngagement.TargetlessDefense && weave && !shortGcd && !reaperInShroud && !ninjaNinjutsuWindow && observedViperStage == 0 &&
            XaiverPartyMitigationWeave.TryUse(m, actor, weave, now))
        {
            weavesUsed++;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            return;
        }

        // Leave emergency interruption/utility and special short cycles intact.
        // Only an ordinary legal first weave against a live nearby target can consume a medicine.
        var medicineTransformed = reaperInShroud || ninjaNinjutsuWindow ||
            (job == 30 && (area || KeepTargetForMudra || Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)) ||
            (job == 41 && (observedViperStage != 0 || Plugin.JobGauges.Get<VPRGauge>().AnguineTribute > 0 || Remaining(3670) > 0));

        XaiverEnemyArc? observation = null;
        XaiverEnemyArc EnemyArc()
        {
            if (!observation.HasValue) observation = XaiverMeleeFacing.Read(actor, target);
            return observation.Value;
        }
        void PreviewPosition(ActionChoice upcoming, bool blocked = false)
        {
            if (Plugin.IsTeachingProbe || !Plugin.WantsPositionalForecast(job)) return;
            if (blocked || upcoming.IsValid)
                Plugin.PositionalHint.Observe(job, enemy, blocked ? null : upcoming.Name, now);
            else
                // No ready/selected candidate this poll is not proof the next GCD has no positional.
                Plugin.PositionalHint.InvalidateDecision(job, enemy);
        }
        ActionChoice TrueNorthFor(ActionChoice upcoming, bool beforeAbility = false)
        {
            if (!beforeAbility && upcoming.IsValid) PreviewPosition(upcoming);
            if (!upcoming.IsValid || !Plugin.UseTrueNorthForPositionals || !weave || !near ||
                now < trueNorthPendingUntil || !Enabled("True North") ||
                !XaiverPositional.MayUseTrueNorthInWindow(weavesUsed, remaining, shortGcd,
                    weaveLock, beforeAbility))
                return default;

            var requiredPosition = XaiverPositional.ForAction(upcoming.Name);
            // Monk, Dragoon and Samurai finish movement during the last safe weave,
            // rather than inserting True North after a ready weaponskill.
            if (!beforeAbility && Plugin.BossModPositionRequested(job, enemy) &&
                (job is not (20 or 22 or 34 or 39) || !XaiverDragoonPolicy.MayWeaveMovementTrueNorth(remaining)))
                return default;
            if (requiredPosition == XaiverPositionalNeed.None ||
                !XaiverPositional.NeedsTrueNorth(EnemyArc(), requiredPosition) ||
                m->GetActionStatus(ActionType.Action, upcoming.Id, enemy, false) != 0)
                return default;

            var north = Resolve(m, "True North", []);
            if (north.Id != XaiverPositional.TrueNorthAction) return default;
            // Native ready is enough. Bypass only the recast check, and only with a confirmed spare charge.
            var nativeReady = m->GetActionStatus(ActionType.Action, north.Id, Self) == 0;
            if (!nativeReady &&
                (m->GetCurrentCharges(north.Id) == 0 || !m->IsRecastTimerActive(ActionType.Action, north.Id) ||
                 m->GetActionStatus(ActionType.Action, north.Id, Self, false) != 0))
                return default;
            return north with { Target = Self };
        }

        ActionChoice action = default;
        var selectedLowDragoonSurge = false;
        var selectedTcjArea = false;
        var ninjaNinkiAtDecision = 0;
        var reaperCommunioGrantsPerfectio = false;
        switch (job)
        {
            case 20: // Monk: observed forms and selective resource/burst actions.
            {
                var monk = Plugin.JobGauges.Get<MNKGauge>();
                var monkOptions = Plugin.MeleeQuickOptions(20);
                bool MonkOption(XaiverMeleeQuickOption option) => (monkOptions & option) != 0;
                var useBlitz = MonkOption(XaiverMeleeQuickOption.Blitz);
                var no120 = Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst);
                var no60 = MonkOption(XaiverMeleeQuickOption.No60);
                bool perfectBalance = Remaining(110) > 0;
                var preview = !gcd;
                ActionChoice MonkReady(ulong on, string name, params string[] upgrades)
                {
                    if (!preview) return Ready(m, on, name, upgrades);
                    var choice = Resolve(m, name, upgrades);
                    return choice.IsValid && m->GetActionStatus(ActionType.Action, choice.Id, on, false) == 0
                        ? choice with { Target = on } : default;
                }
                ActionChoice MonkTarget(string name, params string[] upgrades) => MonkReady(enemy, name, upgrades);
                ActionChoice MonkArea(string name, params string[] upgrades) => area ? MonkReady(Self, name, upgrades) : default;
                ActionChoice Opo() => First(MonkArea("Arm of the Destroyer","Shadow of the Destroyer"),
                    monk.OpoOpoFury == 0 && Known("Dragon Kick") ? MonkTarget("Dragon Kick") : default,
                    MonkTarget(firstName,"Leaping Opo"));
                ActionChoice Raptor() => First(MonkArea("Four-point Fury"),
                    monk.RaptorFury == 0 && Known("Twin Snakes") ? MonkTarget("Twin Snakes") : default,
                    MonkTarget("True Strike","Rising Raptor"));
                ActionChoice Coeurl() => First(MonkArea("Rockbreaker"),
                    monk.CoeurlFury == 0 && Known("Demolish") ? MonkTarget("Demolish") : default,
                    MonkTarget("Snap Punch","Pouncing Coeurl"));
                var monkFireSeconds = Remaining(3843);
                var monkWindSeconds = Remaining(3842);
                ActionChoice MonkFireReply() => XaiverMeleeUptime.MayUseMonkReply(monkFireSeconds, distance, wind: false)
                    ? MonkTarget("Fire's Reply") : default;
                ActionChoice MonkWindReply() =>
                    (!MonkOption(XaiverMeleeQuickOption.DelayReply) || !near || monkWindSeconds <= 3.5f) &&
                    XaiverMeleeUptime.MayUseMonkReply(monkWindSeconds, distance, wind: true)
                        ? MonkTarget("Wind's Reply") : default;
                if (!near && !(gcd && outerArea))
                {
                    if (gcd && XaiverMeleeUptime.MayUseRangedOpportunity(job, distance, near, gcd, engaged))
                    {
                        var farFire = MonkFireReply();
                        var farWind = MonkWindReply();
                        action = XaiverMeleeLivePolicy.ExpiringMonkReply(monkFireSeconds, farFire.IsValid,
                            monkWindSeconds, farWind.IsValid) == "Wind's Reply"
                            ? First(farWind, farFire) : First(farFire, farWind);
                    }
                    // Reply remains the first legal ranged GCD. Chakra is an
                    // ability; it may fill a legal weave or an otherwise empty
                    // GCD window, never enter the weaponskill/form receipt.
                    if (!XaiverMonkRangedChakra.WaitingForGauge(monkRangedChakraBefore, monk.Chakra, monkRangedChakraAcceptedAt, now))
                    {
                        monkRangedChakraBefore = 0;
                        monkRangedChakraAcceptedAt = -1;
                        if (XaiverMonkRangedChakra.MaySpend(MonkOption(XaiverMeleeQuickOption.MonkRangedChakra),
                                Plugin.Condition[ConditionFlag.InCombat], rangedEngaged, gcd, weave,
                                action.IsValid, actor.Level, monk.Chakra, distance))
                        {
                            using var scopedChakra = XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor, target, this.area);
                            var chakraChoice = Target("Howling Fist", "Enlightenment");
                            if (!chakraChoice.IsValid)
                                XaiverLiveDiagnostics.Candidate(
                                    rows.ContainsKey("Howling Fist") && (actor.Level < 74 || rows.ContainsKey("Enlightenment"))
                                        ? XaiverDecisionReason.RangedFallbackUnavailable : XaiverDecisionReason.MonkRangedSkillUnverified,
                                    XaiverMonkRangedChakra.ExpectedRow(actor.Level));
                            var chakraBefore = monk.Chakra;
                            if (chakraChoice.Id == XaiverMonkRangedChakra.ExpectedRow(actor.Level) &&
                                (gcd || XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd, weaveLock)) &&
                                Submit(m, chakraChoice, XaiverMonkTiming.AfterAcceptedMilliseconds))
                            {
                                monkRangedChakraBefore = chakraBefore;
                                monkRangedChakraAcceptedAt = now;
                                if (!gcd) weavesUsed++;
                                return; // Ability receipt only; do not record a weaponskill/position step.
                            }
                        }
                    }
                    if (!gcd) return;
                    if (XaiverMonkMeditation.CanMeditate(monkMeditatesAtRange, Plugin.Condition[ConditionFlag.InCombat],
                            gcd, actor.Level, monk.Chakra, distance, area, action.IsValid))
                    {
                        var meditation = Around("Steeled Meditation", "Forbidden Meditation");
                        if (meditation.Id is XaiverMonkMeditation.Steeled or XaiverMonkMeditation.Forbidden)
                            Submit(m, meditation, XaiverMonkTiming.AfterAcceptedMilliseconds);
                        return; // Self-only skill; never record it as a form/weapon combo step.
                    }
                    break;
                }
                ActionChoice SelectMonkGcd(out bool waitingOnBalance)
                {
                    waitingOnBalance = false;
                    var fireReply = MonkFireReply();
                    var windReply = MonkWindReply();
                    ActionChoice planned = XaiverMeleeLivePolicy.ExpiringMonkReply(monkFireSeconds, fireReply.IsValid,
                        monkWindSeconds, windReply.IsValid) switch
                    {
                        "Fire's Reply" => fireReply,
                        "Wind's Reply" => windReply,
                        _ => default,
                    };
                    var blitz = !planned.IsValid && useBlitz ? Resolve(m, "Masterful Blitz",
                        ["Celestial Revolution","Tornado Kick","Phantom Rush","Elixir Field","Elixir Burst","Flint Strike","Rising Phoenix"])
                        : default;
                    var blitzShape = XaiverMeleeFinisherTargets.ForBlitz(blitz.Name);
                    if (blitz.IsValid && blitzShape != XaiverMeleeFinisherTarget.None)
                    {
                        var on = blitzShape == XaiverMeleeFinisherTarget.Self ? Self : enemy;
                        if (m->GetActionStatus(ActionType.Action, blitz.Id, on, !preview) == 0)
                            planned = blitz with { Target = on };
                        else if (ordinaryEarly && !preview && Known("Masterful Blitz") && Known(blitz.Name!) &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(blitz.Id) &&
                            XaiverNativeHostileRange.Allows(blitz.Id, on) &&
                            m->GetActionStatus(ActionType.Action, blitz.Id, on, false) == 0)
                        {
                            // The exact transformed Blitz rows are not ordinary player-action
                            // queue rows. Reserve the true-ready frame before selecting a form.
                            waitingOnBalance = true;
                            return default;
                        }
                    }
                    if (!planned.IsValid && perfectBalance && Known("Masterful Blitz"))
                    {
                        static XaiverMonkBeastForm Form(BeastChakra kind) => kind switch
                        {
                            BeastChakra.OpoOpo => XaiverMonkBeastForm.Opo,
                            BeastChakra.Raptor => XaiverMonkBeastForm.Raptor,
                            BeastChakra.Coeurl => XaiverMonkBeastForm.Coeurl,
                            _ => XaiverMonkBeastForm.None,
                        };
                        var solar = MonkOption(XaiverMeleeQuickOption.Solar);
                        var lunar = MonkOption(XaiverMeleeQuickOption.Lunar);
                        var first = Form(monk.BeastChakra1);
                        var second = Form(monk.BeastChakra2);
                        var chooseSolar = XaiverMonkLivePolicy.ChooseSolarBalance(solar, lunar,
                            monk.Nadi.HasFlag(Nadi.Solar), monk.Nadi.HasFlag(Nadi.Lunar), first, second);
                        var third = Form(monk.BeastChakra3);
                        var candidates = third != XaiverMonkBeastForm.None ? XaiverMonkBeastForm.None :
                            XaiverMonkLivePolicy.BalanceCandidates(chooseSolar, first, first | second);
                        planned = First(
                            candidates.HasFlag(XaiverMonkBeastForm.Opo) ? Opo() : default,
                            candidates.HasFlag(XaiverMonkBeastForm.Raptor) ? Raptor() : default,
                            candidates.HasFlag(XaiverMonkBeastForm.Coeurl) ? Coeurl() : default);
                        // A legal Reply does not add Beast Chakra. It can fill a temporarily
                        // blocked Balance window without substituting the wrong form.
                        if (!planned.IsValid) planned = First(fireReply, windReply);
                        if (!planned.IsValid)
                        {
                            waitingOnBalance = true;
                            return default;
                        }
                    }
                    // Before Enhanced Perfect Balance is learned, spend the observed
                    // free-form buff on the normal Opo Fury route (or its AoE equivalent).
                    // Native readiness still decides; a disabled/unavailable Opo must not
                    // freeze the ordinary form fallback or invent Beast Chakra.
                    if (!planned.IsValid && perfectBalance && XaiverMonkLivePolicy.IsStandaloneBalanceLevel(actor.Level))
                        planned = Opo();
                    if (!planned.IsValid)
                        planned = First(fireReply, windReply,
                            Remaining(2513) > 0 ? Opo() :
                            Remaining(109) > 0 ? Coeurl() : Remaining(108) > 0 ? Raptor() : Opo());
                    return planned;
                }
                if (gcd)
                {
                    action = SelectMonkGcd(out var waitingOnBalance);
                    if (waitingOnBalance)
                    {
                        PreviewPosition(default, blocked: true);
                        return;
                    }
                }
                else
                {
                    bool afterOpo = lastWeaponskill is "Bootshine" or "Leaping Opo" or "Dragon Kick" or
                        "Arm of the Destroyer" or "Shadow of the Destroyer";
                    var balance = XaiverMonkLivePolicy.MayStartBalance(actor.Level, afterOpo, perfectBalance,
                        MonkOption(XaiverMeleeQuickOption.NoBalance), Enabled("Perfect Balance"),
                        useBlitz, Enabled("Masterful Blitz"), monk.BeastChakra1 == BeastChakra.None)
                        ? Around("Perfect Balance") : default;
                    bool prepareBalance = !no60 && CooldownLeft("Riddle of Fire") is > 0 and <= 6f;
                    var toBrotherhood = no120 ? null : CooldownLeft("Brotherhood");
                    var align120 = MonkOption(XaiverMeleeQuickOption.Align120);
                    var holdFire = align120 && toBrotherhood is > 0 and <= 8f;
                    var holdWind = MonkOption(XaiverMeleeQuickOption.WindAlign) && toBrotherhood is > 0 and <= 8f;
                    var riddle = !Plugin.SixtyMemberEnabled(job,7395,actor.Level) || holdFire ? default : Around("Riddle of Fire");
                    var brotherhood = no120 ? default : Around("Brotherhood");
                    var windRiddle = holdWind ? default : Around("Riddle of Wind");
                    var alignBuffs = riddle.IsValid && brotherhood.IsValid && weavesUsed == 0 &&
                        !shortGcd && XaiverWeaveBudget.CanFitTwo(remaining);
                    var chakraSpend = monk.Chakra >= 5 ? First(area ? WithCurrentFootprint(Target("Howling Fist","Enlightenment")) : default,
                        Target("Steel Peak","The Forbidden Chakra")) : default;
                    var spend = MonkOption(XaiverMeleeQuickOption.Spend);
                    var chakraAtRisk = XaiverMeleeLivePolicy.ShouldPrioritizeMonkChakra(monk.Chakra, Remaining(1182));
                    var pool = MonkOption(XaiverMeleeQuickOption.Pool) && !spend && !chakraAtRisk &&
                        !no120 && toBrotherhood is > 0 and <= 8f;
                    var previewPosition = Plugin.WantsPositionalForecast(job);
                    var blockedPosition = false;
                    var mnkNext = previewPosition || Plugin.UseTrueNorthForPositionals
                        ? SelectMonkGcd(out blockedPosition) : default;
                    if (previewPosition) PreviewPosition(mnkNext, blocked: blockedPosition);
                    // Ready burst buffs use the first legal weave rather than waiting
                    // behind optional Chakra spending or preparation for a future burst.
                    action = First(TrueNorthFor(mnkNext), chakraAtRisk ? chakraSpend : default,
                        alignBuffs ? brotherhood : default, riddle, brotherhood, windRiddle,
                        prepareBalance ? balance : default, spend ? chakraSpend : default,
                        balance, pool ? default : chakraSpend);
                }
                break;
            }

            case 22: // Dragoon: share the observed weaponskill route between GCDs and their setup.
                var drgQuick = Plugin.MeleeQuickOptions(22);
                bool DragoonOption(XaiverMeleeQuickOption option) => (drgQuick & option) != 0;
                var dragoon120 = !Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst);
                var dragoon60 = !DragoonOption(XaiverMeleeQuickOption.No60);
                var lance60=Plugin.SixtyMemberEnabled(job,85,actor.Level);
                var geir60=Plugin.SixtyMemberEnabled(job,3555,actor.Level);
                var noDragoonLeaps = DragoonOption(XaiverMeleeQuickOption.NoDash);
                var dragoonStraight = DragoonOption(XaiverMeleeQuickOption.Straight);
                var dragoonBlossom = DragoonOption(XaiverMeleeQuickOption.Blossom) && !dragoonStraight;
                var dragoonDualDot = !dragoonStraight && !dragoonBlossom && DragoonOption(XaiverMeleeQuickOption.DualDot) &&
                    near && engaged && Plugin.ObjectTable.OfType<IBattleNpc>().Where(other =>
                        other.GameObjectId != enemy && other.CurrentHp > 0 && other.IsTargetable &&
                        (other.StatusFlags & StatusFlags.InCombat) != 0 &&
                        XaiverTargetSelector.CanContinueAuto(actor, other) && Vector2.Distance(
                            new(actor.Position.X, actor.Position.Z), new(other.Position.X, other.Position.Z)) -
                            Math.Max(0, other.HitboxRadius) <= 3.5f).Take(2).Count() == 1;
                var dragoonArea = area && !dragoonDualDot && !dragoonStraight && !dragoonBlossom;
                ActionChoice ReadyNastrond() => First(Target("Nastrond"),
                    Target("Geirskogul", "Nastrond") is { Name: "Nastrond" } morph ? morph : default);
                var dragoonGcd = ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId) / 1000f;
                var diveSeconds = Remaining(XaiverDragoonPolicy.DiveReady);
                var starcrossSeconds = Remaining(XaiverDragoonPolicy.StarcrossReady);
                var riseSeconds = Remaining(XaiverDragoonPolicy.DragonsFlight);
                var nastrondSeconds = Remaining(XaiverDragoonPolicy.NastrondReady);
                ActionChoice ReadyStarcross() => First(Target("Starcross"),
                    Target("Stardiver", "Starcross") is { Name: "Starcross" } star ? star : default);
                ActionChoice ReadyRise() => First(Target("Rise of the Dragon"),
                    Target("Dragonfire Dive", "Rise of the Dragon") is { Name: "Rise of the Dragon" } rise ? rise : default);
                ActionChoice UrgentProc(ActionChoice star, ActionChoice rise, ActionChoice nastrond, ActionChoice mirage) =>
                    XaiverDragoonPolicy.EarliestExpiringFollowup(dragoonGcd,
                        [star.IsValid ? starcrossSeconds : 0, rise.IsValid ? riseSeconds : 0,
                         nastrond.IsValid ? nastrondSeconds : 0, mirage.IsValid ? diveSeconds : 0]) switch
                    {
                        0 => star, 1 => rise, 2 => nastrond, 3 => mirage, _ => default,
                    };
                var dragoon = Plugin.JobGauges.Get<DRGGauge>();
                var inDragoonBurst = dragoon.LOTDTimer > 0 ||
                    Remaining(XaiverDragoonPolicy.LanceCharge) > 0 ||
                    Remaining(XaiverDragoonPolicy.BattleLitany) > 0;
                if (!near)
                {
                    if (!gcd)
                    {
                        ActionChoice Proc(string name, float seconds) =>
                            XaiverDragoonPolicy.MayUseRangedProc(name, seconds, distance, engaged)
                                ? Target(name) : default;
                        // Consume only observed non-displacing follow-ups; do not initiate long leaps.
                        var rangedStar = XaiverDragoonPolicy.MayUseRangedProc("Starcross", starcrossSeconds, distance, engaged)
                            ? ReadyStarcross() : default;
                        var rangedRise = XaiverDragoonPolicy.MayUseRangedProc("Rise of the Dragon", riseSeconds, distance, engaged)
                            ? ReadyRise() : default;
                        var rangedNastrond = XaiverDragoonPolicy.MayUseRangedProc("Nastrond", nastrondSeconds, distance, engaged)
                            ? ReadyNastrond() : default;
                        var rangedMirage = Proc("Mirage Dive", diveSeconds);
                        var rangedFocus = XaiverDragoonPolicy.MaySpendRangedFocus(actor.Level,
                            dragoon.FirstmindsFocusCount, distance, engaged, inDragoonBurst)
                            ? Target("Wyrmwind Thrust") : default;
                        action = First(UrgentProc(rangedStar, rangedRise, rangedNastrond, rangedMirage),
                            rangedStar, rangedRise, rangedNastrond, rangedMirage, rangedFocus);
                        break;
                    }
                    action = First(
                        dragoonOuterLine && dragoonArea && Prev("Sonic Thrust") ? Target("Coerthan Torment") : default,
                        dragoonOuterLine && dragoonArea && Prev("Doom Spike", "Draconian Fury") ? Target("Sonic Thrust") : default,
                        dragoonOuterLine && dragoonArea ? Target("Doom Spike", "Draconian Fury") : default,
                        DragoonOption(XaiverMeleeQuickOption.Piercing) &&
                        XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged)
                            ? Target("Piercing Talon") : default);
                    if (!action.IsValid) return;
                    break;
                }
                var powerSurge = Math.Max(Remaining(XaiverDragoonPolicy.PowerSurge),
                    Remaining(XaiverDragoonPolicy.LegacyPowerSurge));
                var ownDot = Math.Max(Remaining(XaiverDragoonPolicy.ChaosThrust, onTarget: true),
                    Remaining(XaiverDragoonPolicy.ChaoticSpring, onTarget: true));
                var dotButton = Resolve(m, "Chaos Thrust", ["Chaotic Spring"]);
                var powerRoute = XaiverDragoonPolicy.PreferPowerRoute(powerSurge, ownDot,
                    dotButton.IsValid && Known(dotButton.Name), dragoonGcd);
                if (dragoonBlossom || dragoonDualDot && ownDot <= 0 && dotButton.IsValid && Known(dotButton.Name))
                    powerRoute = true;
                if (dragoonStraight) powerRoute = false;

                ActionChoice DragoonAction(string name, params string[] upgrades)
                {
                    if (gcd) return Target(name, upgrades);
                    var upcoming = Resolve(m, name, upgrades);
                    // A resolved row is not proof of a usable combo at the current synced level.
                    // Ignore only the shared recast while inspecting the next weaponskill.
                    return upcoming.IsValid && Known(upcoming.Name) &&
                        m->GetActionStatus(ActionType.Action, upcoming.Id, enemy, false) == 0
                        ? upcoming : default;
                }
                ActionChoice DragoonFinishMorph(string parent)
                {
                    if (!DragoonOption(XaiverMeleeQuickOption.Drakesbane) || !Known("Drakesbane")) return default;
                    var adjusted = DragoonAction(parent, "Drakesbane");
                    return adjusted.Name == "Drakesbane" ? adjusted : default;
                }

                // Either positional button can prove the exact native finisher, even if Combo.Action
                // still describes a preceding route step. Never infer Drakesbane from level alone.
                var alreadyFinished = lastWeaponskill == "Drakesbane" &&
                    enemy == dragoonLastWeaponskillTarget && now - lastWeaponskillAt is >= 0 and <= 4000;
                var dragoonFinisher = alreadyFinished ? default :
                    First(DragoonFinishMorph("Fang and Claw"), DragoonFinishMorph("Wheeling Thrust"));
                var expectedDrakesbane = !alreadyFinished && DragoonOption(XaiverMeleeQuickOption.Drakesbane) && Enabled("Drakesbane") &&
                    XaiverDragoonPolicy.MayCheckDirectDrakesbane(
                        m->Combo.Timer > 0,
                        Prev("Fang and Claw") && Enabled("Fang and Claw") ||
                            Prev("Wheeling Thrust") && Enabled("Wheeling Thrust"),
                        lastWeaponskill, now - lastWeaponskillAt, enemy == dragoonLastWeaponskillTarget,
                        Prev("Full Thrust","Heavens' Thrust") && Enabled("Fang and Claw"),
                        Prev("Chaos Thrust","Chaotic Spring") && Enabled("Wheeling Thrust"));
                if (expectedDrakesbane && !dragoonFinisher.IsValid)
                {
                    var direct = DragoonAction("Drakesbane");
                    if (direct.Name == "Drakesbane" && (gcd ||
                        m->GetActionStatus(ActionType.Action, direct.Id, enemy, false) == 0))
                        dragoonFinisher = direct;
                }

                var lastDragoonStep = DragoonAcceptedStep(enemy, now);
                var verifiedDragoonName = XaiverManualPositionalPreview.ReadVerifiedDragoonPositional(actor, target,
                    out var verifiedDragoonRow, lastDragoonStep, checkRecast: gcd);
                var verifiedDragoon = verifiedDragoonRow != 0 && verifiedDragoonName is not null &&
                    Plugin.AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(verifiedDragoonRow), verifiedDragoonRow)
                    ? new ActionChoice(verifiedDragoonRow, enemy, verifiedDragoonName) : default;

                // In the native early-queue window, a committed positional must not be
                // replaced by a ready starter merely because its exact morph/native
                // queue readiness is still settling. Let the real GCD re-evaluate.
                if (ordinaryEarly && !verifiedDragoon.IsValid && !dragoonFinisher.IsValid &&
                    XaiverPositionalForecast.DragoonCurrentPositional(actor.Level,
                        Prev("Spiral Blow") ? "Spiral Blow" : Prev("Disembowel") ? "Disembowel" :
                        Prev("Chaos Thrust", "Chaotic Spring") ? "Chaotic Spring" :
                        Prev("Full Thrust", "Heavens' Thrust") ? "Heavens' Thrust" : null,
                        lastDragoonStep) is { } pendingPosition && Enabled(pendingPosition))
                    return;

                // A manually performed Claw/Wheel does not populate our accepted-GCD
                // receipt. The native combo and exact parent morph still prove Drakesbane.
                // This is a reservation only: let the true GCD use the existing dispatch.
                bool NativePendingDrakesbane(string parent)
                {
                    if (!Known(parent) || !rows.TryGetValue(parent, out var parentRow) ||
                        !rows.TryGetValue("Drakesbane", out var finisherRow) || finisherRow != 36952 ||
                        !Plugin.AllowsSkill(parentRow, finisherRow) ||
                        m->GetAdjustedActionId(parentRow) != finisherRow ||
                        !XaiverNativeHostileRange.Allows(finisherRow, enemy) ||
                        m->GetActionStatus(ActionType.Action, finisherRow, enemy, false) != 0)
                        return false;
                    return m->GetAdjustedActionId(parentRow) == finisherRow;
                }
                if (ordinaryEarly && actor.Level >= 64 && expectedDrakesbane &&
                    !verifiedDragoon.IsValid && !dragoonFinisher.IsValid &&
                    (Prev("Fang and Claw") && NativePendingDrakesbane("Fang and Claw") ||
                     Prev("Wheeling Thrust") && NativePendingDrakesbane("Wheeling Thrust")))
                    return;

                // The manual teaching probe must not fall through to a new
                // combo while the current positional or finisher is settling.
                // Live skill selection and weave order are unchanged.
                if (Plugin.IsTeachingProbe && XaiverTeachingForecast.Active && gcd &&
                    !verifiedDragoon.IsValid && !dragoonFinisher.IsValid &&
                    (expectedDrakesbane || XaiverPositionalForecast.DragoonCurrentPositional(actor.Level,
                        Prev("Spiral Blow") ? "Spiral Blow" : Prev("Disembowel") ? "Disembowel" :
                        Prev("Chaos Thrust", "Chaotic Spring") ? "Chaotic Spring" :
                        Prev("Full Thrust", "Heavens' Thrust") ? "Heavens' Thrust" : null,
                        lastDragoonStep) is { } expectedPosition && Enabled(expectedPosition) ||
                        (DragoonOption(XaiverMeleeQuickOption.Drakesbane) && Enabled("Drakesbane") &&
                            Prev("Fang and Claw", "Wheeling Thrust"))))
                    return;

                if (gcd && expectedDrakesbane && !dragoonFinisher.IsValid && !verifiedDragoon.IsValid &&
                    XaiverDragoonPolicy.WithinGcdHandoff(enemy == dragoonLastWeaponskillTarget,
                        now - lastWeaponskillAt, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId)))
                    return;

                var started = Prev("True Thrust", "Raiden Thrust");
                var nextDragoonGcd = First(
                    verifiedDragoon,
                    dragoonFinisher,
                    Prev("Vorpal Thrust", "Lance Barrage") ? DragoonAction("Full Thrust", "Heavens' Thrust") : default,
                    area && Prev("Sonic Thrust") ? DragoonAction("Coerthan Torment") : default,
                    area && Prev("Doom Spike", "Draconian Fury") ? DragoonAction("Sonic Thrust") : default,
                    started && powerRoute ? DragoonAction("Disembowel", "Spiral Blow") : default,
                    started && !dragoonBlossom ? DragoonAction("Vorpal Thrust", "Lance Barrage") : default,
                    started && !powerRoute && !dragoonStraight ? DragoonAction("Disembowel", "Spiral Blow") : default,
                    dragoonArea ? DragoonAction("Doom Spike", "Draconian Fury") : default,
                    DragoonAction(firstName, "Raiden Thrust"));

                if (gcd)
                    action = nextDragoonGcd;
                else
                {
                    var powerSurgeNext = DragoonOption(XaiverMeleeQuickOption.Opener) && powerSurge <= 0 &&
                        nextDragoonGcd.Name is ("Disembowel" or "Spiral Blow" or "Sonic Thrust");
                    string? nextLifeSurgeWeaponskill = nextDragoonGcd.Name;
                    // A predicted AoE must still meet the current three-target footprint before we spend the buff.
                    if (nextLifeSurgeWeaponskill is ("Doom Spike" or "Sonic Thrust" or "Coerthan Torment") &&
                        !WithCurrentFootprint(nextDragoonGcd).IsValid)
                        nextLifeSurgeWeaponskill = null;
                    var mirage = diveSeconds > 0 ? Target("Mirage Dive") : default;
                    var starcross = starcrossSeconds > 0 ? ReadyStarcross() : default;
                    var rise = riseSeconds > 0 ? ReadyRise() : default;
                    var nastrond = nastrondSeconds > 0 ? ReadyNastrond() : default;
                    var focusNext = nextDragoonGcd.Name is "Raiden Thrust" or "Draconian Fury";
                    var focusSpend = XaiverDragoonPolicy.ShouldSpendFocus(dragoon.FirstmindsFocusCount,
                        focusNext, inDragoonBurst, dragoon60 && (Enabled("Lance Charge") || Enabled("Geirskogul")) ||
                        dragoon120 && Enabled("Battle Litany"))
                        ? Target("Wyrmwind Thrust") : default;
                    // Optional alignment affects the every-other-minute setup only: it never holds
                    // follow-ups or a full stack resource, and at most the final small part of a cooldown.
                    var litanyLeft = dragoon120 ? CooldownLeft("Battle Litany") : null;
                    var holdEvenSetup = DragoonOption(XaiverMeleeQuickOption.Align120) && litanyLeft is > 0 and <= 6;
                    // Add only the already selected native low-level Vorpal combo. The original
                    // Disembowel/Full Thrust and all higher-level Life Surge routes remain intact.
                    var lowSurge = default(ActionChoice);
                    if (actor.Level is >= 6 and < 26 && now >= lowDragoonSurgePendingUntil &&
                        nextDragoonGcd.Id == XaiverDragoonLowLifeSurgePolicy.Vorpal &&
                        !lowDragoonSurgeBackoff.IsBlocked(XaiverDragoonLowLifeSurgePolicy.LifeSurge,enemy,now) &&
                        XaiverDragoonLowLifeSurgeNative.CanUse(m,rows,actor.GameObjectId,enemy,actor.Level,
                            nextDragoonGcd.Id,referenceId,area,weavesUsed,now))
                        lowSurge = Around("Life Surge");
                    // Reserve the first fitting weave for ready dives before ordinary proc spending.
                    ActionChoice Leap(string name, XaiverMeleeQuickOption option) =>
                        XaiverDragoonPolicy.CanLeap(noDragoonLeaps, DragoonOption(option),
                            distance, weavesUsed, remaining, shortGcd, weaveLock, name)
                            ? Target(name) : default;
                    // The 60 switch holds fresh Life starters, never a committed Life follow-up.
                    var stardiver = dragoon.LOTDTimer > 0
                        ? Leap("Stardiver", XaiverMeleeQuickOption.Stardiver) : default;
                    var dragonfire = dragoon120 && !powerSurgeNext && !holdEvenSetup
                        ? Leap("Dragonfire Dive", XaiverMeleeQuickOption.Dragonfire) : default;
                    // Respect the existing opt-in alignment and short native cooldown window.
                    // Never hold Jump for a core action that its existing policy would also hold.
                    var jumpAligned = DragoonOption(XaiverMeleeQuickOption.Align120) && !powerSurgeNext &&
                        dragoon120 && !inDragoonBurst;
                    var mayJump = XaiverDragoonPolicy.MayUseJump(Enabled("Mirage Dive"), diveSeconds,
                        jumpAligned, remaining,
                        lance60 && !holdEvenSetup && XaiverMeleeLivePolicy.CanUseDragoonLanceCharge(litanyLeft)
                            ? CooldownLeft("Lance Charge") : null,
                        litanyLeft,
                        geir60 && !holdEvenSetup ? CooldownLeft("Geirskogul") : null);
                    action = First(
                        UrgentProc(starcross, rise, nastrond, mirage),
                        focusNext ? focusSpend : default,
                        // A verified next high-potency weaponskill has a one-GCD deadline.
                        // Do not spend its last weave on an ordinary buff that can wait.
                        (weavesUsed >= 1 || shortGcd || !XaiverWeaveBudget.CanFitTwo(remaining)) &&
                        XaiverDragoonPolicy.MayUseLifeSurge(nextLifeSurgeWeaponskill, actor.Level, Remaining(XaiverDragoonPolicy.LifeSurge) > 0)
                            ? Around("Life Surge") : default,
                        TrueNorthFor(nextDragoonGcd),
                        lance60 && !powerSurgeNext && !holdEvenSetup && XaiverMeleeLivePolicy.CanUseDragoonLanceCharge(litanyLeft)
                            ? Around("Lance Charge") : default,
                        dragoon120 && !powerSurgeNext ? Around("Battle Litany") : default,
                        XaiverDragoonPolicy.MayUseLifeSurge(nextLifeSurgeWeaponskill, actor.Level, Remaining(XaiverDragoonPolicy.LifeSurge) > 0)
                            ? Around("Life Surge") : default,
                        lowSurge,
                        geir60 && !powerSurgeNext && !holdEvenSetup ? Target("Geirskogul") : default,
                        stardiver, dragonfire, nastrond, starcross, rise,
                        focusSpend, mirage,
                        mayJump && DragoonOption(XaiverMeleeQuickOption.HighJump) ? Target("Jump", "High Jump") : default);
                    selectedLowDragoonSurge = lowSurge.Id == XaiverDragoonLowLifeSurgePolicy.LifeSurge &&
                        action.Id == lowSurge.Id;
                }
                break;

            case 30: // Ninja: never guess a mudra or take over a manually started one.
                var ninja = Plugin.JobGauges.Get<NINGauge>();
                ninjaNinkiAtDecision = ninja.Ninki;
                var waitingForNinki = XaiverNinjaNinkiPolicy.GaugePending(ninjaNinkiBefore,
                    ninjaNinkiAtDecision, ninjaNinkiDelta, now, ninjaNinkiPendingUntil);
                if (!waitingForNinki) ninjaNinkiPendingUntil = 0;
                var ninjaQuick = Plugin.MeleeQuickOptions(30);
                bool NinjaOption(XaiverMeleeQuickOption option) => (ninjaQuick & option) != 0;
                var ninja60 = !NinjaOption(XaiverMeleeQuickOption.No60);
                var ninjaKassatsu60=ninja60||Plugin.StandaloneSixtyMember(job,2264,actor.Level);
                var ninjaStrike60=ninja60||Plugin.StandaloneSixtyMember(job,actor.Level>=92?36958u:2258u,actor.Level);
                var ninja120 = !Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst);
                var ninjaSpend = NinjaOption(XaiverMeleeQuickOption.Spend);
                var opener = NinjaOption(XaiverMeleeQuickOption.Opener);
                var teamOpeningDelay = XaiverNinjaBurstPolicy.OpeningDelay(ninjaOpenedAt, now, opener, 5000);
                var strikeOpeningDelay = XaiverNinjaBurstPolicy.OpeningDelay(ninjaOpenedAt, now, opener, 6000);
                var openingOverlap = XaiverNinjaBurstPolicy.OpeningDelay(ninjaOpenedAt, now, opener, 8500);
                ActionChoice NinjaComboFinisher(bool preview)
                {
                    var chooseArmor = Known("Armor Crush") &&
                        XaiverPositional.PreferNinjaArmorCrush(ninja.Kazematoi,
                            EnemyArc());
                    ActionChoice Finisher(string name)
                    {
                        if (!Known(name)) return default;
                        if (!preview) return Target(name);
                        var upcoming = Resolve(m, name, []);
                        return upcoming.IsValid && m->GetActionStatus(ActionType.Action, upcoming.Id, enemy, false) == 0
                            ? upcoming : default;
                    }
                    return First(chooseArmor ? Finisher("Armor Crush") : default, Finisher("Aeolian Edge"),
                        ninja.Kazematoi < 4 ? Finisher("Armor Crush") : default);
                }
                var manualMudra = Remaining(496) > 0 ||
                    rows.TryGetValue("Ninjutsu", out var neutralNinjutsu) &&
                    m->GetAdjustedActionId(neutralNinjutsu) != neutralNinjutsu;
                if (manualMudra)
                {
                    BlockNinjaPosition();
                    return;
                }
                // Per decision only: quest proof is static during a route, but never
                // retain a locked/unlocked result across combat frames or level sync.
                var learnedRoutes = new Dictionary<XaiverMudraRoute, bool>();
                bool RouteLearned(XaiverMudraRoute route)
                {
                    if (!learnedRoutes.TryGetValue(route, out var learned))
                        learnedRoutes[route] = learned = XaiverNinjaMudraQuestNative.RouteLearned(actor.Level, rows, route);
                    return learned;
                }
                bool CanBeginRoute(XaiverMudraRoute route)
                {
                    var second = XaiverMeleeLivePolicy.MudraSecond(route);
                    var third = XaiverMeleeLivePolicy.MudraThird(route);
                    var result = XaiverMeleeLivePolicy.MudraResult(route);
                    return Enabled("Ninjutsu") && Enabled(XaiverMeleeLivePolicy.MudraStarter(route)) &&
                        (second is null || Enabled(second)) &&
                        (third is null || Enabled(third)) &&
                        Enabled(result) && rows.TryGetValue(result, out var resultRow) &&
                        XaiverOffensiveAoeGuard.CandidateAllowed(resultRow) && RouteLearned(route) &&
                        (mudraRangeRejectedTarget != enemy || mudraRangeRejectedRow != resultRow ||
                         XaiverNativeHostileRange.Allows(resultRow, enemy));
                }
                var standardRoute = !Known("Chi") ? XaiverMudraRoute.Fuma : area ? XaiverMudraRoute.Katon : XaiverMudraRoute.Raiton;
                var paidRoute = CanBeginRoute(standardRoute) ? standardRoute :
                    CanBeginRoute(XaiverMudraRoute.Raiton) ? XaiverMudraRoute.Raiton : XaiverMudraRoute.Fuma;
                var kassatsuRoute = XaiverNinjaBurstPolicy.PoweredRoute(area, actor.Level, CanBeginRoute);
                rows.TryGetValue("Ten", out var tenRow);
                var adjustedTen = tenRow != 0 ? m->GetAdjustedActionId(tenRow) : 0;
                var charges = Known("Ten") && XaiverMeleeLivePolicy.IsVerifiedMudraId("Ten", adjustedTen)
                    ? Math.Clamp((int)m->GetCurrentCharges(adjustedTen), 0, 2) : 0;
                float? NextMudraRefill()
                {
                    if (charges != 1) return null;
                    var sharedGcdGroup = m->GetRecastGroup((int)ActionType.Action, referenceId);
                    var chargeSeconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, adjustedTen) / 1000f;
                    if (chargeSeconds is < 19.5f or > 20.5f) chargeSeconds = 20;
                    float? ReadChargeGroup(int group)
                    {
                        if (group < 0 || group == sharedGcdGroup) return null;
                        var timer = m->GetRecastGroupDetail(group);
                        return timer != null && timer->IsActive
                            ? XaiverNinjaBurstPolicy.MudraRefillSeconds(timer->Total, timer->Elapsed, chargeSeconds) : null;
                    }
                    return ReadChargeGroup(m->GetRecastGroup((int)ActionType.Action, adjustedTen)) ??
                        ReadChargeGroup(m->GetAdditionalRecastGroup(ActionType.Action, adjustedTen)) ??
                        ReadChargeGroup(m->GetRecastGroup((int)ActionType.Action, tenRow)) ??
                        ReadChargeGroup(m->GetAdditionalRecastGroup(ActionType.Action, tenRow));
                }
                var ninjaGcd = ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId) / 1000f;
                var mudraCapEnabled = NinjaOption(XaiverMeleeQuickOption.NoOvercap) && CanBeginRoute(paidRoute);
                var mudraRefill = mudraCapEnabled ? NextMudraRefill() : null;
                var mudraPressure = mudraCapEnabled &&
                    XaiverNinjaBurstPolicy.HasMudraChargePressure(charges, mudraRefill, gcd ? 0 : remaining, ninjaGcd);
                var kassatsuSeconds = Remaining(497);
                bool kassatsuActive = kassatsuSeconds > 0;
                if (!kassatsuActive) kassatsuSpendPendingUntil = 0;
                var awaitingKassatsuConsumption = kassatsuActive && now < kassatsuSpendPendingUntil;
                if (kassatsuActive) kassatsuPendingUntil = 0;
                var kassatsuPending = now < kassatsuPendingUntil;
                bool kassatsuRouteEnabled = kassatsuRoute.HasValue;
                var kassatsuCanAutoStart = ninjaKassatsu60 && kassatsuRouteEnabled && Enabled("Kassatsu");
                var shadowWalker = Remaining(3848);
                if (suitonBurstTarget != 0)
                {
                    if (!XaiverNinjaBurstPolicy.KeepsSuitonPin(suitonBurstTarget, enemy, shadowWalker,
                            awaitingSuitonStatus, now >= suitonBurstUntil))
                        ClearSuitonBurst();
                    else if (awaitingSuitonStatus && shadowWalker > 0)
                    {
                        suitonBurstUntil = now + (long)(shadowWalker * 1000);
                        awaitingSuitonStatus = false;
                    }
                    if (!awaitingSuitonStatus && shadowWalker > 0)
                        suitonBurstTarget = enemy; // Confirmed Shadow Walker belongs to the player, not the old enemy.
                }
                bool shadowForTarget = shadowWalker > 0 && (suitonBurstTarget == 0 || suitonBurstTarget == enemy);
                var waitingForStrikeEffect = now < ninjaStrikePendingUntil && ninjaStrikePendingTarget == enemy;
                var trick = ninjaStrike60 ? Resolve(m, "Trick Attack", ["Kunai's Bane"]) : default;
                bool trickRecastActive = trick.IsValid && m->IsRecastTimerActive(ActionType.Action, trick.Id);
                float? trickLeft = trickRecastActive
                    ? m->GetRecastTime(ActionType.Action, trick.Id) - m->GetRecastTimeElapsed(ActionType.Action, trick.Id)
                    : null;
                var shadowRoute = area && CanBeginRoute(XaiverMudraRoute.Huton)
                    ? XaiverMudraRoute.Huton : XaiverMudraRoute.Suiton;
                bool canAlignStrike = NinjaOption(XaiverMeleeQuickOption.Suiton) &&
                    trick.IsValid && CanBeginRoute(shadowRoute);
                var allowInitialSetup = lastWeaponskillId != 0 || trickRecastActive ||
                    NinjaOption(XaiverMeleeQuickOption.Opener);
                bool setupSuiton = canAlignStrike && allowInitialSetup && suitonBurstTarget == 0 && (XaiverMeleeLivePolicy.CanBeginSuiton(
                    CanBeginRoute(shadowRoute), trick.IsValid, shadowWalker > 0, kassatsuActive,
                    trickRecastActive, trickLeft) || mudraPressure && canAlignStrike && shadowWalker <= 0 &&
                    !kassatsuActive && !kassatsuPending && trickRecastActive && trickLeft is > 0 and <= 15);
                var ninjaBurst = Math.Max(Remaining(XaiverNinjaTenChiJin.TrickStatus, onTarget: true),
                    Remaining(XaiverNinjaTenChiJin.KunaiStatus, onTarget: true));
                var freeShadowSetup = canAlignStrike && XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(
                    kassatsuSeconds, shadowWalker, ninjaBurst, trickRecastActive ? trickLeft : 0);
                var holdForStrikeEffect = ninjaBurst <= 0 && kassatsuSeconds > 3 &&
                    (waitingForStrikeEffect || openingOverlap && canAlignStrike && shadowForTarget && !trickRecastActive);
                var usePoweredMudra = !awaitingKassatsuConsumption && !holdForStrikeEffect && (freeShadowSetup ||
                    kassatsuRouteEnabled && XaiverNinjaBurstPolicy.ShouldSpendKassatsu(
                        kassatsuSeconds, ninjaBurst, trick.IsValid && shadowForTarget && near,
                        trickRecastActive ? trickLeft : 0, ninjaGcd));
                var kassatsu = XaiverNinjaBurstPolicy.CanStartKassatsu(weave, kassatsuCanAutoStart,
                        kassatsuActive, kassatsuPending) && distance <= XaiverNinjaTenChiJin.MaxTargetDistance
                    ? Around("Kassatsu") : default;
                var holdTcjForKassatsu = XaiverNinjaTenChiJin.HoldForKassatsu(
                    kassatsuCanAutoStart, kassatsu.IsValid, kassatsuPending, kassatsuActive, CooldownLeft("Kassatsu"));
                var useTcjArea = area && distance <= XaiverNinjaTenChiJin.DotonDistance &&
                    Remaining(XaiverNinjaTenChiJin.DotonStatus) <= 0 && CanTenChiJinRoute(true);
                selectedTcjArea = useTcjArea;
                var openingElapsed = ninjaOpenedAt < 0 ? -1 : now - ninjaOpenedAt;
                var tcjOpeningPriority = XaiverNinjaTenChiJin.PrioritizeOpening(opener, openingElapsed, ninjaBurst);
                var tcjAlign = canAlignStrike || trick.IsValid && shadowForTarget;
                var allowTcjFallback = XaiverNinjaTenChiJin.AllowUnalignedAfterOpeningDelay(
                    opener, openingElapsed, trickLeft, setupSuiton || shadowForTarget || waitingForStrikeEffect);
                var yieldTcjForStrike = XaiverNinjaTenChiJin.ShouldYieldToStrike(!area, near,
                    trick.IsValid && (shadowForTarget || canAlignStrike), trickRecastActive, trickLeft,
                    shadowForTarget ? shadowWalker : 0,
                    canAlignStrike && !awaitingSuitonStatus &&
                    (charges > 0 && (setupSuiton || allowInitialSetup && suitonBurstTarget == 0 &&
                        !kassatsuActive && !kassatsuPending) || freeShadowSetup && !awaitingKassatsuConsumption),
                    waitingForStrikeEffect);
                var startTcj = weave && !yieldTcjForStrike && !holdTcjForKassatsu && (!setupSuiton || tcjOpeningPriority) && ninja120 &&
                    XaiverNinjaBurstPolicy.PreferBurstOverMudraCap(mudraPressure, ninjaBurst,
                        shadowForTarget, trickRecastActive ? trickLeft : 0) &&
                    !(waitingForStrikeEffect && ninjaBurst <= 0) &&
                    !(canAlignStrike && shadowForTarget && !trickRecastActive) &&
                    (useTcjArea || CanTenChiJinRoute(false)) &&
                    XaiverNinjaTenChiJin.CanStart(actor.Level, manualMudra, kassatsuActive, area,
                        tcjAlign && !allowTcjFallback && !tcjOpeningPriority,
                        distance, ninjaBurst, trickLeft)
                    ? Around("Ten Chi Jin") : default;
                var tenriSeconds = Remaining(XaiverNinjaTenChiJin.FinishStatus);
                var finishTcj = weave && distance <= XaiverNinjaTenChiJin.MaxTargetDistance &&
                    tenriSeconds > 0
                    ? Target("Ten Chi Jin","Tenri Jindo") : default;
                if (finishTcj.Name != "Tenri Jindo") finishTcj = default;
                if (!near && (!gcd || distance > XaiverNinjaTenChiJin.MaxTargetDistance))
                {
                    action = First(XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(tenriSeconds, baseCycle)
                        ? finishTcj : default, kassatsu, finishTcj, startTcj);
                    break;
                }
                if (gcd)
                {
                    var phantomSeconds = Remaining(2723);
                    var nextTwoMinute = CooldownLeft("Dokumori") ?? CooldownLeft("Mug");
                    var holdPhantom = ninja120 && !ninjaSpend && NinjaOption(XaiverMeleeQuickOption.Align120) &&
                        nextTwoMinute is > 0 and <= 8 && phantomSeconds > nextTwoMinute.Value + ninjaGcd;
                    var raiju = near ? Target("Fleeting Raiju") : default;
                    var phantom = ninjaPhantomOpening.Ready && !holdPhantom && phantomSeconds > 0 ? Target("Phantom Kamaitachi") : default;
                    var raijuStacks = 0;
                    foreach (var status in actor.StatusList)
                        if (status.StatusId == 2690 && status.SourceId == source && status.RemainingTime > 0)
                            raijuStacks = status.Param;
                    var route = usePoweredMudra ? (freeShadowSetup ? shadowRoute : kassatsuRoute.GetValueOrDefault()) :
                        setupSuiton ? shadowRoute : paidRoute;
                    bool powered = usePoweredMudra;
                    if (raiju.IsValid && XaiverNinjaBurstPolicy.ShouldUseRaijuBeforeMudra(
                            route, raijuStacks, Remaining(2690), ninjaGcd))
                        action = raiju;
                    var starter = XaiverMeleeLivePolicy.MudraStarter(route);
                    var input = MudraInput(starter);
                    var jutsu = Resolve(m, "Ninjutsu", []);
                    bool holdMudraForStrike = XaiverNinjaBurstPolicy.KeepsImminentStrike(
                        XaiverMeleeLivePolicy.HoldNinjaMudraForStrike(trick.IsValid,
                            suitonBurstTarget == 0 || suitonBurstTarget == enemy, shadowWalker, trickRecastActive),
                        mudraPressure, shadowWalker) ||
                        openingOverlap && canAlignStrike && shadowForTarget && !trickRecastActive &&
                        !(strikeOpeningDelay && !powered && !setupSuiton &&
                          XaiverNinjaBurstPolicy.CanRelieveOpeningMudraCap(mudraPressure, openingElapsed,
                              charges, mudraRefill, shadowWalker, route));
                    var holdPlainMudraForKassatsu = kassatsuPending || awaitingKassatsuConsumption;
                    var mudraAdmitted = !action.IsValid && now >= mudraRetryAfter && (!holdMudraForStrike || powered) &&
                        !holdPlainMudraForKassatsu && (!kassatsuActive || powered) &&
                        CanBeginRoute(route) && jutsu.IsValid && input.IsValid &&
                        XaiverNinjaBurstPolicy.CanSpendMudra(charges, canAlignStrike && !ninjaSpend, setupSuiton, powered, ninjaBurst, mudraPressure) &&
                        m->GetActionStatus(ActionType.Action, input.Id, Self, false) == 0;
                    // Mudra is intentionally excluded from the ordinary speculative queue.
                    // A legal planned first sign must get its true-ready frame instead of
                    // falling through to a queued combo that repeatedly consumes that frame.
                    if (ordinaryEarly && mudraAdmitted) return;
                    if (mudraAdmitted && Submit(m, input, XaiverNinjaBurstPolicy.AfterInputMilliseconds))
                    {
                        BlockNinjaPosition();
                        mudraRoute = route;
                        mudraPowered = powered;
                        mudra = route == XaiverMudraRoute.Fuma ? XaiverMudraProgress.AwaitingSingle : XaiverMudraProgress.AwaitingFirst;
                        mudraStart = now;
                        mudraTarget = enemy;
                        return;
                    }
                    // Finish real procs and continue the combo when preferred mudra is unavailable.
                    if (!action.IsValid)
                        action = First(phantomSeconds is > 0 && phantomSeconds <= ninjaGcd + .2f ? phantom : default,
                            raiju, phantom);
                    if (!action.IsValid && (near || outerArea))
                        action = area && Known("Death Blossom")
                            ? Prev("Death Blossom") && Known("Hakke Mujinsatsu") ? Around("Hakke Mujinsatsu") : Around("Death Blossom")
                            : Prev("Gust Slash") && Known("Aeolian Edge")
                                ? NinjaComboFinisher(preview: false)
                                : Prev("Spinning Edge") && Known("Gust Slash") ? Target("Gust Slash") : Target(firstName);
                    // No sequence was accepted above. Holding a prospective strike or
                    // Kassatsu route must not idle a ready, explicitly enabled ranged GCD.
                    // Actual active Mudra/TCJ already returned; receipt and native range checks stay intact.
                    if (!action.IsValid && XaiverNinjaBurstPolicy.CanUseRangedFallback(
                        NinjaOption(XaiverMeleeQuickOption.Ranged), manualMudra, holdPlainMudraForKassatsu,
                        distance, near, gcd, rangedEngaged))
                        action = Target("Throwing Dagger");
                }
                else
                {
                    var canSpendNinki = !waitingForNinki && XaiverNinjaNinkiPolicy.CanSpend(ninja.Ninki);
                    var bunshin = canSpendNinki && !teamOpeningDelay && NinjaOption(XaiverMeleeQuickOption.Bunshin)
                        ? Around("Bunshin") : default;
                    var ninkiDamage = canSpendNinki
                        ? First(area ? WithCurrentFootprint(Target("Hellfrog Medium","Deathfrog Medium")) : default,
                            Target("Bhavacakra","Zesho Meppo")) : default;
                    var enhancedDamage = ninkiDamage.Name is "Zesho Meppo" or "Deathfrog Medium";
                    var ninkiSpend = enhancedDamage ? ninkiDamage : First(bunshin, ninkiDamage);
                    var teamRemaining = Math.Max(Remaining(XaiverNinjaNinkiPolicy.DokumoriStatus, onTarget: true),
                        Remaining(XaiverNinjaNinkiPolicy.MugStatus, onTarget: true));
                    var teamRecast = ninja120 ? CooldownLeft("Dokumori") ?? CooldownLeft("Mug") : null;
                    var bunshinCooldown = NinjaOption(XaiverMeleeQuickOption.Bunshin) && Enabled("Bunshin") &&
                        XaiverNinjaMudraQuestNative.BunshinLearned(actor.Level, rows) &&
                        m->GetAdjustedActionId(16493) == 16493 && m->IsRecastTimerActive(ActionType.Action, 16493)
                        ? XaiverNinjaNinkiPolicy.BunshinCooldown(m->GetRecastTime(ActionType.Action, 16493),
                            m->GetRecastTimeElapsed(ActionType.Action, 16493)) : null;
                    var reserveBunshin = XaiverNinjaNinkiPolicy.IsBunshinImminent(bunshinCooldown.HasValue,
                        bunshinCooldown, remaining, ninjaGcd);
                    var spendInBurst = XaiverNinjaNinkiPolicy.ShouldSpendDamage(ninja.Ninki, teamRemaining,
                        ninjaBurst, teamRecast, openingOverlap, ninjaSpend, reserveBunshin) ? ninkiDamage : default;
                    var endingBurst = XaiverNinjaNinkiPolicy.EndsBeforeAnotherWeave(teamRemaining, ninjaBurst, ninjaGcd);
                    var trickReady = !strikeOpeningDelay && !waitingForStrikeEffect &&
                        XaiverMeleeLivePolicy.CanFinishSuitonBurst(trick.IsValid,
                        suitonBurstTarget == 0 || suitonBurstTarget == enemy, shadowWalker > 0)
                        ? Target("Trick Attack","Kunai's Bane") : default;
                    var mugReady = ninja120 && !teamOpeningDelay && !waitingForNinki && now >= ninjaTeamPendingUntil
                        ? Target("Mug","Dokumori") : default;
                    var roomForMug = XaiverMeleeLivePolicy.CanGainNinkiFromMug(ninja.Ninki);
                    var teamBeforeStrike = trickReady.IsValid &&
                        XaiverNinjaBurstPolicy.HoldOpeningStrikeForTeam(openingOverlap, mugReady.IsValid,
                            roomForMug, ninkiSpend.IsValid, shadowWalker);
                    var waitingForTeam = now < ninjaTeamPendingUntil && openingOverlap && shadowWalker > 3;
                    var dokumori = roomForMug ? mugReady : default;
                    var spendBeforeMug = !roomForMug && mugReady.IsValid && ninkiSpend.IsValid;
                    bool canLead = trickReady.IsValid && dokumori.IsValid &&
                        XaiverMeleeLivePolicy.CanLeadNinjaBurstWithDokumori(ninja.Ninki, shadowWalker,
                            weavesUsed, remaining, shortGcd);
                    var meisuiReady = ninja120 && !waitingForNinki && !waitingForStrikeEffect && !kassatsuActive && !kassatsuPending &&
                        XaiverNinjaTenChiJin.MeisuiShadowWindow(shadowWalker, trick.IsValid, trickLeft)
                        ? Around("Meisui") : default;
                    var roomForMeisui = XaiverNinjaNinkiPolicy.HasRoom(ninja.Ninki, XaiverNinjaNinkiPolicy.MeisuiGain);
                    var meisui = roomForMeisui ? meisuiReady : default;
                    var spendBeforeMeisui = meisuiReady.IsValid && !roomForMeisui ? ninkiSpend : default;
                    var ninjaComboNext = !area && Prev("Gust Slash") && !kassatsuActive && !kassatsuPending &&
                        !setupSuiton && !mudraPressure && ninjaBurst <= 1.5f && Remaining(2690) <= 0 && Remaining(2723) <= 0
                        ? NinjaComboFinisher(preview: true) : default;
                    // A verified Lv84+ combo finisher gains 15 Ninki. An owned
                    // Bunshin shadow adds 5; the normal 15-point reserve misses the 85 boundary.
                    var shadowComboAtRisk = false;
                    if (ninkiDamage.IsValid && actor.Level >= 84 && ninja.Ninki is > 80 and <= 85 &&
                        charges == 0 && !usePoweredMudra && !kassatsu.IsValid && !startTcj.IsValid &&
                        ninjaComboNext.Id is 2255 or 3563 &&
                        XaiverNativeHostileRange.Allows(ninjaComboNext.Id, enemy) &&
                        m->GetActionStatus(ActionType.Action, ninjaComboNext.Id, enemy, false) == 0)
                    {
                        foreach (var status in actor.StatusList)
                            if (status.StatusId == 1954 && status.SourceId == source && status.Param is >= 1 and <= 5 &&
                                float.IsFinite(status.RemainingTime) && status.RemainingTime > remaining + .5f)
                            {
                                shadowComboAtRisk = true;
                                break;
                            }
                    }
                    // The pre-upgrade Trick Attack is a rear ability. Only prep it if both weaves fit.
                    var northForTrick = trickReady.Name == "Trick Attack" && !canLead && weavesUsed == 0 &&
                        XaiverWeaveBudget.CanFitTwo(remaining) ? TrueNorthFor(trickReady, beforeAbility: true) : default;
                    var strikeNow = !waitingForTeam && !teamBeforeStrike ? trickReady : default;
                    var openingTeam = teamBeforeStrike ? First(dokumori, ninkiSpend) : default;
                    var steerForRearTrick = XaiverNinjaBurstPolicy.IsRearTrickPositional(
                        strikeNow.Id, actor.Level, shadowForTarget, strikeNow.Target == enemy) &&
                        !kassatsu.IsValid && !canLead && !(finishTcj.IsValid &&
                            XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(tenriSeconds, baseCycle));
                    if (steerForRearTrick)
                    {
                        PreviewPosition(strikeNow);
                        // Only wait while there is still enough measured weave time to resume Trick Attack.
                        // A ready weaponskill never waits for this ability's movement.
                        if (!Plugin.IsTeachingProbe && now >= trueNorthPendingUntil &&
                            XaiverNinjaBurstPolicy.MayWaitForRearTrick(remaining, shadowWalker) &&
                            Plugin.ShouldWaitForBossModPosition(job, target, XaiverPositionalNeed.Rear,
                                EnemyArc(), lastWeaponskillAt, now))
                            return;
                    }
                    var ninjaComboNorth = steerForRearTrick ? default : TrueNorthFor(ninjaComboNext);
                    // The 60s damage weave follows confirmed vulnerability whenever practical, not
                    // just the opener. A missing/disabled setup must fall back without holding a GCD.
                    var dream = Target("Assassinate","Dream Within a Dream");
                    if (dream.IsValid && ninjaDreamReadySince < 0)
                        ninjaDreamReadySince = now;
                    else if (!dream.IsValid && (CooldownLeft("Dream Within a Dream") ?? CooldownLeft("Assassinate")) is > 2)
                        ninjaDreamReadySince = -1; // A manually used Dream also starts a new cycle.
                    var strikeExpected = XaiverNinjaBurstPolicy.DreamStrikeExpected(
                        waitingForStrikeEffect, trick.IsValid && near, trickRecastActive ? trickLeft : 0, ninjaGcd,
                        shadowForTarget,
                        canAlignStrike && awaitingSuitonStatus && suitonBurstTarget == enemy,
                        setupSuiton && charges > 0, usePoweredMudra && freeShadowSetup);
                    var teamExpected = ninja120 &&
                        (now < ninjaTeamPendingUntil && ninjaTeamPendingTarget == enemy ||
                         (roomForMug || ninkiSpend.IsValid) && (mugReady.IsValid ||
                          XaiverNinjaBurstPolicy.DreamPartnerImminent(teamRecast, ninjaGcd)));
                    var dreamTiming = dream.IsValid ? XaiverNinjaBurstPolicy.DreamWeave(ninjaBurst, teamRemaining,
                        strikeExpected, teamExpected, now - ninjaDreamReadySince, openingOverlap, ninjaGcd)
                        : XaiverNinjaBurstPolicy.DreamTiming.Hold;
                    var dreamBurst = dreamTiming == XaiverNinjaBurstPolicy.DreamTiming.Burst ? dream : default;
                    var dreamFiller = dreamTiming == XaiverNinjaBurstPolicy.DreamTiming.Filler ? dream : default;
                    action = First(XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave(tenriSeconds, baseCycle) ? finishTcj : default,
                        kassatsu, openingTeam,
                        canLead ? dokumori : default, strikeNow.IsValid ? northForTrick : default, strikeNow, dreamBurst,
                        tcjOpeningPriority && shadowForTarget ? First(spendBeforeMeisui, meisui) : default,
                        tcjOpeningPriority ? startTcj : default,
                        ninjaComboNorth, shadowComboAtRisk ? ninkiDamage : default, spendBeforeMeisui, meisui,
                        spendBeforeMug ? ninkiSpend : dokumori, endingBurst ? spendInBurst : default, finishTcj,
                        dreamFiller, startTcj, enhancedDamage && (teamRemaining > 0 || ninjaBurst > 0) ? spendInBurst : default,
                        bunshin, teamRemaining > 0 || ninjaBurst > 0 ? spendInBurst : default, spendInBurst);
                }
                break;

            case 34: // Samurai: keep Sen progression and only request named Iaijutsu results.
                var sam = Plugin.JobGauges.Get<SAMGauge>();
                var samQuick = Plugin.SamuraiQuickOptions;
                var samuraiHoldBurst = Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst);
                var samComboLeft = m->Combo.Timer;
                var samStarter = Prev("Hakaze", "Gyofu");
                var samComboInProgress = XaiverSamuraiQuickPolicy.NativeComboInProgress(samComboLeft,
                    (samStarter && (Known("Jinpu") || Known("Shifu") || Known("Yukikaze"))) ||
                    (Prev("Jinpu") && Known("Gekko")) || (Prev("Shifu") && Known("Kasha")) ||
                    (Prev("Fuga", "Fuko") && (Known("Mangetsu") || Known("Oka"))));
                var canUseMeikyo = XaiverMeleeLivePolicy.CanUseSamuraiMeikyo(meikyoActive, samComboInProgress);
                if (!Plugin.IsTeachingProbe)
                    samuraiOpeningGcds.Observe(m->LastHandledActionSequence, now);
                var zanshinAfterOpenerGcds = samuraiOpeningGcds.Allows(samuraiOpenedAt >= 0);
                var kaeshiForm = Resolve(m, "Tsubame-gaeshi",
                    ["Kaeshi: Setsugekka","Tendo Kaeshi Setsugekka","Kaeshi: Goken","Tendo Kaeshi Goken"]);
                var kaeshiShape = XaiverMeleeFinisherTargets.ForKaeshi(kaeshiForm.Name);
                var ogiForm = Resolve(m, "Ogi Namikiri", ["Kaeshi: Namikiri"]);
                var ogiRepeatForm = ogiForm.Name == "Kaeshi: Namikiri";
                bool RepeatEnabled(string root, string name) => Enabled(root) && Enabled(name);
                var repeatWindows = XaiverSamuraiQuickPolicy.ReadEnabledRepeatWindows(
                    row => Remaining(row), action => RepeatEnabled("Tsubame-gaeshi", action));
                var compatibleRepeatStatus = repeatWindows.Any;
                var observedFollowUp = XaiverSamuraiQuickPolicy.FollowUp(lastWeaponskill);
                var enabledObservedFollowUp = observedFollowUp is not null &&
                    RepeatEnabled(observedFollowUp == "Kaeshi: Namikiri" ? "Ogi Namikiri" : "Tsubame-gaeshi", observedFollowUp);
                var pendingRepeat = XaiverSamuraiQuickPolicy.ProtectRepeat(
                    ogiRepeatForm || kaeshiShape != XaiverMeleeFinisherTarget.None,
                    compatibleRepeatStatus, enabledObservedFollowUp, now - lastWeaponskillAt);
                if (!pendingRepeat) samuraiRepeatWaitAt = -1;
                if (!near && !(gcd && outerArea))
                {
                    if (!Plugin.IsTeachingProbe) samuraiOpening.Abort();
                    if (pendingRepeat || meikyoActive ||
                        !XaiverMeleeUptime.MayUseRangedOpportunity(job, distance, near, gcd, rangedEngaged))
                        return;
                    // Before Mangetsu unlocks, Fuga is a complete low-level group route.
                    var outerFuga = !XaiverVisibleRangedEngagement.Active && XaiverSamuraiQuickPolicy.CanUseOuterFuga(actor.Level, area, distance)
                        ? WithCurrentFootprint(Target("Fuga")) : default;
                    // At range we cannot dump Kenki on melee spenders. Overflow must not idle the GCD.
                    action = First(outerFuga, XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged) ? Target("Enpi") : default);
                    break;
                }
                if (!near && !Plugin.IsTeachingProbe) samuraiOpening.Abort();
                var fugetsu = Remaining(1298);
                var fuka = Remaining(1299);
                float? maintainedFugetsu = Enabled("Jinpu") || (Enabled("Meikyo Shisui") && Enabled("Gekko")) ||
                    (area && Enabled("Mangetsu")) ? fugetsu : null;
                float? maintainedFuka = Enabled("Shifu") || (Enabled("Meikyo Shisui") && Enabled("Kasha")) ||
                    (area && Enabled("Oka")) ? fuka : null;
                var samGcd = ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId) / 1000f;
                var conserve = XaiverSamuraiConserveObservation.Read(target,
                    Enabled("Iaijutsu") && Enabled("Higanbana"),
                    !samuraiHoldBurst && Enabled("Ikishoten"));
                var openingTendo = conserve.AllowFixedOpener && XaiverSamuraiQuickPolicy.InTendoOpener(actor.Level, area,
                    samuraiOpenedAt, now, Enabled("Meikyo Shisui") && Enabled("Iaijutsu") &&
                    Enabled("Tendo Setsugekka") && RepeatEnabled("Tsubame-gaeshi", "Tendo Kaeshi Setsugekka"));
                if (openingTendo && meikyoActive && !Plugin.IsTeachingProbe)
                    samuraiOpeningMeikyoObserved = true;
                var samSen = (sam.HasGetsu ? 1 : 0) + (sam.HasKa ? 1 : 0) + (sam.HasSetsu ? 1 : 0);
                var singleSen = XaiverSamuraiQuickPolicy.HasSingleSen(sam.HasSetsu, sam.HasGetsu, sam.HasKa);
                // Never use Gyoten outside this user-specified route.
                bool OpenerStepEnabled(XaiverSamuraiOpeningSequence.Step step) =>
                    Enabled(step.Slot) && Enabled(step.Action);
                if (near && !Plugin.IsTraining && Plugin.Condition[ConditionFlag.InCombat] && samuraiOpening.Observe(
                    openingTendo && !samuraiHoldBurst &&
                    !samQuick.Has(XaiverSamuraiQuickOption.No120),
                    meikyoActive, lastWeaponskillId == 0 && samSen == 0, enemy,
                    m->LastHandledActionSequence, now, OpenerStepEnabled) && samuraiOpening.Next is { } openingStep)
                {
                    var openerCandidate = (openingStep.Action != "Meikyo Shisui" || canUseMeikyo) &&
                        (openingStep.Action != "Zanshin" || zanshinAfterOpenerGcds) &&
                        (openingStep.Action != "Higanbana" || singleSen) &&
                        (!openingStep.Meikyo || meikyoActive) &&
                        (!openingStep.Combo || Prev("Hakaze", "Gyofu"))
                        ? Ready(m, openingStep.Self ? Self : enemy, openingStep.Slot,
                            openingStep.Action == openingStep.Slot ? [] : [openingStep.Action])
                        : default;
                    var exactReady = openerCandidate.IsValid && openerCandidate.Name == openingStep.Action;
                    switch (samuraiOpening.Select(gcd, exactReady))
                    {
                        case XaiverSamuraiOpeningSequence.Decision.Suppress:
                            if (gcd) PreviewPosition(default, blocked: true);
                            return;
                        case XaiverSamuraiOpeningSequence.Decision.Select:
                            if (gcd && samuraiOpening.OpeningSetup)
                            {
                                var sequenceBeforePrep = m->LastUsedActionSequence;
                                if (Submit(m, openerCandidate, XaiverActionCadence.AcceptedScanMilliseconds))
                                {
                                    samuraiOpening.Submit(openerCandidate.Name, false, sequenceBeforePrep,
                                        m->LastUsedActionSequence, now);
                                    return;
                                }
                                // If the first buff cannot be applied, let the normal starter proceed.
                                samuraiOpening.Abort();
                                break;
                            }
                            action = openerCandidate;
                            break;
                    }
                    if (action.IsValid) break;
                }
                var higanbanaLeft = Remaining(1228, true);
                var higanbanaPending = samuraiHiganbanaTarget == enemy && now < samuraiHiganbanaPendingUntil &&
                    higanbanaLeft <= XaiverSamuraiQuickPolicy.HiganbanaRefreshWindow(samGcd);
                if (conserve.SkipHiganbana && !Plugin.IsTeachingProbe && !higanbanaPending &&
                    higanbanaLeft <= XaiverSamuraiQuickPolicy.HiganbanaRefreshWindow(samGcd))
                    XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NoCandidate, 7489,
                        detail: "已驗證普通副本王生命值不超過 8%，不續彼岸花或專為它備雪閃；正常連段照常。");
                var nativeComboFinisher = !area && (Prev("Jinpu") && Enabled("Gekko") ||
                                                   Prev("Shifu") && Enabled("Kasha"));
                var comboExpiring = XaiverSamuraiQuickPolicy.BasicComboNeedsCurrentGcd(samComboLeft, samGcd, samComboInProgress);
                var prepareHiganbanaSen = !conserve.SkipHiganbana &&
                    XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(pendingRepeat, area,
                    Enabled("Iaijutsu") && Enabled("Higanbana") && !higanbanaPending &&
                    (Enabled("Yukikaze") || meikyoActive && (Enabled("Gekko") || Enabled("Kasha"))),
                    samSen, higanbanaLeft, samGcd) &&
                    (maintainedFugetsu is null || maintainedFugetsu > 2 * samGcd + 2f) &&
                    (maintainedFuka is null || maintainedFuka > 2 * samGcd + 2f);
                var samAoeFinisher = XaiverMeleeLivePolicy.SamuraiAoeFinisher(fugetsu, fuka, sam.HasGetsu, sam.HasKa);
                // The same native candidates determine both the imminent movement goal and the actual GCD.
                ActionChoice SelectSamuraiGcd(bool preview, out bool waitingOnRepeat)
                {
                    waitingOnRepeat = false;
                    ActionChoice planned = default;
                    ActionChoice Checked(ulong on, string name, params string[] upgrades)
                    {
                        if (!preview) return Ready(m, on, name, upgrades);
                        var candidate = Resolve(m, name, upgrades);
                        return candidate.IsValid && m->GetActionStatus(ActionType.Action, candidate.Id, on, false) == 0
                            ? candidate with { Target = on } : default;
                    }
                    ActionChoice To(string name, params string[] upgrades) => Checked(enemy, name, upgrades);
                    ActionChoice Centered(string name, params string[] upgrades) => Checked(Self, name, upgrades);
                    ActionChoice SamAoeFinisher() => First(Centered(samAoeFinisher),
                        Centered(samAoeFinisher == "Oka" ? "Mangetsu" : "Oka"));
                    ActionChoice SamuraiSingleMeikyo()
                    {
                        foreach (var finisher in XaiverSamuraiQuickPolicy.MeikyoFinisherOrder(actor.Level, sam.HasGetsu,
                            sam.HasKa, sam.HasSetsu, fugetsu, fuka, EnemyArc()))
                            if (To(finisher) is { IsValid: true } ready) return ready;
                        return default;
                    }
                    var ogi = To("Ogi Namikiri","Kaeshi: Namikiri");
                    var sen = samSen;
                    var repeat = default(ActionChoice);
                    if (kaeshiForm.IsValid && kaeshiShape != XaiverMeleeFinisherTarget.None)
                    {
                        var on = kaeshiShape == XaiverMeleeFinisherTarget.Self ? Self : enemy;
                        if (m->GetActionStatus(ActionType.Action, kaeshiForm.Id, on, !preview) == 0)
                            repeat = kaeshiForm with { Target = on };
                    }
                    var ogiRepeat = ogi.Name == "Kaeshi: Namikiri" ? ogi : default;
                    var grantsNewSen = Prev("Jinpu") ? !sam.HasGetsu : !sam.HasKa;
                    var repeatSeconds = repeatWindows.ForAction(kaeshiForm.Name);
                    if (!ogiRepeatForm && repeat.IsValid &&
                        XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo(samQuick, comboExpiring, grantsNewSen, repeatSeconds, samGcd))
                        planned = Prev("Jinpu") ? To("Gekko") : To("Kasha");
                    if (!planned.IsValid)
                        planned = samQuick.Has(XaiverSamuraiQuickOption.ImmediateRepeat)
                            ? First(ogiRepeat, repeat) : First(repeat, ogiRepeat);

                    if (pendingRepeat && !planned.IsValid)
                    {
                        // Native action morph/readiness may arrive after the status or the last GCD.
                        // A read-only positional preview never starts or advances the live grace period.
                        if (!preview && samuraiRepeatWaitAt < 0) samuraiRepeatWaitAt = now;
                        if (samuraiRepeatWaitAt < 0 ||
                            now - samuraiRepeatWaitAt < XaiverSamuraiQuickPolicy.RepeatMorphGraceMilliseconds)
                        {
                            waitingOnRepeat = true;
                            return default;
                        }
                    }
                    if (!planned.IsValid && XaiverSamuraiQuickPolicy.CanBuffer(samQuick, area, pendingRepeat,
                            grantsNewSen && nativeComboFinisher, samComboLeft, Remaining(2959), samGcd))
                        planned = Prev("Jinpu") ? To("Gekko") : To("Kasha");
                    if (!planned.IsValid && comboExpiring)
                    {
                        if (Prev("Jinpu")) planned = To("Gekko");
                        else if (Prev("Shifu")) planned = To("Kasha");
                        else if (area && Prev("Fuga", "Fuko")) planned = SamAoeFinisher();
                        else if (samStarter && prepareHiganbanaSen)
                            planned = meikyoActive ? SamuraiSingleMeikyo() : To("Yukikaze");
                        if (!planned.IsValid && samStarter)
                            planned = First(fugetsu == 0 ? To("Jinpu") : default,
                                fuka == 0 ? To("Shifu") : default, !sam.HasGetsu ? To("Jinpu") : default,
                                !sam.HasKa ? To("Shifu") : default, !sam.HasSetsu ? To("Yukikaze") : default,
                                To("Jinpu"), To("Shifu"), To("Yukikaze"));
                    }
                    if (!planned.IsValid && !higanbanaPending && !conserve.SkipHiganbana &&
                        XaiverSamuraiQuickPolicy.CanRefreshHiganbana(pendingRepeat, comboExpiring,
                            singleSen, area, higanbanaLeft, maintainedFugetsu, maintainedFuka, samGcd))
                    {
                        var flower = To("Iaijutsu","Higanbana");
                        if (flower.Name == "Higanbana") planned = flower;
                    }

                    var startOgi = !pendingRepeat && ogi.Name == "Ogi Namikiri" &&
                        XaiverMeleeLivePolicy.CanStartSamuraiOgi(Remaining(2959), maintainedFugetsu, maintainedFuka)
                        ? ogi : default;
                    var preferAoeIaijutsu = XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(
                        area, sen, startOgi.IsValid, Remaining(2959), samGcd);
                    var holdOpeningOgi = XaiverSamuraiQuickPolicy.HoldOpeningOgi(openingTendo,
                        samuraiOpeningTendoPairs, !conserve.SkipHiganbana && Enabled("Iaijutsu") && Enabled("Higanbana") &&
                        !higanbanaPending && higanbanaLeft <= XaiverSamuraiQuickPolicy.HiganbanaRefreshWindow(samGcd),
                        Remaining(2959), samGcd);
                    if (!planned.IsValid && !preferAoeIaijutsu && !holdOpeningOgi) planned = startOgi;
                    if (!planned.IsValid && !pendingRepeat && (sen == 3 || (area && sen == 2)))
                    {
                        var iaijutsu = Resolve(m, "Iaijutsu",
                            ["Midare Setsugekka", "Tendo Setsugekka", "Tenka Goken", "Tendo Goken"]);
                        var shape = XaiverMeleeFinisherTargets.ForIaijutsu(iaijutsu.Name, sen, area);
                        if (iaijutsu.IsValid && shape != XaiverMeleeFinisherTarget.None)
                        {
                            var on = shape == XaiverMeleeFinisherTarget.Self ? Self : enemy;
                            // A teaching lookahead may waive only the observed shared GCD.
                            // Exact native morph, target, action switches and all non-recast checks are enforced.
                            if (preview ? m->GetActionStatus(ActionType.Action, iaijutsu.Id, on, false) == 0 :
                                XaiverTeachingForecast.Ready(m, iaijutsu.Id, on) ||
                                m->GetActionStatus(ActionType.Action, iaijutsu.Id, on) == 0)
                                planned = iaijutsu with { Target = on };
                        }
                    }
                    if (!planned.IsValid && !holdOpeningOgi) planned = startOgi;
                    if (!planned.IsValid && meikyoActive)
                        planned = First(area ? SamAoeFinisher() : default, SamuraiSingleMeikyo());
                    if (!planned.IsValid && prepareHiganbanaSen && !meikyoActive && !area)
                    {
                        if (samStarter) planned = To("Yukikaze");
                        else if (!samComboInProgress) planned = To(firstName, "Gyofu");
                    }
                    if (!planned.IsValid && area && Known("Fuga"))
                        planned = Prev("Fuga","Fuko") && (Known("Mangetsu") || Known("Oka"))
                            ? SamAoeFinisher()
                            : First(To("Fuga"), Centered("Fuga","Fuko"));
                    if (!planned.IsValid)
                    {
                        if (Prev("Jinpu") && Known("Gekko")) planned = To("Gekko");
                        else if (Prev("Shifu") && Known("Kasha")) planned = To("Kasha");
                        else if (Prev("Hakaze","Gyofu"))
                            planned = First(fugetsu == 0 ? To("Jinpu") : default, fuka == 0 ? To("Shifu") : default,
                                !sam.HasGetsu ? To("Jinpu") : default,
                                !sam.HasKa ? To("Shifu") : default, !sam.HasSetsu ? To("Yukikaze") : default, To("Jinpu"));
                        else planned = To(firstName,"Gyofu");
                    }
                    return planned;
                }
                if (gcd)
                {
                    if (ordinaryEarly)
                    {
                        // Reserve the same job-priority GCD if it is native-admissible
                        // except for the shared recast, but not eligible for ordinary
                        // speculative queueing. Otherwise a ready basic combo would
                        // prequeue every cycle and starve Iaijutsu / follow-ups.
                        var handoff = SelectSamuraiGcd(preview: true, out var handoffWaiting);
                        if (XaiverSamuraiQuickPolicy.ReserveSpecialGcdHandoff(handoff.Name,
                            handoffWaiting, handoff.IsValid &&
                            XaiverOrdinaryGcdQueue.Ready(m, handoff.Id, handoff.Target)))
                        {
                            PreviewPosition(default, blocked: true);
                            return;
                        }
                    }
                    action = SelectSamuraiGcd(preview: false, out var waitingOnRepeat);
                    if (waitingOnRepeat)
                    {
                        PreviewPosition(default, blocked: true);
                        return;
                    }
                    if (!action.IsValid && !pendingRepeat && !meikyoActive &&
                        XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged))
                        action = Target("Enpi");
                }
                else
                {
                    var previewPosition = Plugin.WantsPositionalForecast(job);
                    var blockedPosition = false;
                    var shoha = Target("Shoha");
                    var fullMeditation = sam.MeditationStacks == 3 && shoha.Id == 16487;
                    var samNext = previewPosition || Plugin.UseTrueNorthForPositionals || fullMeditation
                        ? SelectSamuraiGcd(preview: true, out blockedPosition) : default;
                    if (previewPosition) PreviewPosition(samNext, blocked: blockedPosition);
                    // Shoha's native availability and observed full gauge establish cap.
                    // Only the exact legal next Iaijutsu/Ogi adds Meditation; Kaeshi does not.
                    var meditationAtRisk = fullMeditation && !blockedPosition &&
                        XaiverSamuraiQuickPolicy.GainsMeditation(samNext.Id, samNext.Name) && Known(samNext.Name!) &&
                        XaiverOffensiveAoeGuard.CandidateAllowed(samNext.Id) &&
                        XaiverNativeHostileRange.Allows(samNext.Id, samNext.Target) &&
                        m->GetActionStatus(ActionType.Action, samNext.Id, samNext.Target, false) == 0;
                    var zanshin = zanshinAfterOpenerGcds && sam.Kenki >= 50 ? Target("Zanshin") : default;
                    var zanshinSeconds = Remaining(3855);
                    var zanshinExpiring = zanshinSeconds > 0 && zanshinSeconds <= baseCycle + .4f;
                    var no120 = samuraiHoldBurst;
                    var reserveZanshin = Enabled("Zanshin") && Remaining(3855) > 0;
                    var canSpendKenki = XaiverMeleeLivePolicy.CanSpendSamuraiFillerKenki(sam.Kenki, reserveZanshin);
                    var kenkiFiller = First(
                        area && canSpendKenki ? Around("Hissatsu: Kyuten") : default,
                        XaiverMeleeLivePolicy.CanSpendSamuraiShinten(sam.Kenki, reserveZanshin)
                            ? Target("Hissatsu: Shinten") : default);
                    var kenkiBurst = canSpendKenki ? First(
                        area ? WithCurrentFootprint(Target("Hissatsu: Guren")) : default, Target("Hissatsu: Senei")) : default;
                    var ikishotenAllowed = !no120 && Enabled("Ikishoten") && !conserve.HoldIkishoten;
                    if (conserve.HoldIkishoten && !Plugin.IsTeachingProbe)
                        XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, 16482,
                            detail: "已驗證普通副本王生命值不超過 4%，保留新的意氣衝天；現有爆發與資源技能照常。");
                    var ikishotenNative = ikishotenAllowed ? Around("Ikishoten") : default;
                    var ikishoten = sam.Kenki <= 50 ? ikishotenNative : default;
                    var freeKenkiSpace = sam.Kenki > 50 ? First(kenkiFiller, kenkiBurst) : default;
                    var holdShoha = !meditationAtRisk && XaiverSamuraiQuickPolicy.ShouldHoldShoha(samQuick, ikishotenAllowed,
                        ikishotenNative.IsValid, ikishotenAllowed ? CooldownLeft("Ikishoten") : null,
                        sam.Kenki <= 50 || freeKenkiSpace.IsValid);
                    var prepareIkishoten = holdShoha && ikishotenNative.IsValid ? freeKenkiSpace : default;
                    var dumpKenki = samQuick.Has(XaiverSamuraiQuickOption.SpendResources) && sam.Kenki >= 85;
                    var meikyo = canUseMeikyo && !prepareHiganbanaSen ? Around("Meikyo Shisui") : default;
                    if (openingTendo && samuraiOpeningMeikyoObserved && samuraiOpeningTendoPairs == 0)
                        meikyo = default;
                    var openerMeikyo = openingTendo && !pendingRepeat &&
                        (samuraiOpeningTendoPairs == 0 && !samuraiOpeningMeikyoObserved ||
                         samuraiOpeningTendoPairs == 1 && lastWeaponskill == "Tendo Kaeshi Setsugekka")
                        ? meikyo : default;
                    action = First(openerMeikyo, zanshinExpiring ? zanshin : default, TrueNorthFor(samNext),
                        meditationAtRisk ? shoha : default, zanshin,
                        prepareIkishoten, dumpKenki ? kenkiFiller : default, ikishoten,
                        holdShoha ? default : shoha,
                        meikyo,
                        kenkiBurst,
                        kenkiFiller);
                }
                break;

            case 39: // Reaper: follow true native transformations and retain pending GCD finishers.
                var reaper = reaperGauge!;
                var reaperQuick = Plugin.MeleeQuickOptions(job);
                var reaperNo120 = Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst);
                var reaperSpend = reaperQuick.Has(XaiverMeleeQuickOption.Spend);
                var reaperUseSoulBuilder = reaperQuick.Has(XaiverMeleeQuickOption.SoulSlice);
                var reaperUseGluttony = reaperQuick.Has(XaiverMeleeQuickOption.Gluttony)||Plugin.StandaloneSixtyMember(job,24393,actor.Level);
                var reaperMaintainDesign = reaperQuick.Has(XaiverMeleeQuickOption.Dot);
                var design = Remaining(XaiverReaperPolicy.DeathsDesign, true);
                // This refresh serves the selected target's own mark. Other enemies
                // meeting the pack threshold cannot stand in for that target.
                var whorlCanRefresh = area && Enabled("Whorl of Death") &&
                    rows.TryGetValue("Whorl of Death", out var whorlRow) &&
                    XaiverReaperPolicy.WhorlCoversSelected(distance + Math.Max(0, target.HitboxRadius),
                        XaiverOffensiveAoeGuard.CandidateAllowed(whorlRow));
                var designCanRefresh = reaperMaintainDesign && (Enabled("Shadow of Death") || whorlCanRefresh);
                var soulReaver = Remaining(XaiverReaperPolicy.SoulReaver) > 0;
                var enshroudSeconds = Math.Max(reaper.EnshroudedTimeRemaining / 1000f, Remaining(XaiverReaperPolicy.Enshrouded));
                var enshrouded = reaperInShroud;
                var idealHost = Remaining(XaiverReaperPolicy.IdealHost);
                var occulta = Remaining(XaiverReaperPolicy.PerfectioOcculta) > 0;
                var parata = Remaining(XaiverReaperPolicy.PerfectioParata);
                var sacrifice = Remaining(XaiverReaperPolicy.ImmortalSacrifice) > 0;
                var bloodsown = Remaining(XaiverReaperPolicy.BloodsownCircle) > 0;
                ActionChoice Morph(string root, string expected)
                {
                    var candidate = Target(root, expected);
                    return candidate.Name == expected ? candidate : default;
                }
                bool ReaperFamilyEnabled(string root, string alternative) =>
                    Enabled(root) && Enabled(alternative);
                bool ReaperConeAllowed(string name) => area && rows.TryGetValue(name, out var row) &&
                    XaiverOffensiveAoeGuard.CandidateAllowed(row);
                bool ExactExecutionerMorph(string root, string expected) =>
                    ReaperFamilyEnabled(root, expected) &&
                    m->GetAdjustedActionId(rows[root]) == rows[expected];
                var executioner = XaiverReaperPolicy.HasExecutioner(actor.Level,
                    Remaining(XaiverReaperPolicy.Executioner) > 0,
                    !enshrouded && actor.Level >= 96 &&
                    (ExactExecutionerMorph("Gibbet", "Executioner's Gibbet") ||
                     ExactExecutionerMorph("Gallows", "Executioner's Gallows") ||
                     (area && ExactExecutionerMorph("Guillotine", "Executioner's Guillotine"))));
                var waitingForExecutioner = XaiverReaperPolicy.WaitForExecutioner(actor.Level, executioner, now,
                    reaperExecutionerPendingUntil);
                var hasSoulFinisher = soulReaver || executioner;
                bool BuilderChargePressure()
                {
                    if (!reaperUseSoulBuilder || hasSoulFinisher || waitingForExecutioner || enshrouded) return false;
                    bool Observe(string name)
                    {
                        if (!Enabled(name) || !rows.TryGetValue(name, out var id) ||
                            m->GetAdjustedActionId(id) != id) return false;
                        var aim = XaiverOffensiveAoeGuard.ResolveTarget(id, enemy);
                        if (!XaiverOffensiveAoeGuard.CandidateAllowed(id) || !XaiverNativeHostileRange.Allows(id, aim)) return false;
                        var charges = (int)m->GetCurrentCharges(id);
                        var max = (int)ActionManager.GetMaxCharges(id, actor.Level);
                        if (max != 2 || charges is < 1 or > 2) return false;
                        if (charges == max) return true;
                        var shared = m->GetRecastGroup((int)ActionType.Action, referenceId);
                        float? Refill(int group)
                        {
                            if (group < 0 || group == shared) return null;
                            var timer = m->GetRecastGroupDetail(group);
                            return timer != null && timer->IsActive
                                ? XaiverReaperPolicy.BuilderRefillSeconds(timer->Total, timer->Elapsed) : null;
                        }
                        return XaiverReaperPolicy.BuilderChargeAtRisk(charges, max,
                            Refill(m->GetRecastGroup((int)ActionType.Action, id)) ??
                            Refill(m->GetAdditionalRecastGroup(ActionType.Action, id)),
                            ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId) / 1000f);
                    }
                    return (area && Observe("Soul Scythe")) || (near && Observe("Soul Slice"));
                }
                var builderPressure = BuilderChargePressure();
                ActionChoice ReaperSoulFinisher(bool preview)
                {
                    ActionChoice Exact(string root, string expected)
                    {
                        var candidate = preview ? Resolve(m, root, [expected]) : Morph(root, expected);
                        return candidate.Name == expected ? WithCurrentFootprint(candidate) : default;
                    }

                    var gibbet = executioner ? "Executioner's Gibbet" : "Gibbet";
                    var gallows = executioner ? "Executioner's Gallows" : "Gallows";
                    var guillotine = executioner ? "Executioner's Guillotine" : "Guillotine";
                    // Guillotine and Executioner's Guillotine are 8y cone GCDs.
                    // Only this already-committed follow-up may use the existing
                    // exact native cone route beyond the 3y melee threshold.
                    var aoe = area && (near || XaiverReaperPolicy.MayTryCommittedOuterCone(distance,rangedEngaged))
                        ? Exact("Guillotine", guillotine) : default;
                    if (aoe.IsValid) return aoe;
                    if (!near && (preview || !XaiverReaperPolicy.MayTryCommittedMeleeEdge(distance, actor.HitboxRadius, rangedEngaged))) return default;
                    var lane = XaiverReaperPolicy.EnhancedLane(
                        Remaining(XaiverReaperPolicy.EnhancedGibbet) > 0, ReaperFamilyEnabled("Gibbet", gibbet),
                        Remaining(XaiverReaperPolicy.EnhancedGallows) > 0, ReaperFamilyEnabled("Gallows", gallows));
                    if (lane == 1) return Exact("Gibbet", gibbet);
                    if (lane == 2) return Exact("Gallows", gallows);
                    var flank = Exact("Gibbet", gibbet);
                    var rear = Exact("Gallows", gallows);
                    return First(EnemyArc() == XaiverEnemyArc.Rear ? rear : default, flank, rear);
                }
                var perfectioEnabled = ReaperFamilyEnabled("Communio", "Perfectio");
                var pendingPerfectio = XaiverReaperPolicy.HasPendingPerfectio(perfectioEnabled, parata, now,
                    reaperPerfectioPendingUntil);
                var pendingOcculta = perfectioEnabled && occulta;
                // Some replacements are natively ready before the hotbar parent reports its
                // morph. Exact PvE row, level, parent preference, phase and live readiness still gate them.
                ActionChoice ShroudReplacement(string root, string expected)
                {
                    var adjusted = WithCurrentFootprint(Morph(root, expected));
                    if (adjusted.IsValid) return adjusted;
                    if (!Known(expected) || !rows.TryGetValue(root, out var parent) ||
                        !rows.TryGetValue(expected, out var exact) || !Plugin.AllowsSkill(parent, exact) ||
                        m->GetAdjustedActionId(exact) != exact ||
                        !XaiverOffensiveAoeGuard.CandidateAllowed(exact)) return default;
                    var aim = XaiverOffensiveAoeGuard.ResolveTarget(exact, enemy);
                    return m->GetActionStatus(ActionType.Action, exact, aim) == 0
                        ? new(exact, aim, expected) : default;
                }
                bool canVoidScythe = ReaperConeAllowed("Lemure's Scythe") && distance <= XaiverReaperPolicy.GrimConeRange &&
                    ReaperFamilyEnabled("Grim Swathe", "Lemure's Scythe");
                bool canVoidSlice = near && ReaperFamilyEnabled("Blood Stalk", "Lemure's Slice");
                var owesVoid = (canVoidSlice || canVoidScythe) && XaiverReaperPolicy.OwesVoidSpender(reaper.LemureShroud, reaper.VoidShroud,
                    reaperSpentAtStack, reaperReapedAtStack);
                ActionChoice ShroudVoidSpender() => owesVoid && reaper.VoidShroud >= 2
                    ? First(canVoidScythe ? ShroudReplacement("Grim Swathe", "Lemure's Scythe") : default,
                        canVoidSlice ? ShroudReplacement("Blood Stalk", "Lemure's Slice") : default)
                    : default;
                ActionChoice ShroudSacrificium()
                {
                    if (reaperSacrificiumAccepted || distance > XaiverReaperPolicy.ShroudFinisherRange) return default;
                    // The adjusted Gluttony row is authoritative if the status list is a frame late.
                    var adjusted = Morph("Gluttony", "Sacrificium");
                    if (adjusted.IsValid) return adjusted;
                    return Remaining(XaiverReaperPolicy.Oblatio) > 0
                        ? ShroudReplacement("Gluttony", "Sacrificium") : default;
                }
                // Death's Design cannot be refreshed inside this committed phase.
                // A new valid target's missing personal mark must not hold the self party buff.
                ActionChoice ShroudArcaneCircle() => !reaperNo120 && enshrouded &&
                    XaiverPveTarget.CanDamage(target) && Remaining(XaiverReaperPolicy.ArcaneCircle) <= 0
                        ? Around("Arcane Circle") : default;

                if (gcd)
                {
                    var refresh = near && designCanRefresh
                        ? First(whorlCanRefresh ? Around("Whorl of Death") : default, Target("Shadow of Death"))
                        : default;
                    if (enshrouded)
                    {
                        // A buff can appear a frame before the native gauge; don't start a non-shroud GCD.
                        if (reaper.LemureShroud == 0) return;
                        if (waitingForShroudStack) return;
                        var communio = reaper.LemureShroud == 1 ? Target("Communio") : default;
                        var communioReady = communio.IsValid && (reaperMovement.CommunioStationary(now) ||
                            ActionManager.GetAdjustedCastTime(ActionType.Action, communio.Id) == 0);
                        // The next planned GCD gets the slot once ready; do not poll for a late oGCD.
                        if (reaper.LemureShroud == 1)
                        {
                            if (communioReady)
                            {
                                action = communio;
                                reaperCommunioGrantsPerfectio = pendingOcculta;
                                break;
                            }
                            if (XaiverReaperPolicy.PreserveLastLemure(Enabled("Communio"), enshroudSeconds)) return;
                        }
                        // Death's Design is prepared before Enshroud. A stale/absent debuff
                        // during an active shroud must not displace a ready transformed GCD.
                        var grim = area && distance <= XaiverReaperPolicy.GrimConeRange
                            ? ShroudReplacement("Guillotine", "Grim Reaping") : default;
                        if (grim.IsValid) { action = grim; break; }
                        if (!near) return;
                        var lane = XaiverReaperPolicy.ReapingLane(
                            Remaining(XaiverReaperPolicy.EnhancedVoidReaping) > 0, ReaperFamilyEnabled("Gibbet", "Void Reaping"),
                            Remaining(XaiverReaperPolicy.EnhancedCrossReaping) > 0, ReaperFamilyEnabled("Gallows", "Cross Reaping"),
                            recentWeaponskill ? lastWeaponskill : null, reaperReapedAtStack, reaper.LemureShroud);
                        action = lane switch
                        {
                            1 => ShroudReplacement("Gibbet", "Void Reaping"),
                            2 => ShroudReplacement("Gallows", "Cross Reaping"),
                            _ => First(ShroudReplacement("Gallows", "Cross Reaping"), ShroudReplacement("Gibbet", "Void Reaping")),
                        };
                        if (!action.IsValid) return;
                        break;
                    }

                    if (waitingForExecutioner && !hasSoulFinisher) return;
                    if (hasSoulFinisher)
                    {
                        var gibbet = executioner ? "Executioner's Gibbet" : "Gibbet";
                        var gallows = executioner ? "Executioner's Gallows" : "Gallows";
                        var guillotine = executioner ? "Executioner's Guillotine" : "Guillotine";
                        action = ReaperSoulFinisher(preview: false);
                        if (action.IsValid) break;
                        // If a committed button is temporarily unavailable wait for the native gate,
                        // but do not halt the whole rotation for 30 seconds when every route is disabled.
                        if (ReaperFamilyEnabled("Gibbet", gibbet) || ReaperFamilyEnabled("Gallows", gallows) ||
                            (ReaperConeAllowed(guillotine) && ReaperFamilyEnabled("Guillotine", guillotine))) return;
                    }

                    var perfectio = !hasSoulFinisher && pendingPerfectio ? Morph("Communio", "Perfectio") : default;
                    var harvest = !hasSoulFinisher && distance <= 15 &&
                        XaiverReaperPolicy.MayHarvest(sacrifice, bloodsown, idealHost > 0, pendingOcculta, pendingPerfectio)
                        ? Target("Plentiful Harvest") : default;
                    var preferPerfectio = XaiverReaperPolicy.IsExpiring(parata) ||
                        Remaining(XaiverReaperPolicy.ArcaneCircle) > 0;
                    var designRefresh = design < (reaper.Shroud >= 50 || idealHost > 0
                        ? XaiverMeleeLivePolicy.ReaperDesignFloorSeconds : 6f) ? refresh : default;
                    // Perfectio's verified transformed row is not a normal speculative
                    // player-action row. Do not queue an ordinary GCD over a legal pending
                    // follow-up; wait only when it would win the existing priority.
                    if (ordinaryEarly && !hasSoulFinisher && pendingPerfectio && !perfectio.IsValid &&
                        (preferPerfectio || !designRefresh.IsValid))
                    {
                        var exact = Resolve(m, "Communio", ["Perfectio"]);
                        if (exact.Id == 36973 && exact.Name == "Perfectio" &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(exact.Id))
                        {
                            var aim = XaiverOffensiveAoeGuard.ResolveTarget(exact.Id, enemy);
                            if (XaiverNativeHostileRange.Allows(exact.Id, aim) &&
                                m->GetActionStatus(ActionType.Action, exact.Id, aim, false) == 0)
                                return;
                        }
                    }
                    action = First(preferPerfectio ? perfectio : default, designRefresh, perfectio, harvest);
                    ActionChoice OrdinaryReaperCombo() => area && Known("Spinning Scythe")
                        ? Prev("Spinning Scythe") && Known("Nightmare Scythe") ? Around("Nightmare Scythe") : Around("Spinning Scythe")
                        : Prev("Waxing Slice") && Known("Infernal Slice") ? Target("Infernal Slice") :
                          Prev("Slice") && Known("Waxing Slice") ? Target("Waxing Slice") : Target(firstName);
                    if (!action.IsValid && (near || outerArea) && reaperUseSoulBuilder && reaper.Soul <= 50)
                    {
                        var scythe = Area("Soul Scythe");
                        var slice = near ? Target("Soul Slice") : default;
                        // The shared ordinary prequeue declines active specific recasts.
                        // Soul Slice/Scythe share a real two-charge pool after Lv78, so
                        // an active refill can coexist with a legal remaining charge.
                        // Reserve only this exact higher-priority, native-admissible GCD;
                        // never widen the shared queue gate or reserve after rejection.
                        bool ReadyChargedBuilder(string name, uint exactRow, ulong on)
                        {
                            if (!ordinaryEarly || actor.Level < 78 || !Enabled(name)) return false;
                            var exact = Resolve(m, name, []);
                            if (exact.Id != exactRow || exact.Name != name ||
                                !XaiverOffensiveAoeGuard.CandidateAllowed(exactRow)) return false;
                            var aim = XaiverOffensiveAoeGuard.ResolveTarget(exactRow, on);
                            if (!XaiverNativeHostileRange.Allows(exactRow, aim) ||
                                rejectedActions.IsBlocked(exactRow, aim, now) ||
                                m->GetActionStatus(ActionType.Action, exactRow, aim, false) != 0 ||
                                ActionManager.GetMaxCharges(exactRow, actor.Level) != 2 ||
                                m->GetCurrentCharges(exactRow) is < 1 or > 2) return false;
                            var shared = m->GetRecastGroup((int)ActionType.Action, referenceId);
                            var primary = m->GetRecastGroup((int)ActionType.Action, exactRow);
                            var additional = m->GetAdditionalRecastGroup(ActionType.Action, exactRow);
                            var specific = primary == shared ? additional : additional == shared ? primary : -1;
                            if (shared < 0 || specific < 0 || specific == shared) return false;
                            var timer = m->GetRecastGroupDetail(specific);
                            return timer != null && timer->IsActive;
                        }
                        if (!scythe.IsValid && area && ReadyChargedBuilder("Soul Scythe", 24381, Self)) return;
                        if (!scythe.IsValid && !slice.IsValid && near && ReadyChargedBuilder("Soul Slice", 24380, enemy)) return;
                        action = First(scythe, slice);
                        if (action.Id == 24380 && !area && near && !hasSoulFinisher && !waitingForExecutioner &&
                            !pendingPerfectio && !pendingOcculta && !enshrouded &&
                            !Plugin.IsTraining && !Plugin.IsTeachingProbe && rejectedActions.IsBlocked(action.Id, action.Target, now) &&
                            OrdinaryReaperCombo() is { IsValid: true } alternative &&
                            XaiverOptionalHostileGcdRetry.ShouldYield(m, rejectedActions, action.Id, action.Target,
                                alternative.Id, alternative.Target, now, reaper.Soul, 10, protectedSequence: false))
                            action = alternative;
                    }
                    if (!action.IsValid && (near || outerArea))
                        action = OrdinaryReaperCombo();
                    if (!action.IsValid && !pendingPerfectio && !pendingOcculta &&
                        XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged))
                    {
                        var useMoon = reaperQuick.Has(XaiverMeleeQuickOption.HarvestMoon);
                        var moon = useMoon ? Morph("Soulsow", "Harvest Moon") : default;
                        // The exact instant Soulsow replacement cannot enter the ordinary
                        // speculative queue. Preserve it over Harpe only when natively legal.
                        if (ordinaryEarly && useMoon && !moon.IsValid &&
                            Known("Soulsow") && Known("Harvest Moon") &&
                            XaiverMeleeUptime.MayUseHarvestMoon(true, hasSoulFinisher || enshrouded, reaper.Soul))
                        {
                            var exact = Resolve(m, "Soulsow", ["Harvest Moon"]);
                            if (exact.Id == 24388 && exact.Name == "Harvest Moon" &&
                                XaiverOffensiveAoeGuard.CandidateAllowed(exact.Id))
                            {
                                var aim = XaiverOffensiveAoeGuard.ResolveTarget(exact.Id, enemy);
                                if (XaiverNativeHostileRange.Allows(exact.Id, aim) &&
                                    m->GetActionStatus(ActionType.Action, exact.Id, aim, false) == 0)
                                    return;
                            }
                        }
                        if (XaiverMeleeUptime.MayUseHarvestMoon(moon.IsValid, hasSoulFinisher || enshrouded, reaper.Soul))
                            action = moon;
                        else if (reaperQuick.Has(XaiverMeleeQuickOption.Hook) && !hasSoulFinisher && !enshrouded)
                        {
                            var harpe = Target("Harpe");
                            if (harpe.IsValid && XaiverReaperMovementObservation.MayCastHarpe(
                                ActionManager.GetAdjustedCastTime(ActionType.Action, harpe.Id),
                                reaperQuick.Has(XaiverMeleeQuickOption.Ranged), reaperStationary))
                                action = harpe;
                        }
                    }
                }
                else
                {
                    if (enshrouded)
                    {
                        if (reaper.LemureShroud == 0 || waitingForShroudStack) return;
                        if (reaperVoidWaitStack != reaper.LemureShroud)
                        {
                            reaperVoidWaitStack = reaper.LemureShroud;
                            reaperVoidWaitAt = now;
                        }
                        var voidSpender = ShroudVoidSpender();
                        var arcaneCircle = ShroudArcaneCircle();
                        var sacrificium = ShroudSacrificium();
                        var holdSacrificium = !reaperNo120 && reaper.LemureShroud == 5 &&
                            CooldownLeft("Arcane Circle") is > 0 and <= 2.5f;
                        var reserveVoid = XaiverReaperPolicy.WaitForVoidRefresh(owesVoid,
                            enshroudSeconds, now - reaperVoidWaitAt);
                        action = XaiverReaperPolicy.ShroudWeave(reaper.LemureShroud, voidSpender.IsValid,
                            reserveVoid, arcaneCircle.IsValid, sacrificium.IsValid, holdSacrificium) switch
                        {
                            XaiverReaperWeave.Void => voidSpender,
                            XaiverReaperWeave.Arcane => arcaneCircle,
                            XaiverReaperWeave.Sacrificium => sacrificium,
                            _ => default,
                        };
                        break; // No ordinary Soul or utility ability may take a shroud slot.
                    }
                    if (!near) break;
                    bool HasBuilderCharge(string name) => Enabled(name) && rows.TryGetValue(name, out var id) &&
                        m->GetCurrentCharges(id) > 0;
                    bool openerBuilder = XaiverReaperPolicy.ObservedOpeningBuilder(reaperOpenedAt, now, lastWeaponskill);
                    var arcane = !reaperNo120 && XaiverMeleeLivePolicy.CanUseReaperArcaneCircle(design, designCanRefresh, openerBuilder,
                        reaper.Soul, reaperUseSoulBuilder && (HasBuilderCharge("Soul Slice") || (area && HasBuilderCharge("Soul Scythe"))))
                        ? Around("Arcane Circle") : default;
                    var holdForHarvest = XaiverReaperPolicy.HoldForHarvest(Enabled("Plentiful Harvest") && !pendingOcculta && !pendingPerfectio,
                        sacrifice, bloodsown, idealHost > 0);
                    var canReap = ReaperFamilyEnabled("Gibbet", "Void Reaping") || ReaperFamilyEnabled("Gallows", "Cross Reaping") ||
                        (ReaperConeAllowed("Grim Reaping") && ReaperFamilyEnabled("Guillotine", "Grim Reaping"));
                    var canStartSoul = XaiverReaperPolicy.CanStartSoulSpender(actor.Level,
                        Enabled("Gibbet") || Enabled("Gallows") || (ReaperConeAllowed("Guillotine") && Enabled("Guillotine")));
                    var canStartGluttony = actor.Level < 96 ? canStartSoul :
                        ReaperFamilyEnabled("Gibbet", "Executioner's Gibbet") || ReaperFamilyEnabled("Gallows", "Executioner's Gallows") ||
                        (ReaperConeAllowed("Executioner's Guillotine") && ReaperFamilyEnabled("Guillotine", "Executioner's Guillotine"));
                    var canEnshroud = reaperQuick.Has(XaiverMeleeQuickOption.Enshroud) && canReap && Enabled("Enshroud");
                    var gluttonyFits = XaiverReaperPolicy.HasShroudHeadroomForSoul(actor.Level, reaper.Shroud, canEnshroud, gluttony: true);
                    var canGluttony = reaperUseGluttony && canStartGluttony && gluttonyFits && Enabled("Gluttony");
                    var soulFiller = reaperQuick.Has(XaiverMeleeQuickOption.ReaperFiller) && canStartSoul &&
                        XaiverReaperPolicy.HasShroudHeadroomForSoul(actor.Level, reaper.Shroud, canEnshroud, gluttony: false) &&
                        XaiverMeleeLivePolicy.CanSpendReaperFillerSoul(reaper.Soul,
                            CooldownLeft("Gluttony"), !reaperSpend && canGluttony, builderPressure && reaper.Soul > 50)
                        ? First(area ? WithCurrentFootprint(Target("Grim Swathe")) : default,
                            Target("Blood Stalk", "Unveiled Gibbet", "Unveiled Gallows")) : default;
                    var upcomingSoul = !enshrouded && hasSoulFinisher ? ReaperSoulFinisher(preview: true) : default;
                    var circleCooldown = CooldownLeft("Arcane Circle");
                    var prealign = !reaperNo120 && !reaperSpend && Enabled("Arcane Circle") &&
                        reaper.Shroud >= 50 && !openerBuilder && !arcane.IsValid && circleCooldown is > 0 and <= 1f;
                    var enshroudAction = canEnshroud && !holdForHarvest && !waitingForExecutioner &&
                        XaiverMeleeLivePolicy.CanStartReaperEnshroud(reaper.Shroud, idealHost,
                            reaperNo120 || reaperSpend || prealign ? null : circleCooldown,
                            Remaining(XaiverReaperPolicy.ArcaneCircle), designCanRefresh ? design : null,
                            hasSoulFinisher, pendingPerfectio)
                        ? Around("Enshroud") : default;
                    var spendSoul = !enshrouded && reaper.Soul >= 50 && !hasSoulFinisher && !waitingForExecutioner &&
                        !pendingPerfectio && !(holdForHarvest && !bloodsown)
                        ? First(canGluttony ? Target("Gluttony") : default, soulFiller) : default;
                    action = First(TrueNorthFor(upcomingSoul), arcane, prealign ? enshroudAction : default,
                        builderPressure && reaper.Soul > 50 ? spendSoul : default, enshroudAction, spendSoul);
                }
                break;

            case 41: // Viper: native gauge stage and exact PvE morph are both required.
                var viper = Plugin.JobGauges.Get<VPRGauge>();
                var viperOptions = Plugin.ViperQuickOptions;
                var useViperSnap = !viperOptions.Has(XaiverViperQuickOption.NoSnap);
                var useViperFury = !viperOptions.Has(XaiverViperQuickOption.NoFury);
                var useViperIre = !viperOptions.Has(XaiverViperQuickOption.NoIre);
                var useViperReawaken = !viperOptions.Has(XaiverViperQuickOption.NoReawaken);
                var useViperVice = !viperOptions.Has(XaiverViperQuickOption.NoVice);
                var viperStage = (byte)viper.SerpentCombo;
                if (viperStage != viperFollowupStage)
                {
                    viperFollowupStage = viperStage;
                    viperFollowupSince = now;
                }
                var dread = viper.DreadCombo;
                var inVice = dread is DreadCombo.Dreadwinder or DreadCombo.HuntersCoil or
                    DreadCombo.SwiftskinsCoil or DreadCombo.PitOfDread or DreadCombo.HuntersDen or DreadCombo.SwiftskinsDen;
                var inAreaVice = dread is DreadCombo.PitOfDread or DreadCombo.HuntersDen or DreadCombo.SwiftskinsDen;
                // The pack can shrink after Vicepit. A blocked Den must not freeze all
                // eligible single-target GCDs while the abandoned native combo expires.
                var areaViceBlocked = inAreaVice && rows.TryGetValue("Hunter's Den", out var denRow) &&
                    !XaiverOffensiveAoeGuard.CandidateAllowed(denRow);
                var reawakened = Remaining(3670) > 0;
                var hunters = Remaining(3668);
                var swift = Remaining(3669);
                var viperFree = Remaining(3671);
                var coilCap = actor.Level >= 88 ? 3 : 2;
                var enemyArc = XaiverMeleeFacing.Read(actor, target);
                var hasAoeButtons = Enabled("Steel Maw") || Enabled("Reaving Maw");
                var useAoeButtons = area && hasAoeButtons;
                var hunterRoute = useAoeButtons ? "Hunter's Bite" : "Hunter's Sting";
                var swiftRoute = useAoeButtons ? "Swiftskin's Bite" : "Swiftskin's Sting";
                var ireCooldown = useViperIre ? CooldownLeft("Serpent's Ire") : null;

                bool HasPosition(string? name) => XaiverViperProcPolicy.Positional(name) switch
                {
                    1 => XaiverPositional.Matches(enemyArc, XaiverPositionalNeed.Flank),
                    2 => XaiverPositional.Matches(enemyArc, XaiverPositionalNeed.Rear),
                    _ => false,
                };
                ActionChoice ViperWeapon(string name, ulong on, params string[] upgrades)
                {
                    if (gcd) return WithCurrentFootprint(Ready(m, on, name, upgrades));
                    // Planning only: inspect the exact action without the current GCD recast.
                    var candidate = WithCurrentFootprint(Resolve(m, name, upgrades));
                    return candidate.IsValid && m->GetActionStatus(ActionType.Action, candidate.Id, on, false) == 0
                        ? candidate with { Target = on } : default;
                }
                ActionChoice ViperFollowup()
                {
                    var (fang, blood) = XaiverViperProcPolicy.TwinStage(viperStage);
                    if (fang != null && blood != null)
                    {
                        var fangBuff = Remaining(XaiverViperProcPolicy.TwinBuff(fang)) > 0;
                        var bloodBuff = Remaining(XaiverViperProcPolicy.TwinBuff(blood)) > 0;
                        var ownPrecursor = viperLastWeaponskillTarget == enemy &&
                            now - lastWeaponskillAt is >= 0 and <= 3600 &&
                            XaiverViperProcPolicy.OpensTwinStage(lastWeaponskill, viperStage) ? lastWeaponskill : null;
                        var lanes = XaiverViperProcPolicy.PickTwinLane(viperStage, fangBuff, bloodBuff, ownPrecursor,
                            ownPrecursor is null ? 0 : viperUsedTwinLanes,
                            now - Math.Max(lastWeaponskillAt, viperLastTwinAt), now - viperFollowupSince);
                        var on = viperStage == 8 ? Self : enemy;
                        var f = (lanes & 1) != 0 ? Ready(m, on, "Twinfang", [fang]) : default;
                        var b = (lanes & 2) != 0 ? Ready(m, on, "Twinblood", [blood]) : default;
                        return First(f.Name == fang ? f : default, b.Name == blood ? b : default);
                    }
                    var tail = XaiverViperProcPolicy.TailAtStage(viperStage, reawakened);
                    if (tail == null) return default;
                    var resolved = Ready(m, tail == "Last Lash" ? Self : enemy, "Serpent's Tail", [tail]);
                    return resolved.Name == tail ? resolved : default;
                }
                ActionChoice ViperViceFollowup()
                {
                    var hunter = dread switch
                    {
                        DreadCombo.Dreadwinder or DreadCombo.SwiftskinsCoil => ViperWeapon("Hunter's Coil", enemy),
                        DreadCombo.PitOfDread or DreadCombo.SwiftskinsDen => ViperWeapon("Hunter's Den", Self),
                        _ => default,
                    };
                    var swiftskin = dread switch
                    {
                        DreadCombo.Dreadwinder or DreadCombo.HuntersCoil => ViperWeapon("Swiftskin's Coil", enemy),
                        DreadCombo.PitOfDread or DreadCombo.HuntersDen => ViperWeapon("Swiftskin's Den", Self),
                        _ => default,
                    };
                    return XaiverViperProcPolicy.PreferSwiftCoil(hunters, swift,
                            HasPosition(hunter.Name), HasPosition(swiftskin.Name))
                        ? First(swiftskin, hunter) : First(hunter, swiftskin);
                }
                ActionChoice ViperBasic(bool wantAoe)
                {
                    var a = wantAoe
                        ? ViperWeapon("Steel Maw", Self, "Hunter's Bite","Jagged Maw","Bloodied Maw")
                        : ViperWeapon("Steel Fangs", enemy, "Hunter's Sting","Flanksting Strike","Flanksbane Fang","Hindsting Strike","Hindsbane Fang");
                    var b = wantAoe
                        ? ViperWeapon("Reaving Maw", Self, "Swiftskin's Bite","Jagged Maw","Bloodied Maw")
                        : ViperWeapon("Reaving Fangs", enemy, "Swiftskin's Sting","Flanksting Strike","Flanksbane Fang","Hindsting Strike","Hindsbane Fang");
                    var aFinisher = a.IsValid && XaiverViperProcPolicy.FinisherBuff(a.Name) != 0;
                    var bFinisher = b.IsValid && XaiverViperProcPolicy.FinisherBuff(b.Name) != 0;
                    if (aFinisher || bFinisher)
                    {
                        if (!aFinisher || !bFinisher) return aFinisher ? a : b;
                        return XaiverViperProcPolicy.PreferSecondFinisher(
                            Remaining(XaiverViperProcPolicy.FinisherBuff(a.Name)) > 0,
                            Remaining(XaiverViperProcPolicy.FinisherBuff(b.Name)) > 0,
                            HasPosition(a.Name), HasPosition(b.Name)) ? b : a;
                    }
                    var hunterSecond = a.IsValid && a.Name == (wantAoe ? "Hunter's Bite" : "Hunter's Sting");
                    var swiftSecond = b.IsValid && b.Name == (wantAoe ? "Swiftskin's Bite" : "Swiftskin's Sting");
                    if (hunterSecond || swiftSecond)
                    {
                        if (!hunterSecond || !swiftSecond) return hunterSecond ? a : b;
                        var rearVenom = !wantAoe && (Remaining(3647) > 0 || Remaining(3648) > 0);
                        var flankVenom = !wantAoe && (Remaining(3645) > 0 || Remaining(3646) > 0);
                        return XaiverViperProcPolicy.PreferSwiftSecondStep(hunters, swift, rearVenom, flankVenom) ? b : a;
                    }
                    return XaiverViperProcPolicy.PreferSteelStarter(Remaining(3672) > 0)
                        ? First(a, b) : First(b, a);
                }

                ActionChoice PlanViperBasic()
                {
                    var preferred = ViperBasic(useAoeButtons);
                    var alternate = useAoeButtons || hasAoeButtons ? ViperBasic(!useAoeButtons) : default;
                    if (preferred.IsValid && XaiverViperProcPolicy.IsBasicContinuation(preferred.Name)) return preferred;
                    if (alternate.IsValid && XaiverViperProcPolicy.IsBasicContinuation(alternate.Name)) return alternate;
                    return useAoeButtons ? First(preferred, alternate) : preferred;
                }

                (ActionChoice Action, bool Capping) ReadVice()
                {
                    if (!useViperVice || inVice || reawakened || viper.AnguineTribute > 0) return default;
                    (ActionChoice Action, bool Capping) Observe(string name, ulong on)
                    {
                        if (!Enabled(name)) return default;
                        var root = Resolve(m, name, []);
                        if (!root.IsValid || m->GetActionStatus(ActionType.Action, root.Id, on, false) != 0)
                            return default;
                        var charges = (int)m->GetCurrentCharges(root.Id);
                        if (charges is < 1 or > 2) return default;
                        var weaponGcdGroup = m->GetRecastGroup((int)ActionType.Action, referenceId);
                        float? ReadRefillGroup(int group)
                        {
                            if (group < 0 || group == weaponGcdGroup) return null;
                            var timer = m->GetRecastGroupDetail(group);
                            return timer != null && timer->IsActive
                                ? XaiverViperProcPolicy.ViceRefillSeconds(timer->Total, timer->Elapsed) : null;
                        }
                        var toCap = charges == 1
                            ? ReadRefillGroup(m->GetRecastGroup((int)ActionType.Action, root.Id)) ??
                              ReadRefillGroup(m->GetAdditionalRecastGroup(ActionType.Action, root.Id))
                            : null;
                        return (root with { Target = on }, XaiverViperProcPolicy.ViceChargeAtRisk(charges, toCap));
                    }
                    var aoeVice = area ? Observe("Vicepit", Self) : default;
                    return aoeVice.Action.IsValid ? aoeVice : Observe("Vicewinder", enemy);
                }

                ActionChoice ViperBeforeBasic()
                {
                    if (inVice || reawakened || viper.AnguineTribute > 0) return default;
                    var vice = ReadVice();
                    var canInsertVice = XaiverViperProcPolicy.CanInsertVice(m->Combo.Timer, swift, vice.Capping);
                    // Do not automatically enter a sequence that an explicit
                    // generation/root skill switch would make impossible to finish.
                    bool AllowsGenerationPair(string root, string expected) =>
                        Known(root) && Known(expected) && rows.TryGetValue(root, out var rootRow) &&
                        rows.TryGetValue(expected, out var expectedRow) && Plugin.AllowsSkill(rootRow, expectedRow);
                    var canSpendOffering = useViperReawaken && Enabled("Reawaken") &&
                        XaiverViperTiming.CanBeginGenerationRoute(actor.Level, AllowsGenerationPair);
                    var trackedOffering = canSpendOffering ? viper.SerpentOffering : 0;
                    var viceReady = vice.Action.IsValid && canInsertVice &&
                        XaiverMeleeLivePolicy.CanStartViperVice(inVice, trackedOffering, viper.RattlingCoilStacks, coilCap)
                        ? vice.Action : default;
                    var mayAwaken = canSpendOffering && XaiverViperProcPolicy.HasSafeReawakenWindow(
                        viper.SerpentOffering, viperFree, ireCooldown, useViperIre && Enabled("Serpent's Ire"),
                        Enabled(hunterRoute) ? hunters : null, Enabled(swiftRoute) ? swift : null,
                        m->Combo.Timer, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId) / 1000f);
                    var awaken = mayAwaken ? ViperWeapon("Reawaken", Self) : default;
                    if (ordinaryEarly && mayAwaken && !awaken.IsValid)
                    {
                        // Reawaken is excluded from ordinary speculative queueing. A legal
                        // sequence start must still participate in the existing priority,
                        // or a lower ordinary GCD can steal each true-ready frame.
                        var exact = Resolve(m, "Reawaken", []);
                        if (exact.Id == 34626 && exact.Name == "Reawaken" &&
                            XaiverOffensiveAoeGuard.CandidateAllowed(exact.Id) &&
                            XaiverNativeHostileRange.Allows(exact.Id, Self) &&
                            !rejectedActions.IsBlocked(exact.Id, Self, now) &&
                            m->GetActionStatus(ActionType.Action, exact.Id, Self, false) == 0)
                            awaken = exact with { Target = Self };
                    }
                    // Do not let a ready-to-Reawaken proc expire just to restart charge recovery.
                    if (awaken.IsValid && viperFree is > 0 and <= 5) return awaken;
                    var upcomingIre = useViperIre && viperFree <= 0 && Around("Serpent's Ire").IsValid;
                    var viceCanUseRoom = vice.Capping && canInsertVice && trackedOffering <= 90;
                    if (useViperFury && XaiverViperProcPolicy.ShouldMakeCoilRoom(viper.RattlingCoilStacks, coilCap,
                        viceCanUseRoom, upcomingIre))
                    {
                        // Spend one GCD first; the generator is considered again only after its
                        // own native readiness and the refreshed gauge confirm there is room.
                        var makeRoom = ViperWeapon("Uncoiled Fury", enemy);
                        if (makeRoom.IsValid) return makeRoom;
                    }
                    if (viceReady.IsValid && (vice.Capping ||
                        XaiverViperQuickPolicy.PreferOpeningVice(viperOptions.Has(XaiverViperQuickOption.Opener),
                            viperOpenedAt < 0 ? -1 : now - viperOpenedAt, viperUsedOpeningVice, hunters, swift, viperFree)))
                        return viceReady;
                    if (awaken.IsValid) return awaken;
                    if (useViperFury && (XaiverViperProcPolicy.ShouldSpendViperCoil(viper.RattlingCoilStacks, coilCap,
                        hunters, swift, viperFree, ireCooldown) || XaiverViperQuickPolicy.MayDumpCoils(
                        viperOptions.Has(XaiverViperQuickOption.SpendResources), viper.RattlingCoilStacks,
                        coilCap, hunters, swift, viperFree, ireCooldown)))
                    {
                        var fury = ViperWeapon("Uncoiled Fury", enemy);
                        if (fury.IsValid) return fury;
                    }
                    return viceReady;
                }

                var rangedViperFollowup = XaiverViperTiming.MayUseFiveYalmFollowup(viperStage, reawakened, distance, engaged);
                var followup = near || viperStage == 9 || rangedViperFollowup ? ViperFollowup() : default;
                if (followup.Id == viperLastFollowupId && now - viperLastFollowupAt is >= 0 and < 1250)
                    followup = default;
                if (!near && !gcd)
                {
                    // Only the exact Uncoiled twin or 5-yalm Death Rattle/Coil twin/Legacy may leave the melee
                    // branch. Never substitute unrelated ranged filler during Reawaken.
                    action = engaged && (viperStage == 9 || rangedViperFollowup) ? followup : default;
                    break;
                }
                if (gcd)
                {
                    // Do not turn an expired weave into a deliberate delay of the next weaponskill.
                    if (!near)
                    {
                        if (rangedEngaged && XaiverViperProcPolicy.CanUseRangedFiller(inVice && !areaViceBlocked, reawakened,
                            viper.AnguineTribute, viperStage))
                            action = First(outerArea && useAoeButtons && !inVice ? ViperBasic(true) : default,
                                useViperFury && viper.RattlingCoilStacks > 0 ? Target("Uncoiled Fury") : default,
                                useViperSnap && XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged) ? Target("Writhing Snap") : default);
                        break;
                    }
                    if (viper.AnguineTribute > 0)
                    {
                        var expected = XaiverViperTiming.ExpectedGeneration(actor.Level, viper.AnguineTribute, (byte)dread, reawakened);
                        if (expected is null || !rows.TryGetValue(expected, out var expectedId)) return;
                        var roots = XaiverViperTiming.GenerationRoots(expected);
                        ActionChoice ConfirmGeneration(string? root)
                        {
                            if (root is null || !rows.TryGetValue(root, out var row) ||
                                m->GetAdjustedActionId(row) != expectedId ||
                                !Plugin.AllowsSkill(row, expectedId) ||
                                m->GetActionStatus(ActionType.Action, expectedId, enemy) != 0) return default;
                            return new(expectedId, enemy, expected);
                        }
                        action = First(ConfirmGeneration(roots.Primary), ConfirmGeneration(roots.Alternate));
                        if (action.Name != expected) return;
                    }
                    if (!action.IsValid && inVice && !areaViceBlocked) action = ViperViceFollowup();
                    if (!action.IsValid) action = ViperBeforeBasic();
                    // The read-only early projection above cannot dispatch Reawaken.
                    // Reserve only when it actually won the current priority.
                    if (ordinaryEarly && action.Id == 34626) return;
                    if (!action.IsValid && !reawakened && (!inVice || areaViceBlocked))
                        action = areaViceBlocked ? ViperBasic(false) : PlanViperBasic();
                }
                else
                {
                    // Never take a slot reserved for an active Twin/Tail proc or Reawaken.
                    var positionBlocked = viperStage != 0 || reawakened || viper.AnguineTribute != 0;
                    var upcoming = !positionBlocked
                        ? areaViceBlocked ? ViperBasic(false) : inVice ? ViperViceFollowup()
                            : First(ViperBeforeBasic(), PlanViperBasic()) : default;
                    PreviewPosition(upcoming, blocked: positionBlocked);
                    var ire = useViperIre && XaiverMeleeLivePolicy.CanUseViperSerpentIre(viper.RattlingCoilStacks, coilCap,
                        Enabled("Uncoiled Fury"), reawakened || viper.AnguineTribute > 0, viperFree > 0)
                        ? Around("Serpent's Ire") : default;
                    action = First(followup, TrueNorthFor(upcoming), ire);
                    if (!action.IsValid && weave && !shortGcd && viperStage is >= 7 and <= 9 && viperUsedTwinLanes == 3 &&
                        XaiverJobUtilityWeave.Find(m, actor, target, considerInterrupt: false) is { } afterTwins)
                        action = new(afterTwins.Row, afterTwins.Target, afterTwins.Name);
                }
                break;
        }

        if (gcd && !action.IsValid && near)
        {
            var fallback = job switch
            {
                20 => First(Area("Arm of the Destroyer","Shadow of the Destroyer"), Target(firstName,"Leaping Opo")),
                22 => First(area ? Target("Doom Spike","Draconian Fury") : default, Target(firstName,"Raiden Thrust")),
                30 => First(Area("Death Blossom"), Target(firstName)),
                34 => First(area ? First(Target("Fuga"), Around("Fuga","Fuko")) : default, Target(firstName,"Gyofu")),
                39 => First(Area("Spinning Scythe"), Target(firstName)),
                _ => default,
            };
            action = fallback;
        }
        if (gcd && !action.IsValid && !near)
        {
            Status = "近戰目標超出距離，目前沒有符合技能設定與原生就緒狀態的遠距或群體技能。";
            XaiverLiveDiagnostics.Gate(XaiverDecisionReason.RangedFallbackUnavailable);
        }
        if (gcd) PreviewPosition(action);
        if (gcd && action.IsValid)
        {
            var need = XaiverPositional.ForAction(action.Name);
            if (need != XaiverPositionalNeed.None && Plugin.BossModPositionRequested(job, enemy) &&
                m->GetActionStatus(ActionType.Action, action.Id, enemy) == 0)
            {
                var facing = EnemyArc();
                var wrongSide = XaiverPositional.NeedsTrueNorth(facing, need);
                var stillWaiting = now >= trueNorthPendingUntil &&
                    Plugin.ShouldWaitForBossModPosition(job, target, need, facing, lastWeaponskillAt, now);
                if (job == 22)
                    stillWaiting &= XaiverDragoonPolicy.WithinGcdHandoff(enemy == dragoonLastWeaponskillTarget,
                        now - lastWeaponskillAt, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId));
                if (job == 20)
                    stillWaiting &= XaiverMonkLivePolicy.WithinGcdHandoff(enemy == monkLastWeaponskillTarget,
                        now - lastWeaponskillAt, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId));
                if (job == 34)
                    stillWaiting &= XaiverMonkSamuraiPositionals.WithinSamuraiGcdHandoff(enemy == samuraiLastWeaponskillTarget,
                        now - lastWeaponskillAt, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId));
                if (job == 39)
                    stillWaiting &= XaiverReaperPolicy.WithinPositionalHandoff(enemy == lastPositionForecastTarget,
                        now - lastWeaponskillAt, ActionManager.GetAdjustedRecastTime(ActionType.Action, referenceId));
                if (stillWaiting) { XaiverLiveDiagnostics.Gate(XaiverDecisionReason.BossModPositionWait); return; }
                if (job is not (20 or 22 or 34 or 39) && XaiverBossModPositionalPolicy.UseTrueNorthFallback(
                        Plugin.UseTrueNorthForPositionals, wrongSide, stillWaiting, near && now >= trueNorthPendingUntil))
                {
                    var north = Around("True North");
                    if (north.Id == XaiverPositional.TrueNorthAction && Submit(m, north, XaiverWeaveBudget.RetryMilliseconds))
                    {
                        trueNorthPendingUntil = now + 1500;
                        return;
                    }
                }
            }
        }
        // Jump-style attacks need extra headroom rather than assuming the normal weave lock.
        var actionLock = XaiverDragoonPolicy.ActionLock(action.Name);
        var pairedViperAction = pairedViperWeave && XaiverViperProcPolicy.TwinBuff(action.Name) != 0;
        var nativeWeave = weave || pairedViperAction;
        var actionFitsWeave = reaperInShroud ? shroudWindow :
            ninjaNinjutsuWindow ? XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(weavesUsed, remaining, weaveLock, actionLock) :
            XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortGcd && !pairedViperAction, weaveLock, actionLock);
        // The exact selected burst starter has already passed the job's resource and
        // priority rules; unlike an elapsed timer, this is an actual native-ready candidate.
        // Do not enter committed mudra, Shroud, or generation chains to use an item.
        if (medicineEffect is { } prepMed && near && !medicineTransformed &&
            nativeWeave && actionFitsWeave &&
            !Plugin.IsTraining && Plugin.Condition[ConditionFlag.InCombat] &&
            Plugin.GetBurstMedicineConfiguration() is { } prepConfig &&
            XaiverMachinistMedicine.IsAutomaticEnabled(job, prepConfig) &&
            (XaiverMachinistMedicine.TimedDue(job,prepConfig,medicineWindow,now,
                XaiverMedicineEffects.LegalMeleeWeave(job,weave,shortGcd,baseCycle,remaining,weavesUsed,medicineTransformed)) ||
             XaiverMachinistMedicine.CooldownDue(m,job,prepConfig,medicineWindow,now,
                XaiverMedicineEffects.LegalMeleeWeave(job,weave,shortGcd,baseCycle,remaining,weavesUsed,medicineTransformed)) ||
             XaiverMachinistMedicine.BurstMode(job,prepConfig,medicineWindow) && actor.Level>=prepMed.MinimumLevel &&
                action.IsValid && action.Id==prepMed.Action && Plugin.AllowsSkill(prepMed.Action) &&
                medicineWindow.MayPrepareSelectedWindow(now, prepConfig.MedicineStartFor(job), true,
                XaiverMedicineEffects.LegalMeleeWeave(job, weave, shortGcd, baseCycle, remaining, weavesUsed, medicineTransformed))) &&
            TryObservedMedicine(m, actor.GameObjectId, now))
        {
            XaiverMachinistMedicine.AcceptedWindow(job,prepConfig,medicineWindow);
            weavesUsed++;
            return;
        }
        if (selectedLowDragoonSurge &&
            (now < lowDragoonSurgePendingUntil || !(nativeWeave && actionFitsWeave) ||
             !XaiverDragoonLowLifeSurgeNative.CanUse(m,rows,actor.GameObjectId,enemy,actor.Level,
                 XaiverDragoonLowLifeSurgePolicy.Vorpal,referenceId,area,weavesUsed,now)))
        {
            lowDragoonSurgeBackoff.Record(XaiverDragoonLowLifeSurgePolicy.LifeSurge,enemy,now);
            return;
        }
        var sequenceBeforeSubmission = m->LastUsedActionSequence;
        if (action.IsValid && (gcd || nativeWeave && actionFitsWeave) &&
            Submit(m, action, viperTiming
                ? (nativeWeave ? XaiverViperTiming.AfterAcceptedWeaveMilliseconds : XaiverViperTiming.AfterAcceptedMilliseconds) :
                ninjaTiming ? XaiverNinjaBurstPolicy.AfterInputMilliseconds :
                reaperTiming ? (reaperInShroud || action.Name == "Enshroud"
                    ? (nativeWeave ? XaiverReaperPolicy.AfterShroudWeaveMilliseconds
                        : XaiverReaperPolicy.AfterShroudGcdMilliseconds)
                    : XaiverReaperPolicy.AfterAcceptedMilliseconds) :
                monkTiming ? XaiverMonkTiming.AfterAcceptedMilliseconds :
                weave ? XaiverWeaveBudget.RetryMilliseconds : XaiverActionCadence.AcceptedScanMilliseconds))
        {
            if (selectedLowDragoonSurge) lowDragoonSurgePendingUntil = now + 1500;
            if (ninjaTiming && gcd && !nativeWeave && !Plugin.IsTeachingProbe)
                ninjaPhantomOpening.Submitted(sequenceBeforeSubmission, m->LastUsedActionSequence);
            if (nativeWeave) weavesUsed++;
            else if (gcd)
            {
                Plugin.PositionalHint.Clear();
                weavesUsed = 0;
            }
            if (viperTiming && XaiverViperProcPolicy.IsFollowup(action.Name))
            {
                viperLastFollowupId = action.Id;
                viperLastFollowupAt = now;
                var lane = XaiverViperProcPolicy.TwinLane(action.Name);
                if (lane != 0 && viperLastWeaponskillTarget == enemy && now - lastWeaponskillAt is >= 0 and <= 3600)
                {
                    viperUsedTwinLanes |= lane;
                    viperLastTwinAt = now;
                }
            }
            if (action.Id == XaiverPositional.TrueNorthAction)
                trueNorthPendingUntil = now + 1500;
            // A state-changing accepted weave supersedes the pre-weave GCD decision
            // immediately, not after the native buff arrives and its animation lock clears.
            if (nativeWeave && XaiverMonkSamuraiPositionals.Supersedes(job, actor.Level, action.Name))
                PreviewPosition(default, blocked: true);
            if (nativeWeave && reaperTiming && action.Name is ("Gluttony" or "Blood Stalk" or
                "Unveiled Gibbet" or "Unveiled Gallows" or "Grim Swathe"))
                Plugin.PositionalHint.InvalidateDecision(job, enemy);
            if (reaperTiming && action.Name == "Enshroud") reaperEntryPendingUntil = now + 750;
            if (reaperTiming && actor.Level >= 96 && action.Name == "Gluttony")
                reaperExecutionerPendingUntil = now + XaiverReaperPolicy.ExecutionerHandoffMilliseconds;
            if (reaperCommunioGrantsPerfectio && action.Name == "Communio")
                reaperPerfectioPendingUntil = now + XaiverReaperPolicy.PerfectioHandoffMilliseconds(
                    ActionManager.GetAdjustedCastTime(ActionType.Action, action.Id));
            else if (reaperTiming && action.Name == "Perfectio")
                reaperPerfectioPendingUntil = 0;
            if (reaperInShroud && XaiverReaperPolicy.IsVoidSpender(action.Name))
                reaperSpentAtStack = reaperStackAtDecision;
            if (reaperInShroud && nativeWeave)
            {
                reaperWeaveAcceptedAtStack = reaperStackAtDecision;
                if (action.Name == "Sacrificium") reaperSacrificiumAccepted = true;
            }
            if (gcd)
            {
                if (reaperInShroud && XaiverReaperPolicy.IsReaping(action.Name))
                    reaperReapedAtStack = reaperStackAtDecision;
                lastWeaponskill = action.Name;
                lastWeaponskillId = action.Id;
                lastWeaponskillAt = now;
                if (job == 20) monkLastWeaponskillTarget = enemy;
                if (job == 34) samuraiLastWeaponskillTarget = enemy;
                lastPositionForecastTarget = enemy;
                ForecastPosition(m, actor, target, now, area);
                if (viperTiming)
                {
                    if (action.Name is "Vicewinder" or "Vicepit") viperUsedOpeningVice = true;
                    viperLastWeaponskillTarget = enemy;
                    viperUsedTwinLanes = 0;
                    viperLastTwinAt = 0;
                }
                if (job == 22)
                {
                    dragoonLastWeaponskillTarget = action.Target;
                }
            }
            if (job == 34 && !Plugin.IsTeachingProbe)
            {
                if (gcd && !nativeWeave && samuraiOpenedAt >= 0)
                    samuraiOpeningGcds.Submit(sequenceBeforeSubmission, m->LastUsedActionSequence, now);
                samuraiOpening.Submit(action.Name, gcd, sequenceBeforeSubmission, m->LastUsedActionSequence, now);
                if (action.Name == "Meikyo Shisui") samuraiOpeningMeikyoObserved = true;
                if (action.Name == "Tendo Kaeshi Setsugekka") ++samuraiOpeningTendoPairs;
            }
            if (job == 34 && action.Name == "Higanbana")
            {
                samuraiHiganbanaTarget = enemy;
                samuraiHiganbanaPendingUntil = now + XaiverSamuraiQuickPolicy.HiganbanaConfirmationMilliseconds;
            }
            if (job == 34 && (XaiverSamuraiQuickPolicy.FollowUp(action.Name) is not null ||
                XaiverMeleeFinisherTargets.ForKaeshi(action.Name) != XaiverMeleeFinisherTarget.None ||
                action.Name == "Kaeshi: Namikiri")) samuraiRepeatWaitAt = -1;
            if (job == 30 && action.Name == "Kassatsu")
                kassatsuPendingUntil = now + 1100;
            if (job == 30 && action.Id == XaiverNinjaTenChiJin.ActionRow)
            {
                BlockNinjaPosition();
                tcjTarget = enemy;
                tcjArea = selectedTcjArea;
                tcjLastSubmitted = 0;
                tcjPendingUntil = now + 1800;
            }
            if (job == 30 && action.Name is ("Mug" or "Dokumori"))
            {
                ninjaTeamPendingUntil = now + 750;
                ninjaTeamPendingTarget = enemy;
            }
            if (job == 30 && action.Name is ("Assassinate" or "Dream Within a Dream"))
                ninjaDreamReadySince = -1;
            if (job == 30 && action.Name is ("Mug" or "Dokumori" or "Meisui" or "Bunshin" or
                "Bhavacakra" or "Hellfrog Medium" or "Zesho Meppo" or "Deathfrog Medium"))
            {
                ninjaNinkiBefore = ninjaNinkiAtDecision;
                ninjaNinkiDelta = action.Name switch
                {
                    "Mug" or "Dokumori" => XaiverNinjaNinkiPolicy.MugGain,
                    "Meisui" => XaiverNinjaNinkiPolicy.MeisuiGain,
                    _ => -XaiverNinjaNinkiPolicy.Cost,
                };
                ninjaNinkiPendingUntil = now + XaiverNinjaNinkiPolicy.GaugeConfirmationMilliseconds;
            }
            if (job == 30 && action.Name is ("Trick Attack" or "Kunai's Bane"))
            {
                if (action.Id == XaiverNinjaBurstPolicy.RearTrickAction) BlockNinjaPosition();
                ninjaStrikePendingUntil = now + 750;
                ninjaStrikePendingTarget = enemy;
                ClearSuitonBurst();
            }
            if (job == 30 && action.Name == "Meisui") ClearSuitonBurst();
        }
    }

    private string? DragoonAcceptedStep(ulong target, long now) =>
        target == dragoonLastWeaponskillTarget && now - lastWeaponskillAt is >= 0 and <= 2800
            ? lastWeaponskill : null;

    // A read-only forecast during the preceding weapon GCD. The verified per-job
    // decision overwrites it once the normal action planner can observe the next slot.
    private unsafe void ForecastPosition(ActionManager* m, IPlayerCharacter actor, IBattleNpc target, long now, bool effectiveArea)
    {
        var committedDragoonStep = job == 22 ? DragoonAcceptedStep(target.GameObjectId, now) : null;
        var dragoonHasSingleTargetFollowup =
            XaiverPositionalForecast.DragoonCurrentPositional(actor.Level, null, committedDragoonStep) is not null;
        if (Plugin.IsTeachingProbe || effectiveArea && !dragoonHasSingleTargetFollowup || lastPositionForecastTarget != target.GameObjectId ||
            now - lastWeaponskillAt is < 0 or > 2800 ||
            !target.IsTargetable || target.CurrentHp == 0 ||
            !Plugin.WantsPositionalForecast(job))
            return;
        var distance = Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(target.Position.X, target.Position.Z)) -
            Math.Max(0, target.HitboxRadius);
        if (!XaiverMeleeUptime.InMeleeReach(distance)) return;

        bool Own(uint id) => actor.StatusList.Any(s => s.StatusId == id && s.SourceId == actor.EntityId &&
            float.IsFinite(s.RemainingTime) && s.RemainingTime > 0);
        bool CanShow(string name) =>
            rows.TryGetValue(name, out var row) && (!unlockLevels.TryGetValue(name, out var level) || level <= actor.Level) &&
            Plugin.AllowsSkill(row) && m->GetAdjustedActionId(row) == row;
        var coeurlFury = job == 20 ? Plugin.JobGauges.Get<MNKGauge>().CoeurlFury : 0;
        var kazematoi = job == 30 ? Plugin.JobGauges.Get<NINGauge>().Kazematoi : 0;
        string? skill = XaiverPositionalForecast.AfterWeaponskill(job, lastWeaponskill, actor.Level, effectiveArea,
            job == 20 && Own(110), coeurlFury, kazematoi, job == 30 ? XaiverMeleeFacing.Read(actor, target) : XaiverEnemyArc.Unknown);
        if (job == 34 && Own(1233) || job == 30 && (Own(496) || Own(497) || Own(2690) || Own(2723) ||
                Own(XaiverNinjaTenChiJin.ActiveStatus)) || job == 20 && (Own(3842) || Own(3843)))
            skill = null;

        if (job == 22 && dragoonHasSingleTargetFollowup &&
            XaiverManualPositionalPreview.ReadVerifiedDragoonPositional(actor, target, out var verifiedRow, committedDragoonStep, forPosition: true) is { } direction &&
            Plugin.AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(verifiedRow), verifiedRow))
        {
            Plugin.PositionalHint.ConfirmForecast(job, target.GameObjectId, direction, now, lastWeaponskillAt);
            return;
        }

        if (job == 20 && XaiverMonkLivePolicy.CanVerifyCoeurlHandoff(lastWeaponskill, effectiveArea,
                monkLastWeaponskillTarget == target.GameObjectId, XaiverMonkSamuraiPositionals.InReach(distance)) &&
            XaiverVerifiedMonkSamuraiPositionals.Read(actor, target) is { } confirmed)
        {
            // Native form, gauge, exact action and target all agree. Publish while
            // the previous GCD is still running, not only when the finisher is due.
            Plugin.PositionalHint.ConfirmForecast(job, target.GameObjectId, confirmed, now, lastWeaponskillAt);
            return;
        }

        if (job == 22) return;

        var committedPositional = false;
        bool NativeReady(string? candidate) => candidate is not null && rows.TryGetValue(candidate, out var exact) &&
            m->GetActionStatus(ActionType.Action, exact, target.GameObjectId, false) == 0;
        if (job == 39)
        {
            if (Own(XaiverReaperPolicy.Enshrouded) ||
                Plugin.JobGauges.Get<RPRGauge>() is not { LemureShroud: 0, EnshroudedTimeRemaining: 0 })
            {
                Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now);
                return;
            }
            var executioner = Own(XaiverReaperPolicy.Executioner);
            var gibbet = Resolve(m, "Gibbet", ["Executioner's Gibbet"]).Name;
            var gallows = Resolve(m, "Gallows", ["Executioner's Gallows"]).Name;
            executioner = executioner || gibbet == "Executioner's Gibbet" || gallows == "Executioner's Gallows";
            var flank = gibbet == (executioner ? "Executioner's Gibbet" : "Gibbet") ? gibbet : null;
            var rear = gallows == (executioner ? "Executioner's Gallows" : "Gallows") ? gallows : null;
            if (executioner || Own(XaiverReaperPolicy.SoulReaver))
            {
                var lane = XaiverReaperPolicy.EnhancedLane(
                    Own(XaiverReaperPolicy.EnhancedGibbet), flank is not null,
                    Own(XaiverReaperPolicy.EnhancedGallows), rear is not null);
                var readyFlank = NativeReady(flank) ? flank : null;
                var readyRear = NativeReady(rear) ? rear : null;
                skill = lane == 1 ? flank : lane == 2 ? rear :
                    XaiverMeleeFacing.Read(actor, target) == XaiverEnemyArc.Rear ? readyRear ?? readyFlank : readyFlank ?? readyRear;
                committedPositional = skill is not null;
            }
        }
        if (job == 41)
        {
            var viper = Plugin.JobGauges.Get<VPRGauge>();
            if ((byte)viper.SerpentCombo != 0 || viper.AnguineTribute > 0 || Own(3670))
            {
                Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now);
                return;
            }
            var arc = XaiverMeleeFacing.Read(actor, target);
            bool MatchesPosition(string? name) => XaiverPositional.Matches(arc, XaiverPositional.ForAction(name));
            float OwnSeconds(uint id) => actor.StatusList.FirstOrDefault(s => s.StatusId == id &&
                s.SourceId == actor.EntityId && float.IsFinite(s.RemainingTime) && s.RemainingTime > 0)?.RemainingTime ?? 0;
            if (viper.DreadCombo is DreadCombo.Dreadwinder or DreadCombo.HuntersCoil or DreadCombo.SwiftskinsCoil)
            {
                var hunter = viper.DreadCombo != DreadCombo.HuntersCoil
                    ? XaiverPositionalForecast.VerifiedMorph(job, Resolve(m, "Hunter's Coil", []).Name) : null;
                var swift = viper.DreadCombo != DreadCombo.SwiftskinsCoil
                    ? XaiverPositionalForecast.VerifiedMorph(job, Resolve(m, "Swiftskin's Coil", []).Name) : null;
                if (!NativeReady(hunter)) hunter = null;
                if (!NativeReady(swift)) swift = null;
                skill = XaiverViperProcPolicy.PreferSwiftCoil(OwnSeconds(3668), OwnSeconds(3669),
                    MatchesPosition(hunter), MatchesPosition(swift)) ? swift ?? hunter : hunter ?? swift;
                committedPositional = skill is not null;
            }
            else if (viper.DreadCombo == 0)
            {
                string[] forms = ["Flanksting Strike","Flanksbane Fang","Hindsting Strike","Hindsbane Fang"];
                var first = XaiverPositionalForecast.VerifiedMorph(job, Resolve(m, "Steel Fangs", forms).Name);
                var second = XaiverPositionalForecast.VerifiedMorph(job, Resolve(m, "Reaving Fangs", forms).Name);
                skill = first is null || second is null ? first ?? second :
                    XaiverViperProcPolicy.PreferSecondFinisher(Own(XaiverViperProcPolicy.FinisherBuff(first)),
                        Own(XaiverViperProcPolicy.FinisherBuff(second)), MatchesPosition(first), MatchesPosition(second))
                        ? second : first;
            }
        }
        // Confirm only committed job routes for movement. Basic Viper alternatives
        // can still be outranked by a legal neutral GCD, so remain advisory.
        if (skill is not null && (job is 39 or 41
                ? rows.TryGetValue(skill, out _) && (!unlockLevels.TryGetValue(skill, out var level) || level <= actor.Level)
                : CanShow(skill)))
        {
            if (committedPositional && NativeReady(skill))
                Plugin.PositionalHint.Observe(job, target.GameObjectId, skill, now);
            else
                Plugin.PositionalHint.Forecast(job, target.GameObjectId, skill, now, lastWeaponskillAt);
        }
    }

    private unsafe ActionChoice Resolve(ActionManager* m, string baseName, string[] upgrades, bool automaticBurst = true)
    {
        if (!rows.TryGetValue(baseName, out var row)) return default;
        var adjusted = m->GetAdjustedActionId(row);
        if (!Plugin.AllowsSkill(row, adjusted, automaticBurst)) return default;
        if (adjusted == row) return new(row, 0, baseName);
        foreach (var name in upgrades)
            if (rows.TryGetValue(name, out var allowed) && allowed == adjusted) return new(adjusted, 0, name);
        return default;
    }

    private unsafe ActionChoice Ready(ActionManager* m, ulong target, string name, string[] upgrades)
    {
        var action = Resolve(m, name, upgrades);
        target = XaiverOffensiveAoeGuard.ResolveTarget(action.Id, target);
        return action.IsValid && XaiverNativeHostileRange.Allows(action.Id, target) &&
            (Plugin.IsTeachingProbe || !rejectedActions.IsBlocked(action.Id, target, Environment.TickCount64) ||
                !XaiverNativeHostileRange.IsAbility(action.Id)) &&
            (XaiverTeachingForecast.Ready(m, action.Id, target) ||
            XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action, action.Id, target), action.Id) == 0)
            ? action with { Target = target } : default;
    }

    private unsafe bool TryObservedMedicine(ActionManager* manager, ulong target, long now)
    {
        if (XaiverVisibleRangedEngagement.Active || target == 0 || now < nextMedicineAttempt) return false;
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
            var label = XaiverBurstMedicineChoice.JobStat(job) == XaiverPotionStat.Dexterity ? "靈巧爆發藥" : "力量爆發藥";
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

    private unsafe bool Submit(ActionManager* m, ActionChoice action, long delay, uint ownedNinjutsuRoot = 0)
    {
        if (!action.IsValid || !Plugin.AllowsSkill(action.Id) ||
            !XaiverVisibleRangedEngagement.SubmissionAllowed(m, action.Id, action.Target) ||
            !XaiverNativeHostileRange.Allows(action.Id, action.Target) ||
            (!Plugin.IsTeachingProbe && rejectedActions.IsBlocked(action.Id, action.Target, Environment.TickCount64))) return false;
        // The normal owned mudra slot behaves like the native hotbar: submit its
        // base action only if its current replacement is still the exact admitted row.
        // Never re-dispatch the derived action after a mismatch or rejected base press.
        // TCJ, manual actions and ordinary speculative queueing are not rewritten.
        var nativeId = action.Id;
        if (ownedNinjutsuRoot != 0)
        {
            if (job != 30 || ownedNinjutsuRoot != XaiverNinjaBurstPolicy.NinjutsuAction ||
                mudra == XaiverMudraProgress.Inactive ||
                !XaiverNinjaBurstPolicy.IsOwnedNormalNinjutsuResult(action.Id) ||
                (action.Id == XaiverNinjaBurstPolicy.RabbitMediumAction
                    ? mudra != XaiverMudraProgress.AwaitingRabbit || action.Target != Self
                    : action.Target != mudraTarget || mudra == XaiverMudraProgress.AwaitingRabbit) ||
                XaiverOrdinaryGcdQueue.Active || m->ActionQueued ||
                !Plugin.AllowsSkill(ownedNinjutsuRoot, action.Id)) return false;
            nativeId = ownedNinjutsuRoot;
        }
        if (Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)) return false;
        if (ownedNinjutsuRoot != 0 &&
            (m->ActionQueued || m->GetActionStatus(ActionType.Action, action.Id, action.Target) != 0 ||
             m->GetAdjustedActionId(ownedNinjutsuRoot) != action.Id)) return false;
        if (XaiverOrdinaryGcdQueue.Active && !XaiverOrdinaryGcdQueue.TrySubmit(m, action.Id, action.Target)) return false;
        if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction(ActionType.Action, nativeId, action.Target), action.Id))
        {
            // Keep polling at the normal cadence; only this actually rejected native row/target may wait.
            if (!Plugin.IsTeachingProbe && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record(action.Id, action.Target, Environment.TickCount64);
            return false;
        }
        nextAttempt = Environment.TickCount64 + delay;
        Plugin.Trace.Accepted(action.Id, action.Name, Environment.TickCount64);
        Status = $"已送出：{UiZhTw.Label(action.Name)}";
        return true;
    }

    private readonly record struct ActionChoice(uint Id, ulong Target, string Name)
    {
        public bool IsValid => Id != 0;
    }
}
