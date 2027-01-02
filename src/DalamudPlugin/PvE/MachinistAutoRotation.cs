using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class MachinistAutoRotation : IRotation
{
    bool IRotation.Halted => !IsRunning;

    bool IRotation.Start(XaiverRotationActivation activation)
    {
        if (activation.Job != 31 || activation.Target is not { } enemy) return false;
        Start(activation.Area, enemy, activation.Resuming, activation.EncounterStartedAt);
        medicineWindow.Reset(IsRunning && activation.ObservedPull && !activation.Resuming && activation.EncounterStartedAt >= 0);
        XaiverMachinistMedicine.ActivateTimed(medicineWindow,activation,IsRunning);
        return IsRunning;
    }

    bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (openerStep != XaiverMachinistOpener.Done || KeepTargetForWildfire ||
            hyperchargePendingUntil > Environment.TickCount64 || Plugin.JobGauges.Get<MCHGauge>().IsOverheated)
            return false;
        AreaMode = areaMode;
        nextAreaSample = 0;
        return true;
    }

    void IRotation.Update(IPlayerCharacter player, IBattleNpc? enemy)
    {
        if (enemy is not null) Update(player, enemy);
    }

    private const uint RookRow = 2864;
    private const uint QueenRow = 16501;
    private const uint AirAnchorRow = 16500;
    private const uint ChainSawRow = 25788;
    private const uint ExcavatorRow = 36981;
    private const uint ExcavatorReadyStatus = 3865;
    private const uint ReassembleRow = 2876;
    private const uint BarrelStabilizerRow = 7414;
    private const uint FullMetalFieldRow = 36982;
    private const ulong NoExplicitTarget = 0xE000_0000;
    private const uint WildfireStatus = 861;
    private const uint BioblasterStatus = 1866;
    private const uint ReassembledStatus = 851;
    private const uint HyperchargedStatus = 3864;
    private const uint OverheatedStatus = 2688;
    private const uint FullMetalMachinistStatus = 3866;
    private const long StatusConfirmationMilliseconds = 1800;

    private readonly Dictionary<string, uint> skills = new(StringComparer.Ordinal);
    private ulong targetId;
    private long nextAttempt;
    private int weavesUsed;
    private float lastGcdElapsed;
    private bool shortAcceptedCycle;
    private long overheatShotUnavailableSince;
    private bool? lastDamageWasFirst;
    private long wildfirePendingUntil;
    private long wildfireObservedUntil;
    private long bioblasterPendingUntil;
    private long reassemblePendingUntil;
    private long barrelPendingUntil;
    private readonly XaiverObservedMedicineWindow medicineWindow = new();
    private long nextMedicineAttempt;
    private long hyperchargePendingUntil;
    private readonly XaiverActionRejectionBackoff lowHeatBackoff = new();
    private XaiverMachinistDoubleBurst doubleBurst;
    private long chainSawPendingUntil;
    private long excavatorPendingUntil;
    private float excavatorRemaining;
    private long startedAt;
    private bool resumedEncounter;
    private bool initialWindowRead;
    private bool sawOwnWildfire;
    private bool repeatingBurst;
    private bool observedRaidBuffInPull;
    private bool firstRepeatWindow;
    private bool holdQueenForRaidBuff;
    private bool confirmedFullQueenWindow;
    private long queenReadyHeldAt;
    private bool rescueCappedQueen;
    private bool firstRepeatHardTool;
    private long openerExcavatorAt;
    private long openerToolBlockedAt;
    private long queenPendingUntil, queenOpening60PendingUntil;
    private XaiverQueenReceipt pendingQueenReceipt;
    private XaiverMachinistOpener openerStep;
    private bool openingSawUsed;
    internal XaiverMachinistOpener OpenerStep => openerStep;
    private XaiverBatteryPlan batteryPlan;
    private XaiverBatteryHorizon batteryHorizon;
    private long nextBatteryHorizonCheck, justSpentQueenUntil;
    private int priorQueenBattery = -1;
    private bool queenSpentInActiveBurst;
    private string nextQueenPlanNote = "";
    private long firstObservedWildfireAt;
    private XaiverQueenSchedule queenSchedule;
    private bool useObservedQueenSchedule;
    private int nextBatteryGain;
    private bool postponedBatteryTool;
    private bool resumeFullMetalAfterBattery;
    private string queenNote = "";
    private int areaTargets = 1;
    private long nextAreaSample;
    private byte observedSyncLevel;
    private bool UseAreaTools => AreaMode && openerStep == XaiverMachinistOpener.Done && !KeepTargetForWildfire &&
        XaiverMachinistAreaPolicy.PreferAreaFiller(areaTargets) && XaiverOffensiveAoeGuard.AreaRoute(31, observedSyncLevel);
    private bool UseAreaOverheat(int level) => AreaMode && !KeepTargetForWildfire && level >= 52 &&
        XaiverMachinistAreaPolicy.PreferAutoCrossbow(areaTargets) && XaiverOffensiveAoeGuard.CandidateAllowed(16497);

    public bool AreaMode { get; private set; }

    public bool IsRunning => targetId != 0;
    public bool KeepTargetForWildfire => Environment.TickCount64 < Math.Max(wildfireObservedUntil, wildfirePendingUntil);
    public string BurstStatus { get; private set; } = "";
    public string Status { get; private set; } = "關閉";

    public void Start(bool areaMode, IBattleNpc target, bool resuming = false, long encounterStartedAt = -1)
    {
        try
        {
            if (XaiverRotationEngine.FindPve(31) is not { Adapter: XaiverPveAdapterKind.Machinist } rules)
                throw new InvalidOperationException("Machinist rotation rules are missing.");
            var knownActions = rules.ActionNames.ToHashSet(StringComparer.Ordinal);
            skills.Clear();
            foreach (var action in XaiverLocalActionRows.KnownPveRows())
            {
                if (action.IsPvP || action.ClassJobCategory.RowId != XaiverMachinistActionRows.PlayerCategory)
                    continue;
                if (XaiverLocalActionRows.Key(action) is not { } name) continue;
                if (knownActions.Contains(name) && XaiverMachinistActionRows.Matches(action.RowId, name,
                    action.ClassJob.RowId, action.ClassJobCategory.RowId, action.IsPvP))
                    skills.TryAdd(name, action.RowId);
            }
            if (!XaiverMachinistActionRows.HasStarter(skills))
            {
                Stop("機工士無法啟動：找不到已驗證的「分裂彈」技能資料（2866）。");
                return;
            }
            var missing = rules.ActionNames.Where(name => !skills.ContainsKey(name)).ToArray();
            if (missing.Length > 0)
                Plugin.Log.Warning($"Machinist will skip unverified action rows: {string.Join(", ", missing)}.");

            targetId = target.GameObjectId;
            lowHeatBackoff.Reset();
            nextAttempt = 0;
            medicineWindow.Reset(false);
            nextMedicineAttempt = 0;
            weavesUsed = 0;
            lastGcdElapsed = 0;
            shortAcceptedCycle = false;
            overheatShotUnavailableSince = 0;
            lastDamageWasFirst = null;
            wildfirePendingUntil = 0;
            wildfireObservedUntil = 0;
            bioblasterPendingUntil = 0;
            reassemblePendingUntil = 0;
            barrelPendingUntil = hyperchargePendingUntil = 0;
            doubleBurst = default;
            chainSawPendingUntil = excavatorPendingUntil = 0;
            excavatorRemaining = 0;
            var startNow = Environment.TickCount64;
            startedAt = resuming && encounterStartedAt >= 0 && encounterStartedAt <= startNow ? encounterStartedAt : startNow;
            resumedEncounter = resuming;
            initialWindowRead = sawOwnWildfire = repeatingBurst = false;
            openerExcavatorAt = openerToolBlockedAt = 0;
            queenPendingUntil = queenOpening60PendingUntil = 0;
            pendingQueenReceipt = default;
            openerStep = XaiverMachinistOpener.Done;
            openingSawUsed = false;
            batteryPlan = default;
            batteryHorizon = default;
            nextBatteryHorizonCheck = 0;
            firstObservedWildfireAt = 0;
            queenSchedule = default;
            queenReadyHeldAt = 0;
            rescueCappedQueen = confirmedFullQueenWindow = false;
            useObservedQueenSchedule = false;
            justSpentQueenUntil = 0;
            priorQueenBattery = -1;
            queenSpentInActiveBurst = false;
            nextQueenPlanNote = "";
            observedRaidBuffInPull = firstRepeatWindow = holdQueenForRaidBuff = firstRepeatHardTool = false;
            nextBatteryGain = 0;
            postponedBatteryTool = false;
            resumeFullMetalAfterBattery = false;
            queenNote = "";
            areaTargets = 1;
            nextAreaSample = 0;
            BurstStatus = "";
            AreaMode = areaMode;
            Status = areaMode ? "已啟用自動群體功能（實際 3 體以上切換）。" : "已啟動單體模式。";
        }
        catch (Exception ex)
        {
            Stop("無法驗證機工士技能資料。");
            Plugin.Log.Error(ex, "Could not arm Machinist automatic rotation.");
        }
    }

    public void Stop(string reason = "關閉")
    {
        targetId = 0;
        lowHeatBackoff.Reset();
        pendingQueenReceipt = default;
        medicineWindow.Reset(false);
        openerStep = XaiverMachinistOpener.Done;
        openingSawUsed = false;
        BurstStatus = "";
        Status = reason;
    }

    // No damage candidate, no native submission, no forecast. Preserve only
    // an already accepted summon whose exact gauge receipt is still visible.
    internal void ObserveQueenReceiptWithoutTarget(long now)
    {
        if (!IsRunning || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            pendingQueenReceipt.Battery < 50)
            return;
        var gauge = Plugin.JobGauges.Get<MCHGauge>();
        if (!pendingQueenReceipt.Confirms(now, queenSchedule.Cycle, gauge.Battery,
            gauge.LastSummonBatteryPower, gauge.IsRobotActive))
            return;
        queenSchedule.ConfirmQueenSpend(pendingQueenReceipt.Phase, pendingQueenReceipt.Opening60);
        queenSpentInActiveBurst = pendingQueenReceipt.Phase == XaiverBurstPhase.Active;
        priorQueenBattery = gauge.Battery;
        pendingQueenReceipt = default;
        queenPendingUntil = queenOpening60PendingUntil = 0;
        nextBatteryHorizonCheck = 0;
        justSpentQueenUntil = now + StatusConfirmationMilliseconds;
    }

    public unsafe void Update(IPlayerCharacter player, IBattleNpc target)
    {
        if (!IsRunning)
            return;
        using var damageChargeAoe = XaiverOffensiveAoeGuard.Begin(player, target, machinistRotation: true);
        observedSyncLevel = player.Level;
        if (target.GameObjectId != targetId)
        {
            targetId = target.GameObjectId;
            // Target switches can hide a prior Wildfire; ordinal is no longer certain.
            medicineWindow.Reset(false,preserveTimed:true);
            // Never carry the committed opener or a pending per-target debuff to a new target.
            openerStep = XaiverMachinistOpener.Done;
            openingSawUsed = false;
            openerToolBlockedAt = openerExcavatorAt = 0;
            wildfirePendingUntil = 0;
            wildfireObservedUntil = 0;
            bioblasterPendingUntil = 0;
            nextAreaSample = 0;
        }

        var now = Environment.TickCount64;
        var observedMedicineWildfire = 0f;
        foreach (var status in target.StatusList)
            if (status.StatusId == WildfireStatus && status.SourceId == player.EntityId)
            {
                observedMedicineWildfire = status.RemainingTime;
                break;
            }
        medicineWindow.Observe(now, observedMedicineWildfire, 10);
        if (now < nextAttempt && !Plugin.IsTeachingProbe)
            return;
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || (manager->AnimationLock > 0 && !XaiverTeachingForecast.Active))
        {
            // A 100 ms retry here can consume nearly all of the single short weave after the lock clears.
            nextAttempt = now + 16;
            return;
        }
        nextAttempt = now + XaiverActionCadence.PollMilliseconds;

        if (AreaMode && now >= nextAreaSample)
        {
            var areaRow = ResolveAction(manager, "Spread Shot", "Scattergun", 0);
            areaTargets = XaiverOffensiveAoeGuard.TrySmartCount(areaRow, target.GameObjectId, out var smartCount)
                ? smartCount : CountAreaTargets(player, target);
            nextAreaSample = now + 150;
        }
        var gauge = Plugin.JobGauges.Get<MCHGauge>();
        var split = SkillRow("Split Shot");
        var adjustedSplit = ReadWeaponClock(manager);
        if (adjustedSplit == 0)
        {
            Status = "機工士：等待可驗證的武器技能公冷資料。";
            return;
        }
        var level = player.Level;
        var freeHeatSeconds = ReadOwnStatus(player, player.EntityId, HyperchargedStatus);
        var freeHypercharge = freeHeatSeconds > 0;
        var fullMetalSeconds = ReadOwnStatus(player, player.EntityId, FullMetalMachinistStatus);
        var fullMetalEnabled = FullMetalEnabled();
        if (!fullMetalEnabled || fullMetalSeconds <= 0) resumeFullMetalAfterBattery = false;
        var fullMetalReady = fullMetalEnabled && fullMetalSeconds > 0 &&
            ResolveAction(manager, "Barrel Stabilizer", "Full Metal Field", FullMetalFieldRow) != 0;
        var reassembled = ReadOwnStatus(player, player.EntityId, ReassembledStatus) > 0;
        excavatorRemaining = ReadOwnStatus(player, player.EntityId, ExcavatorReadyStatus);
        if (excavatorRemaining > 0) chainSawPendingUntil = 0;
        else excavatorPendingUntil = 0;
        var wildfireRemaining = ReadOwnStatus(target, player.EntityId, WildfireStatus);
        wildfireObservedUntil = wildfireRemaining is > 0 and <= 15
            ? now + (long)(wildfireRemaining * 1000) : 0;
        var wildfireRecast = UseAreaTools || level < 45 ? null : ReadEnabledRecast(manager, "Wildfire");
        var wildfire = XaiverBurstWindow.Forecast(wildfireRecast, wildfireRemaining);
        if (!initialWindowRead)
        {
            initialWindowRead = true;
            repeatingBurst = resumedEncounter || (wildfireRecast is > 0 && wildfireRemaining == 0);
            openerStep = resumedEncounter ? XaiverMachinistOpener.Done : XaiverMachinistLivePolicy.BeginOpener(level, UseAreaTools, wildfireRecast, gauge.Heat, gauge.Battery,
                skills.TryGetValue("Air Anchor", out var openingAir) && Plugin.AllowsSkill(openingAir)
                    ? ReadWeaponToolRecast(manager, openingAir) : null);
            if (openerStep != XaiverMachinistOpener.Done &&
                !Plugin.IsTeachingProbe && !Plugin.TryClaimMachinistOpener(player.GameObjectId, now))
                openerStep = XaiverMachinistOpener.Done;
        }
        if (wildfireRemaining > 0)
        {
            if (!sawOwnWildfire && !repeatingBurst && wildfireRecast is float remainingRecast &&
                remainingRecast is >= 105 and <= 120)
                firstObservedWildfireAt = Math.Max(startedAt, now - (long)((120 - remainingRecast) * 1000));
            var previousCycle = queenSchedule.Cycle;
            queenSchedule.ObserveWildfire(now, wildfireRecast, !sawOwnWildfire && !repeatingBurst);
            if (queenSchedule.Cycle != previousCycle) queenSpentInActiveBurst = false;
            sawOwnWildfire = true;
        }
        else if (sawOwnWildfire) repeatingBurst = true;
        doubleBurst.Observe(now, wildfireRemaining, repeatingBurst, gauge.IsOverheated, countCarryIn: repeatingBurst);
        firstRepeatWindow = doubleBurst.IsFirstRecurringWindow(now);
        if (gauge.IsOverheated) hyperchargePendingUntil = 0;
        var robotAnchorRecast = wildfire.Phase != XaiverBurstPhase.Unknown ? wildfireRecast :
            level >= 66 ? ReadEnabledRecast(manager, "Barrel Stabilizer") : null;
        var robotWindow = wildfire.Phase != XaiverBurstPhase.Unknown ? wildfire :
            XaiverBurstWindow.Forecast(robotAnchorRecast, 0);
        var beforePullPreview = Plugin.IsTeachingProbe && !Plugin.Condition[ConditionFlag.InCombat];
        var opening = !UseAreaTools && !repeatingBurst && (beforePullPreview || now - startedAt <= 20_000);
        useObservedQueenSchedule = level >= 100 && !UseAreaTools && !opening && repeatingBurst && queenSchedule.Cycle > 0;
        if (!opening || gauge.IsOverheated || wildfireRemaining > 0)
            openerStep = XaiverMachinistOpener.Done;
        if (!Plugin.IsTeachingProbe)
        {
            var observedSpend = XaiverBatteryPlanner.ObservedQueenSpend(priorQueenBattery, gauge.Battery,
                gauge.IsRobotActive, now < queenPendingUntil);
            queenSpentInActiveBurst = XaiverBatteryPlanner.KeepActiveWindowSpend(
                robotWindow.Phase == XaiverBurstPhase.Active, queenSpentInActiveBurst, observedSpend);
            if (observedSpend)
            {
                var opening60 = priorQueenBattery == 60 &&
                    (opening || (queenOpening60PendingUntil > 0 && now <= queenOpening60PendingUntil));
                queenSchedule.ConfirmQueenSpend(robotWindow.Phase, opening60);
                pendingQueenReceipt = default;
                queenOpening60PendingUntil = 0;
                nextBatteryHorizonCheck = 0;
                justSpentQueenUntil = now + StatusConfirmationMilliseconds;
            }
            priorQueenBattery = gauge.Battery;
        }
        if (queenPendingUntil != 0 && gauge.IsRobotActive) queenPendingUntil = 0;
        if (gauge.Battery <= 80)
        {
            postponedBatteryTool = false;
            queenNote = "";
        }
        var waitForWildfireConfirmation = fullMetalReady && wildfirePendingUntil != 0 && now < wildfirePendingUntil &&
            XaiverMachinistLivePolicy.WaitForWildfireBeforeFullMetal(fullMetalSeconds, wildfireRemaining,
                now - (wildfirePendingUntil - StatusConfirmationMilliseconds));
        var openQueen = XaiverMachinistLivePolicy.IsOpeningQueen(gauge.Battery, opening,
            openerExcavatorAt == 0 ? -1 : now - openerExcavatorAt);
        var fullMetalPending = fullMetalReady && waitForWildfireConfirmation;
        var partyBuffSeconds = 0f;
        foreach (var status in player.StatusList)
            partyBuffSeconds = XaiverBurstWindow.SelectObservedPartyBuffSeconds(partyBuffSeconds, status.StatusId, status.RemainingTime);
        if (partyBuffSeconds >= 7) observedRaidBuffInPull = true;
        var gcdSeconds = ActionManager.GetAdjustedRecastTime(ActionType.Action, adjustedSplit) / 1000f;
        var recurringFullMetal = !UseAreaTools && repeatingBurst && !opening && fullMetalReady;
        var waitForNextWildfireBeforeFullMetal = recurringFullMetal &&
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(
                wildfire, partyBuffSeconds, fullMetalSeconds, gcdSeconds);
        var waitForPartyBeforeFullMetal = recurringFullMetal &&
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(
                wildfire, observedRaidBuffInPull, partyBuffSeconds, fullMetalSeconds);
        var fullMetalNow = fullMetalReady && !reassembled && !waitForWildfireConfirmation &&
            !waitForNextWildfireBeforeFullMetal && !waitForPartyBeforeFullMetal &&
            XaiverMachinistLivePolicy.MayUseFullMetalInWindow(
            wildfire, fullMetalSeconds, wildfireRemaining, freeHypercharge || gauge.Heat >= 50);
        var gcdActive = manager->IsRecastTimerActive(ActionType.Action, adjustedSplit);
        var currentCycle = gcdActive ? manager->GetRecastTime(ActionType.Action, adjustedSplit) : 0;
        var currentElapsed = gcdActive ? manager->GetRecastTimeElapsed(ActionType.Action, adjustedSplit) : 0;
        var ordinaryEarly = !gauge.IsOverheated && !shortAcceptedCycle && XaiverOrdinaryGcdQueue.TryOpen(manager, adjustedSplit);
        var fillBeforeQueen = level >= 80 && !opening && !gauge.IsOverheated && !reassembled && !fullMetalNow && !fullMetalPending &&
            XaiverBatteryPlanner.ShouldFillBeforeQueen(robotWindow, gauge.Battery);
        var nextGcd = Math.Max(0, currentCycle - currentElapsed);
        var protectComboFromHypercharge = ProtectComboFromHypercharge(manager, level, nextGcd);
        var waitForWildfireEnd = resumeFullMetalAfterBattery &&
            XaiverMachinistLivePolicy.CanWaitForWildfireEnd(fullMetalSeconds, wildfireRemaining, gcdSeconds);
        var cleanCompletesBattery = level >= 80 && !opening && !gauge.IsOverheated && !reassembled &&
            XaiverBatteryPlanner.PreferExactCombo(robotWindow, gauge.Battery, CanCleanShot(manager, level, nextGcd));
        var deferFullMetalForBattery = cleanCompletesBattery && fullMetalNow && !resumeFullMetalAfterBattery &&
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(wildfire, fullMetalSeconds, nextGcd, gcdSeconds,
                now < wildfirePendingUntil || wildfireRemaining > 0, observedBattery: gauge.Battery);
        var tools = ReadBatteryTools(manager, level);
        var offWindowTarget = useObservedQueenSchedule &&
            (queenSchedule.Cycle != 1 || queenSchedule.OpeningQueenConfirmed)
            ? XaiverBatteryPlanner.StandardOddQueenTarget(queenSchedule.Cycle, queenSchedule.OffWindowSpends, robotWindow) : 0;
        var firstTransition = queenSchedule.Cycle == 1 && offWindowTarget == 90;
        var canDelayExcavator = firstTransition
            ? excavatorRemaining <= 0 || excavatorRemaining > nextGcd + gcdSeconds + .25f
            : excavatorRemaining > nextGcd + gcdSeconds + .25f &&
              IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, nextGcd);
        var offWindowExactCombo = level >= 96 && !gauge.IsOverheated && !reassembled && !fullMetalNow &&
            XaiverBatteryPlanner.CanFillExactOddQueenWithCombo(offWindowTarget, gauge.Battery,
                CanCleanShot(manager, level, nextGcd), canDelayExcavator) &&
            (!firstTransition || XaiverBatteryPlanner.CanRefillAfterFirstTransitionCombo(
                ReadBatteryInputs(manager, player, gauge, level, robotWindow, gcdSeconds, nextGcd, 10, freeHeatSeconds, tools)));
        var exactCombo = (cleanCompletesBattery || offWindowExactCombo) &&
            !resumeFullMetalAfterBattery && !fullMetalPending && (!fullMetalNow || deferFullMetalForBattery);
        var preferQuickSaw = XaiverMachinistLivePolicy.PreferQuickSaw(Plugin.MachinistQuickOptions, opening,
            gauge.IsOverheated, reassembled, exactCombo || fillBeforeQueen, fullMetalPending, fullMetalSeconds, wildfire.Phase);
        var prioritizeOpeningSaw = XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(
            Plugin.MachinistQuickOptions, openerStep, openingSawUsed);
        var sawNext = (prioritizeOpeningSaw || preferQuickSaw) &&
            IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.ChainSaw, nextGcd);
        // Salvage a native combo finisher only ahead of a flexible Drill, never a
        // ready battery tool or an opener/burst action. Use the same choice in the battery preview.
        var saveExpiringClean = level >= 94 && !UseAreaTools && openerStep == XaiverMachinistOpener.Done &&
            !opening && !gauge.IsOverheated && !reassembled && !fullMetalReady && !fullMetalPending &&
            !fillBeforeQueen && wildfire.Phase == XaiverBurstPhase.Building && !wildfire.IsPreparing &&
            wildfire.SecondsToWindow > 2 * gcdSeconds && wildfireRemaining <= 0 && partyBuffSeconds <= 0 &&
            XaiverMachinistFiller.CanSaveExpiringClean(manager->Combo.Timer, nextGcd, gcdSeconds,
                gauge.Battery, tools.DrillCharges, tools.Drill) &&
            CanCleanShot(manager, level, nextGcd) &&
            !IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, nextGcd) &&
            !IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.ChainSaw, nextGcd) &&
            !IsToolReady(manager, "Hot Shot", "Air Anchor", secondsUntilGcd: nextGcd);
        nextBatteryGain = (exactCombo || saveExpiringClean) ? 10 : sawNext ? 20 : EstimateNextBatteryGain(manager, level, gauge.IsOverheated, fullMetalNow || fullMetalPending,
            nextGcd);
        var delayHyperchargeForBattery = false;
        var protectExcavator = XaiverMachinistLivePolicy.ShouldProtectExcavator(excavatorRemaining, nextGcd,
            excavatorRemaining > 0 && IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, nextGcd));
        var delayHyperchargeForTools = protectExcavator || XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(
            tools.Drill, tools.AirAnchor, tools.ChainSaw, tools.DrillCharges);
        firstRepeatHardTool = protectExcavator ||
            XaiverMachinistLivePolicy.ProtectsFirstRepeatDrill(tools.Drill, tools.DrillCharges, nextGcd);
        var transitionInputs = default(XaiverBatteryInputs);
        var horizonDue = level >= 80 && now >= nextBatteryHorizonCheck;
        if (level >= 80)
        {
            var input = ReadBatteryInputs(manager, player, gauge, level, robotWindow, gcdSeconds,
                nextGcd, nextBatteryGain, freeHeatSeconds, tools);
            // Reconcile the current overheat flag with what can actually be
            // ready at the next GCD. This only refines the existing overflow
            // signal; deployment still goes through the normal schedule/weave.
            if (useObservedQueenSchedule && queenSchedule.Cycle >= 2 && queenSchedule.OffWindowSpends < 2 &&
                wildfire.Phase == XaiverBurstPhase.Building && partyBuffSeconds <= 0 &&
                gauge.IsOverheated && !gauge.IsRobotActive && now >= queenPendingUntil &&
                !reassembled && !fullMetalReady && now >= barrelPendingUntil && now >= reassemblePendingUntil &&
                target.IsTargetable && target.CurrentHp > 0 && Plugin.Condition[ConditionFlag.InCombat] &&
                nextBatteryGain == 0 && gauge.Battery is 90 or 100)
            {
                var tool = XaiverBatteryPlanner.OverheatExitTool(input,
                    ReadOwnStatus(player, player.EntityId, OverheatedStatus));
                var verified = tool switch
                {
                    XaiverBatteryProducer.AirAnchor => SkillRow("Air Anchor") != 0 &&
                        IsToolReady(manager, "Hot Shot", "Air Anchor",
                            requiredRow: SkillRow("Air Anchor"), secondsUntilGcd: nextGcd),
                    XaiverBatteryProducer.ChainSaw => IsSawReadyForNextGcd(manager, level,
                        XaiverMachinistSawForm.ChainSaw, nextGcd),
                    XaiverBatteryProducer.Excavator => IsSawReadyForNextGcd(manager, level,
                        XaiverMachinistSawForm.Excavator, nextGcd),
                    _ => false,
                };
                if (verified)
                {
                    nextBatteryGain = 20;
                    input = input with { NextGain = nextBatteryGain };
                }
            }
            // Keep the current raid-buff context for deploying a Queen. Once her spend
            // is observed, use the actual next cooldown for planning the refill instead.
            var refillInputs = XaiverBatteryPlanner.NextCycleInputs(input, robotAnchorRecast,
                robotWindow.Phase == XaiverBurstPhase.Active,
                queenSpentInActiveBurst || gauge.IsRobotActive || now < justSpentQueenUntil);
            delayHyperchargeForBattery = !opening && !fullMetalNow && XaiverBatteryPlanner.ShouldDeferHypercharge(refillInputs);
            var activeBudget = robotWindow.Phase == XaiverBurstPhase.Active && !opening
                ? Math.Max(partyBuffSeconds, robotWindow.ActiveSeconds) : 0;
            transitionInputs = input;
            batteryPlan = XaiverBatteryPlanner.Forecast(input, activeBudget);
            if (horizonDue)
            {
                nextBatteryHorizonCheck = now + 350;
                var elapsedCombat = (now - (firstObservedWildfireAt > 0 ? firstObservedWildfireAt : startedAt)) / 1000f;
                // If this window's Queen is already deployed, forecast from the observed next recast,
                // rather than inventing a second summon in the current Wildfire window.
                batteryHorizon = XaiverBatteryPlanner.ForecastHorizon(refillInputs, elapsedCombat);
                nextQueenPlanNote = "";
                if (refillInputs.NextBurstSeconds is > 0 && XaiverBatteryPlanner.ForecastRefill(refillInputs) is { } refill)
                {
                    var route = refill.Producers;
                    var labels = System.Array.ConvertAll(route, step => step switch
                    {
                        XaiverBatteryProducer.AirAnchor => "空氣錨",
                        XaiverBatteryProducer.ChainSaw => "迴轉飛鋸",
                        XaiverBatteryProducer.Excavator => "掘地飛輪",
                        XaiverBatteryProducer.CleanShot => "熱狙擊彈",
                        _ => "",
                    });
                    var anchor = wildfire.Phase != XaiverBurstPhase.Unknown ? "野火" : "超荷準備";
                    var result = refill.SecondsToFull is float full ? $"約 {full:F1}s 達到 100 電" :
                        $"爆發前預估 {refill.BatteryBeforeBurst}/100 電";
                    nextQueenPlanNote = $"・{anchor}剩 {refillInputs.NextBurstSeconds:F1}s，{result}" +
                        (labels.Length == 0 ? "" : $"；預估 {refill.GcdsEvaluated} 個 GCD、{labels.Length} 次產電：{string.Join(" → ", labels)}");
                }
            }
        }
        else batteryPlan = default;
        confirmedFullQueenWindow = level >= 80 && !opening && repeatingBurst && !UseAreaTools &&
            XaiverMachinistLivePolicy.IsConfirmedFullQueenWindow(robotWindow, gauge.Battery, partyBuffSeconds);
        var imminentQueenOvercap = XaiverBatteryPlanner.ShouldSpendBeforeOverflow(gauge.Battery, batteryPlan);
        // Keep the cap observation through the Ready -> Building transition.
        if (gauge.Battery != 100 || gauge.IsRobotActive)
            queenReadyHeldAt = 0;
        else if (queenReadyHeldAt == 0)
            queenReadyHeldAt = now;
        rescueCappedQueen = level >= 80 && !opening && repeatingBurst && !UseAreaTools &&
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(robotWindow, gauge.Battery, imminentQueenOvercap,
                queenReadyHeldAt > 0 ? now - queenReadyHeldAt : 0);
        holdQueenForRaidBuff = level >= 80 && !opening && repeatingBurst && !UseAreaTools && !rescueCappedQueen &&
            XaiverMachinistLivePolicy.HoldRecurringQueen(robotWindow, observedRaidBuffInPull, partyBuffSeconds, gauge.Battery);
        BurstStatus = wildfire.Phase switch
        {
            XaiverBurstPhase.Active => $"野火剩 {wildfire.ActiveSeconds:F1} 秒",
            XaiverBurstPhase.Preparing => $"野火約 {wildfire.SecondsToWindow:F1} 秒就緒，準備爆發",
            XaiverBurstPhase.Ready => "野火已就緒，確認爆發前置",
            XaiverBurstPhase.Building => $"野火冷卻 {wildfire.SecondsToWindow:F1} 秒",
            _ => ""
        };
        if (excavatorRemaining > 0)
            BurstStatus += $" 掘地飛輪可用狀態剩 {excavatorRemaining:F1} 秒。";
        if (level >= 80)
        {
            BurstStatus += $" 電量 {gauge.Battery}/100・熱量 {gauge.Heat}/100";
            if (offWindowTarget != 0 && !CanDeployForQueenSchedule(robotWindow, gauge.Battery))
                BurstStatus += $"・過渡女王目標 {offWindowTarget} 電，下一輪預估回 {batteryPlan.RebuildBattery}/100 電";
            else if (XaiverBatteryPlanner.ShouldSpendBeforeOverflow(gauge.Battery, batteryPlan))
                BurstStatus += "・下一招會溢出，優先派女王";
            else if (holdQueenForRaidBuff && gauge.Battery >= 50)
                BurstStatus += "・女王保留：等待實際團輔／野火";
            else if (!opening && robotWindow.IsPreparing && gauge.Battery < 100)
                BurstStatus += "・保留電量給兩分鐘女王";
            if (batteryPlan.BatteryBeforeBurst == 100 && batteryPlan.HoldBattery < 100 && gauge.Battery < 100)
                BurstStatus += "・預估最後一個產電技能可補滿，等實際電量";
            BurstStatus += nextQueenPlanNote;
            if (delayHyperchargeForBattery)
                BurstStatus += "・先補足100電再開超荷";
            if (gauge.Battery >= 90 && batteryPlan.HasForecast && robotWindow.Phase == XaiverBurstPhase.Building)
                BurstStatus += $"・現在派出後預估回 {batteryPlan.RebuildBattery}/100 電";
            if (gauge.Battery > 80 && nextBatteryGain > 0)
                BurstStatus += $"・下一個技能預估 +{nextBatteryGain} 電";
            if (gauge.Battery >= 50 && queenNote.Length > 0)
                BurstStatus += $"・{queenNote}";
            if (batteryHorizon.Known && batteryHorizon.Windows > 0)
                BurstStatus += $"・至16分預估滿電 {batteryHorizon.FullWindows}/{batteryHorizon.Windows} 輪";
        }
        if (delayHyperchargeForTools && !gauge.IsOverheated && (freeHypercharge || gauge.Heat >= 50))
        {
            BurstStatus += "・超荷等待";
            if (protectExcavator) BurstStatus += $" 掘地飛輪即將到期（{excavatorRemaining:F1}秒）";
            if (XaiverMachinistLivePolicy.ToolDue(tools.Drill))
                BurstStatus += $" 鑽頭 {tools.Drill:F1}秒";
            if (XaiverMachinistLivePolicy.ToolDue(tools.AirAnchor))
                BurstStatus += $" {(level >= 76 ? "空氣錨" : "熱彈")} {tools.AirAnchor:F1}秒";
            if (XaiverMachinistLivePolicy.ToolDue(tools.ChainSaw))
                BurstStatus += $" 迴轉飛鋸 {tools.ChainSaw:F1}秒";
        }
        var fullMetalWaitNote = waitForNextWildfireBeforeFullMetal
            ? (wildfire.SecondsToWindow is > 0 ? $"保留給下一次野火（約 {wildfire.SecondsToWindow:F1} 秒）" : "等待野火實際生效")
            : waitForPartyBeforeFullMetal ? "等已在本場觀察過的團輔" : "";
        if (fullMetalWaitNote.Length != 0)
        {
            BurstStatus += $"・全金屬：{fullMetalWaitNote}";
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, FullMetalFieldRow, detail: fullMetalWaitNote);
        }
        if (doubleBurst.SecondsLeft(now) > 0)
            BurstStatus += $"・雙超荷 {doubleBurst.Confirmed}/2";
        if (partyBuffSeconds > 0)
            BurstStatus += $" 團隊增益最長剩 {partyBuffSeconds:F1} 秒。";
        if (gcdActive && !ordinaryEarly && !XaiverTeachingForecast.NextGcd(manager, adjustedSplit))
        {
            var cycle = currentCycle;
            var elapsed = currentElapsed;
            var remaining = XaiverTeachingForecast.WeaveRemaining(cycle - elapsed, manager->AnimationLock);
            if (XaiverMachinistLivePolicy.ObservedNewWeaponCycle(lastGcdElapsed, elapsed))
                weavesUsed = 0;
            lastGcdElapsed = elapsed;
            // Keep the cap for the final Heat Blast/Blazing Shot even after the status itself expires.
            var shortCycle = shortAcceptedCycle || XaiverWeaveBudget.IsShortCycle(cycle);
            var actualOverheatShot = shortAcceptedCycle || (gauge.IsOverheated && XaiverWeaveBudget.IsShortCycle(cycle));
            var animationLock = XaiverTeachingForecast.WeaveLock(manager->AnimationLock);
            var legalWeave = XaiverWeaveBudget.CanWeave(weavesUsed, remaining, shortCycle, animationLock, out var weaveCheck);
            var reserveReadyWildfire = !opening && repeatingBurst && !UseAreaTools && !gauge.IsOverheated &&
                wildfire.Phase == XaiverBurstPhase.Ready && now >= wildfirePendingUntil &&
                !protectComboFromHypercharge && (freeHypercharge || gauge.Heat >= 50) &&
                GetReadyAction(manager, "Wildfire", "Wildfire", targetId, false) != 0;
            // A one-weave exception only. Do not alter the GCD schedule, resource
            // dump gate or future Queen state when the native submission fails.
            int? transitionRefill = null;
            if (legalWeave && !shortCycle && useObservedQueenSchedule && imminentQueenOvercap &&
                !reserveReadyWildfire && !holdQueenForRaidBuff && !CanDeployForQueenSchedule(robotWindow, gauge.Battery) &&
                wildfire.Phase == XaiverBurstPhase.Building && partyBuffSeconds <= 0 &&
                !gauge.IsRobotActive && now >= queenPendingUntil && now >= justSpentQueenUntil &&
                !gauge.IsOverheated && !reassembled && !fullMetalReady &&
                now >= barrelPendingUntil && now >= reassemblePendingUntil && now >= hyperchargePendingUntil &&
                target.IsTargetable && target.CurrentHp > 0 && Plugin.Condition[ConditionFlag.InCombat] &&
                Plugin.AllowsSkill(RookRow, QueenRow))
                transitionRefill = XaiverBatteryPlanner.TransitionOverflowRefill(queenSchedule, transitionInputs,
                    ReadEnabledRecast(manager, "Barrel Stabilizer"));
            var queenFirst = level >= 80 && XaiverMachinistLivePolicy.QueenOwnsInitialWeave(legalWeave, openQueen,
                transitionRefill.HasValue || IsLiveQueenPriority(robotWindow, gauge.Battery, opening), reserveReadyWildfire);
            var overheatCheck = XaiverWeaveCheck.InvalidTiming;
            if (legalWeave && !actualOverheatShot && XaiverJobUtilityWeave.Find(manager, player, target) is { } utility)
            {
                if (SubmitAction(manager, utility.Row, utility.Name, utility.Target))
                {
                    weavesUsed++;
                    nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
                    return;
                }
                if (Plugin.IsTraining) return;
            }
            if (legalWeave && !actualOverheatShot && !gauge.IsOverheated &&
                XaiverPartyMitigationWeave.TryUse(manager, player, legalWeave, now))
            {
                weavesUsed++;
                nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
                return;
            }
            if (legalWeave && !actualOverheatShot && !gauge.IsOverheated &&
                // An armed typed event plan is the only mitigation owner. Do not
                // spend the same Tactician early or substitute the legacy HP route.
                !(Plugin.TimelinePlayback.IsArmed && Plugin.TimelinePlayback.Plan?.HasNativePartyRaidwideIntents == true) &&
                !XaiverPartyMitigationWeave.HasActiveAcceptedGigaflare(player,now) &&
                (Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.AutoMitigation) != 0 &&
                XaiverMachinistLivePolicy.MayUseTactician(level, player.CurrentHp, player.MaxHp,
                    player.StatusList.Any(status => (status.StatusId is 1951 or 1934 or 1826) && status.RemainingTime > 0)) &&
                TryUse(manager, "Tactician", "Tactician", NoExplicitTarget, requiredRow: XaiverMachinistLivePolicy.TacticianRow))
            {
                weavesUsed++;
                return;
            }
            // AE 1.7.1 parity: do not let ordinary preparations consume the
            // last legal weave while the observed Wildfire cooldown is about to
            // finish. Existing safety/mitigation has already run. Never predict
            // a future permission window from an armed timeline or reserve over
            // a protected tool, expiring proc, immediate battery cap, or opener.
            var imminentPairEligible = !opening && repeatingBurst && !UseAreaTools &&
                level >= 45 && !Plugin.TimelinePlayback.IsArmed && !gauge.IsOverheated &&
                wildfireRemaining == 0 && now >= wildfirePendingUntil && now >= hyperchargePendingUntil &&
                !reassembled && !fullMetalReady && !delayHyperchargeForTools && !delayHyperchargeForBattery &&
                !protectComboFromHypercharge &&
                !imminentQueenOvercap && HasEnabledOverheatShot(level) &&
                (gauge.Heat >= 50 || freeHeatSeconds >= remaining + .5f) &&
                target.IsTargetable && target.CurrentHp > 0 &&
                GetReadyAction(manager, "Hypercharge", "Hypercharge", NoExplicitTarget, false) != 0;
            if (XaiverMachinistLivePolicy.ReserveImminentWildfireWeave(wildfireRecast,
                remaining, weavesUsed, legalWeave, shortCycle, imminentPairEligible))
            {
                BurstStatus += "・保留即將就緒的野火插技，不延後武器技。";
                return;
            }
            var damageChargeAllowed = !legalWeave && actualOverheatShot;
            if ((queenFirst &&
                    TryDeployRobot(manager, gauge, level, now, robotWindow, opening, partyBuffSeconds, fullMetalNow, transitionRefill)) ||
                (legalWeave && TryWeave(manager, player.GameObjectId, gauge, level, remaining, now, wildfireRemaining, freeHypercharge,
                    fullMetalReady && !waitForWildfireEnd, fullMetalSeconds, gcdSeconds, reassembled, wildfire, partyBuffSeconds, shortCycle, freeHeatSeconds,
                    robotWindow, opening, delayHyperchargeForBattery, delayHyperchargeForTools, protectComboFromHypercharge, out damageChargeAllowed)) ||
                (damageChargeAllowed &&
                    (!actualOverheatShot || (overheatCheck = XaiverMachinistLivePolicy.CheckOverheatDamageWeave(
                        weavesUsed, remaining, animationLock)) == XaiverWeaveCheck.Allowed) &&
                    TryBestDamageCharge(manager, level, wildfire, partyBuffSeconds, gauge.IsOverheated || actualOverheatShot)))
            {
                weavesUsed++;
                nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            }
            else
            {
                var check = legalWeave || (actualOverheatShot && overheatCheck == XaiverWeaveCheck.Allowed)
                    ? XaiverWeaveCheck.Allowed
                    : actualOverheatShot && overheatCheck != XaiverWeaveCheck.InvalidTiming ? overheatCheck : weaveCheck;
                BurstStatus += check switch
                {
                    XaiverWeaveCheck.Allowed => "・插技窗口可用，本次未送出技能",
                    XaiverWeaveCheck.ShortCycleLimit => "・短公冷已插一次",
                    XaiverWeaveCheck.CycleLimit => "・本次公冷已插兩次",
                    XaiverWeaveCheck.AnimationLock => "・等待動畫鎖解除",
                    XaiverWeaveCheck.WouldClipGcd => "・剩餘窗口不足，保留下一個 GCD",
                    _ => "・插技計時資料未就緒"
                };
            }
            return;
        }
        // Excavator and Full Metal Field are exact status-owned transformed rows. Their
        // native job identity does not qualify for the shared ordinary early queue.
        // Do not let a speculative filler steal their real GCD: wait only for the
        // present GCD to end, then re-run the original priority path unchanged.
        if (ordinaryEarly && XaiverMachinistLivePolicy.ReserveCommittedGcdForNativeReady(ordinaryEarly,
            ReadSawForm(manager, level) == XaiverMachinistSawForm.Excavator &&
                XaiverBatteryPlanner.ExcavatorSurvivesToGcd(excavatorRemaining, nextGcd) &&
                IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, 0),
            !waitForWildfireEnd && fullMetalSeconds > nextGcd + .12f &&
                XaiverMachinistLivePolicy.CanUseFullMetal(level, fullMetalNow, gauge.IsOverheated, reassembled) &&
                IsToolReady(manager, "Barrel Stabilizer", "Full Metal Field", requiredRow:FullMetalFieldRow)))
            return;
        if (!ordinaryEarly)
        {
            weavesUsed = 0;
            lastGcdElapsed = 0;
            shortAcceptedCycle = false;
        }

        if (gauge.IsOverheated && level >= 35)
        {
            if (XaiverMachinistLivePolicy.IsExcavatorExpiring(excavatorRemaining, true) &&
                TrySawTool(manager, level, XaiverMachinistSawForm.Excavator))
            {
                overheatShotUnavailableSince = 0;
                return;
            }
            var preferArea = UseAreaOverheat(level);
            if ((preferArea && TryUse(manager, "Auto Crossbow", "Auto Crossbow", targetId)) ||
                TryUse(manager, "Heat Blast", "Blazing Shot", targetId))
            {
                shortAcceptedCycle = true;
                overheatShotUnavailableSince = 0;
                return;
            }

            // Give a delayed native shot row a short chance to settle, but don't idle through
            // all of Overheat if the game keeps rejecting it. The fallback still uses native checks.
            if (HasEnabledOverheatShot(level))
            {
                if (overheatShotUnavailableSince == 0) overheatShotUnavailableSince = now;
                if (Plugin.IsTraining || XaiverMachinistLivePolicy.ShouldWaitForOverheatShot(now - overheatShotUnavailableSince))
                    return;
            }
        }
        else overheatShotUnavailableSince = 0;

        // Resume at the next legal GCD, not after Queen's native receipt.
        // Existing Wildfire/Overheat/Reassemble checks still own eligibility.
        if (resumeFullMetalAfterBattery && !waitForWildfireEnd &&
            XaiverMachinistLivePolicy.CanUseFullMetal(level, fullMetalNow, gauge.IsOverheated, reassembled) &&
            TryUse(manager, "Barrel Stabilizer", "Full Metal Field", targetId, requiredRow: FullMetalFieldRow))
        {
            resumeFullMetalAfterBattery = false;
            return;
        }

        // If the known next GCD would spill, a ready non-generator can create one more
        // weave opportunity. Never delay damage repeatedly or override a disabled Queen.
        if (level >= 80 && !gauge.IsRobotActive && now >= queenPendingUntil && !postponedBatteryTool &&
            CanDeployForQueenSchedule(robotWindow, gauge.Battery) &&
            XaiverBatteryPlanner.ShouldSpendBeforeOverflow(gauge.Battery, batteryPlan) &&
            openerStep == XaiverMachinistOpener.Done &&
            ResolveAction(manager, "Rook Autoturret", "Automaton Queen", QueenRow) != 0 &&
            ((level >= 58 && TryUse(manager, "Drill", "Drill", targetId, charged: level >= 94)) ||
             (UseAreaTools && TryUse(manager, "Spread Shot", "Scattergun", targetId))))
        {
            postponedBatteryTool = true;
            queenNote = "先用不加電的技能，保留一次插技";
            return;
        }

        // The read-only planner may attach after entering combat or before Wildfire's timer is readable.
        // Do not let the generic tool priority promote Chain Saw above a ready standard first tool.
        if (Plugin.IsTraining && XaiverMachinistLivePolicy.TeachingPrefersOpeningAirAnchor(
                Plugin.MachinistQuickOptions, level, UseAreaTools, Plugin.Condition[ConditionFlag.InCombat],
                Plugin.ObservedCombatElapsed(player.GameObjectId, now), gauge.IsOverheated, gauge.Battery, gauge.Heat))
        {
            var teachingAirAnchor = GetReadyAction(manager, "Hot Shot", "Air Anchor", targetId, charged: false);
            if (teachingAirAnchor != 0)
            {
                SubmitAction(manager, teachingAirAnchor, "Air Anchor", targetId);
                return;
            }
        }
        if (TryOpeningTool(manager, level, now))
            return;
        // Wildfire confirmation gates Full Metal, not every native-ready weaponskill.
        if (exactCombo && TryUse(manager, "Clean Shot", "Heated Clean Shot", targetId))
        {
            if (deferFullMetalForBattery) resumeFullMetalAfterBattery = true;
            return;
        }
        if (fillBeforeQueen && TryBatteryToolBeforeQueen(manager, level))
            return;
        if (XaiverMachinistLivePolicy.IsExcavatorExpiring(excavatorRemaining, false) &&
            TrySawTool(manager, level, XaiverMachinistSawForm.Excavator))
            return;
        if (preferQuickSaw && TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw))
            return;
        // Preserve alignment if the player manually prepared both procs before Wildfire.
        if (reassembled && fullMetalReady && wildfire.IsPreparing && TryDamageTool(manager, level, nextGcd))
            return;
        if (!resumeFullMetalAfterBattery &&
            XaiverMachinistLivePolicy.CanUseFullMetal(level, fullMetalNow, gauge.IsOverheated, reassembled) &&
            TryUse(manager, "Barrel Stabilizer", "Full Metal Field", targetId, requiredRow: FullMetalFieldRow))
            return;

        // Spend Reassemble on a direct-hit tool, not Bioblaster.
        if (reassembled && TryDamageTool(manager, level, nextGcd))
            return;
        if (!reassembled && UseAreaTools &&
            (TrySawTool(manager, level, XaiverMachinistSawForm.Excavator) ||
             TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw)))
            return;
        if (!reassembled && XaiverMachinistLivePolicy.CanApplyBioblaster(UseAreaTools, level,
                ReadOwnStatus(target, player.EntityId, BioblasterStatus) != 0, now < bioblasterPendingUntil) &&
            TryUse(manager, "Bioblaster", "Bioblaster", targetId, charged: level >= 94))
        {
            bioblasterPendingUntil = now + StatusConfirmationMilliseconds;
            return;
        }
        if (firstRepeatWindow && !UseAreaTools && level >= 68 && doubleBurst.Confirmed == 1 &&
            doubleBurst.SecondsLeft(now) > 0 && !gauge.IsOverheated && !freeHypercharge &&
            !firstRepeatHardTool && !reassembled && !fullMetalReady &&
            XaiverMachinistLivePolicy.HasTimeForHeatBridge(gauge.Heat,
                Math.Max(partyBuffSeconds, doubleBurst.SecondsLeft(now)), gcdSeconds) &&
            TryHeatBridge(manager, split))
            return;
        if (saveExpiringClean && TryUse(manager, "Clean Shot", "Heated Clean Shot", targetId))
            return;
        if (!reassembled && TryDamageTool(manager, level, nextGcd))
            return;
        if (XaiverMachinistLivePolicy.PreferAreaFiller(UseAreaTools, level) &&
            TryUse(manager, "Spread Shot", "Scattergun", targetId))
            return;

        // Tools may intervene without breaking the game's combo. A rejected continuation is not
        // evidence that the combo ended: read the native state again on the next normal poll.
        var filler = XaiverMachinistFiller.Next(level, manager->Combo.Timer, manager->Combo.Action,
            split, SkillRow("Heated Split Shot"), SkillRow("Slug Shot"), SkillRow("Heated Slug Shot"));
        if (filler != XaiverMachinistFillerStep.Split)
        {
            var (root, upgrade) = filler == XaiverMachinistFillerStep.Clean
                ? ("Clean Shot", "Heated Clean Shot") : ("Slug Shot", "Heated Slug Shot");
            if (TryUse(manager, root, upgrade, targetId)) return;

            // Only an explicit job/timeline switch should allow the existing starter fallback.
            // A recast, native refusal, transient row or training preview must not send a second GCD.
            var baseRow = SkillRow(root);
            var adjusted = baseRow == 0 ? 0u : manager->GetAdjustedActionId(baseRow);
            var disabled = Plugin.SavedJobOptionConfiguration?.DisabledSkillsByJob;
            bool Enabled(uint row) => row != 0 && XaiverTimelineJobControls.EffectiveSkill(31, row,
                XaiverSkillSwitches.Allows(disabled, 31, row));
            if (!XaiverMachinistFiller.CanRestartAfterRejection(baseRow, SkillRow(upgrade), adjusted,
                    Enabled(baseRow), Enabled(adjusted)))
            {
                if (!Plugin.IsTraining) Status = $"機工士：等待連擊續段「{UiZhTw.Label(root)}」。";
                return;
            }
        }
        if (TryUse(manager, "Split Shot", "Heated Split Shot", targetId) || Plugin.IsTraining) return;
        var starter = ResolveAction(manager, "Split Shot", "Heated Split Shot", 0);
        Status = starter == 0 ? "機工士：分裂彈未開啟，或遊戲回傳的技能形態尚未驗證。" :
            $"機工士：分裂彈未送出（遊戲判定 {manager->GetActionStatus(ActionType.Action, starter, targetId)}）。";
    }

    private unsafe bool TryHeatBridge(ActionManager* manager, uint split)
    {
        // One native-validated combo GCD; never pre-credit Heat or replace an urgent tool.
        if (manager->Combo.Timer > 0 && manager->Combo.Action != 0)
        {
            var previous = manager->Combo.Action;
            if (previous == SkillRow("Slug Shot") || previous == SkillRow("Heated Slug Shot"))
                return TryUse(manager, "Clean Shot", "Heated Clean Shot", targetId);
            if (previous == split || previous == SkillRow("Heated Split Shot"))
                return TryUse(manager, "Slug Shot", "Heated Slug Shot", targetId);
        }
        return TryUse(manager, "Split Shot", "Heated Split Shot", targetId);
    }

    private unsafe bool TryOpeningTool(ActionManager* manager, int level, long now)
    {
        if (openerStep == XaiverMachinistOpener.Done) return false;
        // Only a native acceptance changes the opener. If the saw is unavailable,
        // try the original first tool in the same GCD instead of idling.
        if (XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(Plugin.MachinistQuickOptions, openerStep, openingSawUsed))
        {
            if (TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw))
            {
                openingSawUsed = true;
                return true;
            }
            if (Plugin.IsTeachingProbe && Plugin.TeachingPreviewSuggestion.ProposedThisFrame)
                return true;
            if (Plugin.IsTraining &&
                Plugin.TrainingHint.Read(Environment.TickCount64) is { Row: ChainSawRow } hint && hint.Tick >= now)
                return true;
        }
        var accepted = openerStep switch
        {
            XaiverMachinistOpener.AirAnchor => TryUse(manager, "Hot Shot", "Air Anchor", targetId),
            XaiverMachinistOpener.Drill => TryUse(manager, "Drill", "Drill", targetId, charged: true),
            XaiverMachinistOpener.ChainSaw => TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw),
            XaiverMachinistOpener.Excavator => TrySawTool(manager, level, XaiverMachinistSawForm.Excavator),
            _ => false
        };
        if (Plugin.IsTeachingProbe && Plugin.TeachingPreviewSuggestion.ProposedThisFrame)
            return true;
        if (openerStep == XaiverMachinistOpener.Excavator)
        {
            if (accepted) openerExcavatorAt = now;
            else
            {
                if (openerToolBlockedAt == 0) openerToolBlockedAt = now;
                var chainSawRecentlySent = chainSawPendingUntil != 0 &&
                    now - (chainSawPendingUntil - StatusConfirmationMilliseconds) is >= 0 and <= 3500;
                if (XaiverMachinistLivePolicy.WaitForOpenerExcavator(openerStep,
                    Plugin.AllowsSkill(ChainSawRow, ExcavatorRow),
                    chainSawRecentlySent || excavatorRemaining > 0, now - openerToolBlockedAt))
                    return true;
            }
        }
        // Disabled or truly unavailable steps fall back without freezing the rotation.
        openerToolBlockedAt = 0;
        openerStep = XaiverMachinistLivePolicy.AdvanceOpener(openerStep, accepted, openingSawUsed);
        return accepted;
    }

    private unsafe bool TryBatteryToolBeforeQueen(ActionManager* manager, int level)
    {
        if (TrySawTool(manager, level, XaiverMachinistSawForm.Excavator) ||
            TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw) ||
            TryUse(manager, "Hot Shot", "Air Anchor", targetId))
            return true;
        return !UseAreaTools && level >= 26 && manager->Combo.Timer > 0 && manager->Combo.Action != 0 &&
            (manager->Combo.Action == SkillRow("Slug Shot") || manager->Combo.Action == SkillRow("Heated Slug Shot")) &&
            TryUse(manager, "Clean Shot", "Heated Clean Shot", targetId);
    }

    private unsafe bool TryDamageTool(ActionManager* manager, int level, float nextGcd)
    {
        if (TrySawTool(manager, level, XaiverMachinistSawForm.Excavator)) return true;
        if (TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw)) return true;
        if (level >= 4 && TryUse(manager, "Hot Shot", "Air Anchor", targetId)) return true;
        // A ready Drill must not consume the early queue if Air Anchor's
        // independent recast is proven to finish by the actual GCD. Re-evaluate
        // normally when the GCD ends; this never submits a speculative tool.
        if (ReserveAirAnchorBeforeDrill(manager, level, nextGcd)) return true;
        return level >= 58 && TryUse(manager, "Drill", "Drill", targetId, charged: level >= 94);
    }

    private unsafe bool ReserveAirAnchorBeforeDrill(ActionManager* manager, int level, float nextGcd)
    {
        if (!XaiverOrdinaryGcdQueue.Active || level < 76 || nextGcd is not (> 0 and <= .5f) ||
            Plugin.JobGauges.Get<MCHGauge>().Battery > 80 ||
            Plugin.ObjectTable.SearchById(targetId) is not IBattleNpc enemy ||
            !XaiverPveTarget.CanDamage(enemy) ||
            ResolveAction(manager, "Hot Shot", "Air Anchor", AirAnchorRow) != AirAnchorRow ||
            !XaiverNativeHostileRange.Allows(AirAnchorRow, targetId) ||
            !XaiverNativeHostileRange.OrdinaryGcdAllows(AirAnchorRow, targetId))
            return false;
        var anchor = ReadWeaponToolRecast(manager, AirAnchorRow);
        return anchor is > 0 && XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(anchor.Value, nextGcd) &&
            IsToolReady(manager, "Hot Shot", "Air Anchor", requiredRow: AirAnchorRow, secondsUntilGcd: nextGcd) &&
            IsToolReady(manager, "Drill", "Drill", charged: level >= 94, secondsUntilGcd: nextGcd);
    }

    private unsafe bool ProtectComboFromHypercharge(ActionManager* manager, int level, float nextGcd)
    {
        if (level < 35 || UseAreaTools ||
            Plugin.ObjectTable.SearchById(targetId) is not IBattleNpc enemy || !XaiverPveTarget.CanDamage(enemy) ||
            !XaiverMachinistFiller.ComboWouldExpireDuringHypercharge(manager->Combo.Timer, nextGcd))
            return false;
        var filler = XaiverMachinistFiller.Next(level, manager->Combo.Timer, manager->Combo.Action,
            SkillRow("Split Shot"), SkillRow("Heated Split Shot"), SkillRow("Slug Shot"), SkillRow("Heated Slug Shot"));
        if (filler == XaiverMachinistFillerStep.Split) return false;
        var (root, upgrade) = filler == XaiverMachinistFillerStep.Clean
            ? ("Clean Shot", "Heated Clean Shot") : ("Slug Shot", "Heated Slug Shot");
        var action = ResolveAction(manager, root, upgrade, 0);
        return action != 0 && XaiverNativeHostileRange.OrdinaryGcdAllows(action, targetId) &&
            IsToolReady(manager, root, upgrade, secondsUntilGcd: nextGcd);
    }

    private unsafe XaiverMachinistSawForm ReadSawForm(ActionManager* manager, int level)
    {
        if (!skills.TryGetValue("Chain Saw", out var parent) || parent != ChainSawRow)
            return XaiverMachinistSawForm.None;
        var adjusted = manager->GetAdjustedActionId(parent);
        var now = Environment.TickCount64;
        return XaiverMachinistLivePolicy.ResolveSawForm(level, adjusted == ChainSawRow, adjusted == ExcavatorRow,
            excavatorRemaining, now < chainSawPendingUntil, now < excavatorPendingUntil);
    }

    private unsafe bool TrySawTool(ActionManager* manager, int level, XaiverMachinistSawForm wanted)
    {
        if (wanted == XaiverMachinistSawForm.None || ReadSawForm(manager, level) != wanted) return false;
        var row = wanted == XaiverMachinistSawForm.Excavator ? ExcavatorRow : ChainSawRow;
        var label = wanted == XaiverMachinistSawForm.Excavator ? "Excavator" : "Chain Saw";
        // The upgraded weaponskill replaces the hotbar slot but has its own native readiness.
        // Do not infer that it is cooling down from the parent button's recast.
        if (!skills.TryGetValue(label, out var verified) || verified != row ||
            !Plugin.AllowsSkill(ChainSawRow, row) ||
            // A normal shared GCD may be queued early only after the existing queue
            // checks this exact saw row, its own recast, target and permissions.
            // Outside that scope, keep the original fully ready native gate.
            (!XaiverTeachingForecast.Ready(manager, row, targetId) &&
                manager->GetActionStatus(ActionType.Action, row, targetId) != 0) ||
            !SubmitAction(manager, row, label, targetId))
            return false;

        var confirmedBy = Environment.TickCount64 + StatusConfirmationMilliseconds;
        if (wanted == XaiverMachinistSawForm.Excavator)
        {
            excavatorPendingUntil = confirmedBy;
        }
        else if (level >= 96) chainSawPendingUntil = confirmedBy;
        return true;
    }

    private unsafe bool IsSawReadyForNextGcd(ActionManager* manager, int level, XaiverMachinistSawForm wanted,
        float secondsUntilGcd = 0) =>
        ReadSawForm(manager, level) == wanted && IsToolReady(manager, "Chain Saw", "Excavator",
            requiredRow: wanted == XaiverMachinistSawForm.Excavator ? ExcavatorRow : ChainSawRow,
            secondsUntilGcd: secondsUntilGcd);

    private unsafe bool TryWeave(ActionManager* manager, ulong playerId, MCHGauge gauge, int level,
        float remaining, long now, float wildfireRemaining, bool freeHypercharge, bool fullMetalReady,
        float fullMetalSeconds, float gcdSeconds, bool reassembled,
        XaiverBurstForecast wildfire, float partyBuffSeconds, bool shortCycle, float freeHeatSeconds,
        XaiverBurstForecast robotWindow, bool opening, bool delayHyperchargeForBattery, bool delayHyperchargeForTools,
        bool protectComboFromHypercharge, out bool damageChargeAllowed)
    {
        // A held or rejected priority action is not permission to consume its window.
        damageChargeAllowed = false;
        var preparingOpeningTools = openerStep != XaiverMachinistOpener.Done;
        var recurringWindow = !opening && repeatingBurst && !UseAreaTools;
        var canWildfire = !preparingOpeningTools && !UseAreaTools && level >= 45 && wildfireRemaining == 0 &&
            GetReadyAction(manager, "Wildfire", "Wildfire", targetId, false) != 0;
        var pairedNativeReady = recurringWindow && canWildfire && now >= wildfirePendingUntil &&
            !gauge.IsOverheated && !protectComboFromHypercharge && (freeHypercharge || gauge.Heat >= 50);
        var barrelRecast = ReadEnabledRecast(manager, "Barrel Stabilizer");
        var fullMetalEnabled = FullMetalEnabled();
        var barrelCanSubmit = barrelRecast == 0 &&
            GetReadyAction(manager, "Barrel Stabilizer", "Barrel Stabilizer", NoExplicitTarget, false, BarrelStabilizerRow) != 0;
        var preparingFullMetal = XaiverMachinistLivePolicy.ShouldPrepareFullMetal(wildfire, level, UseAreaTools,
            fullMetalEnabled, fullMetalReady, gauge.IsOverheated, freeHypercharge,
            barrelCanSubmit || barrelRecast is > 0 ? barrelRecast : null);
        // Optional Full Metal preparation must not consume a ready, fully paired Wildfire weave.
        if (preparingFullMetal &&
            XaiverMachinistLivePolicy.PrioritizePairedWildfireOverFullMetal(
                pairedNativeReady && !reassembled && !delayHyperchargeForTools &&
                HasEnabledOverheatShot(level) &&
                GetReadyAction(manager, "Hypercharge", "Hypercharge", NoExplicitTarget, false) != 0, remaining) &&
            TryApplyWildfire(manager, now))
            return true;
        // If the paired slot is not ready, set up the observed proc as usual.
        if (preparingFullMetal && XaiverMachinistLivePolicy.CanPrioritizeBarrel(openerStep) &&
            now >= barrelPendingUntil && barrelRecast == 0 &&
            TryUse(manager, "Barrel Stabilizer", "Barrel Stabilizer", NoExplicitTarget, requiredRow: BarrelStabilizerRow))
        {
            barrelPendingUntil = now + StatusConfirmationMilliseconds;
            return true;
        }
        var toolNext = IsDamageToolReadyForNextGcd(manager, level, remaining);
        bool CleanBackup()=>openerStep == XaiverMachinistOpener.Done &&
            XaiverMachinistCleanReassembleNative.Eligible(manager, skills, targetId, level, AreaMode, remaining, now,weavesUsed,shortCycle,
                ()=>IsDamageToolReadyForNextGcd(manager,level,remaining), ()=>CanCleanShot(manager,level,remaining));
        if (!pairedNativeReady && !fullMetalReady && XaiverMachinistLivePolicy.CanPrepareTool(level, gauge.IsOverheated,
            reassembled, now < reassemblePendingUntil, toolNext || CleanBackup()) &&
            TryPrepareTool(manager, level, now, remaining, avoidOvercapOnly: true, recheck:toolNext?null:CleanBackup))
            return true;
        if (openerStep == XaiverMachinistOpener.Excavator && !reassembled && now >= reassemblePendingUntil &&
            IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, remaining) &&
            TryPrepareTool(manager, level, now, remaining, avoidOvercapOnly: false))
            return true;

        var waitingForBarrel = fullMetalEnabled && now < barrelPendingUntil && !fullMetalReady;
        var hasOverheatShot = HasEnabledOverheatShot(level);
        var canOpenWildfire = !delayHyperchargeForTools && !protectComboFromHypercharge && hasOverheatShot && level >= 100 && fullMetalReady && (freeHypercharge || gauge.Heat >= 50) && !reassembled;
        var nextHeat = fullMetalReady || IsDamageToolReadyForNextGcd(manager, level, remaining) ? 0 : (UseAreaTools ? 10 : 5);
        var preserveForBurst = XaiverMachinistLivePolicy.ShouldReserveHypercharge(wildfire, gauge.Heat, freeHeatSeconds, nextHeat) ||
            !UseAreaTools && HasEnabledOverheatShot(level) && XaiverMachinistLivePolicy.ShouldBankHeatForDouble(
                wildfire, gauge.Heat, freeHeatSeconds, barrelRecast, repeatingBurst) ||
            !UseAreaTools && XaiverMachinistLivePolicy.ReserveResource(Plugin.MachinistQuickOptions,
                wildfire, opening, gauge.Heat, nextHeat) &&
                (!freeHypercharge || freeHeatSeconds > wildfire.SecondsToWindow.GetValueOrDefault() + .5f);
        var trackingRecurringPair = !UseAreaTools && doubleBurst.SecondsLeft(now) > 0;
        var firstRepeatSecond = trackingRecurringPair &&
            doubleBurst.CanPrioritizeFirstRepeatSecond(now, partyBuffSeconds, remaining, firstRepeatHardTool);
        var recurringPairSlot = trackingRecurringPair && doubleBurst.Confirmed < 2 &&
            (doubleBurst.CanFitFullSequence(now, remaining) || firstRepeatSecond);
        var yieldOrdinaryToolsForSecond = firstRepeatSecond || recurringPairSlot &&
            doubleBurst.CanYieldOrdinaryToolsForObservedSecond(now, partyBuffSeconds, remaining, firstRepeatHardTool);
        var yieldFullMetalForSecond = firstRepeatSecond && fullMetalReady &&
            XaiverMachinistLivePolicy.CanYieldFullMetalForSecondHypercharge(
                fullMetalSeconds, gcdSeconds, remaining,
                Math.Max(partyBuffSeconds, doubleBurst.SecondsLeft(now)));
        if (trackingRecurringPair && doubleBurst.Confirmed == 1 && !gauge.IsOverheated)
            BurstStatus += gauge.Heat < 50 && !freeHypercharge ? $"・第二次超荷：熱量 {gauge.Heat}/50" :
                delayHyperchargeForTools && !yieldOrdinaryToolsForSecond ? "・第二次超荷：保留即將溢出或到期的工具" :
                !recurringPairSlot ? "・第二次超荷：插技或爆發剩餘時間不足" :
                fullMetalReady && !yieldFullMetalForSecond ? "・第二次超荷：優先保留即將到期的全金屬爆發" : "";
        // A projected Queen fill must not veto a feasible recurring pair. Actual imminent
        // battery overflow is still handled by the safety-priority Queen above.
        var canHypercharge = (!delayHyperchargeForTools || yieldOrdinaryToolsForSecond) &&
            !protectComboFromHypercharge &&
            (!delayHyperchargeForBattery || recurringPairSlot) && (!trackingRecurringPair || recurringPairSlot) &&
            !preparingOpeningTools && !reassembled &&
            hasOverheatShot && (!fullMetalReady || yieldFullMetalForSecond) &&
            (!preserveForBurst || firstRepeatSecond) && !waitingForBarrel &&
            now >= hyperchargePendingUntil && doubleBurst.CanStart(now) &&
            (!preparingFullMetal || gauge.Heat >= 90) &&
            XaiverMachinistLivePolicy.CanSpendHeat(level, gauge.Heat, gauge.IsOverheated, freeHypercharge) &&
            GetReadyAction(manager, "Hypercharge", "Hypercharge", NoExplicitTarget, false) != 0;

        var decision = XaiverMachinistLivePolicy.SelectBurstWeave(UseAreaTools, level, gauge.Heat,
            gauge.IsOverheated, remaining, canWildfire, canHypercharge,
            now < wildfirePendingUntil, wildfireRemaining, freeHypercharge,
            canOpenWildfire, preparingFullMetal || waitingForBarrel, preserveForBurst,
            quickBurst: (Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.QuickBurst) != 0,
            standardOpener: opening && openerExcavatorAt > 0,
            recurringWindow: recurringWindow);
        // The final eligible slot is for confirmed pairing, not ordinary Queen or damage charges.
        if (recurringWindow && decision == XaiverMachinistBurstDecision.ApplyWildfire)
            return TryApplyWildfire(manager, now);
        // Keep the original native paired pre-Wildfire slot. The second mode
        // requires an observed first Wildfire; generic party buffs cannot count it.
        var pairedMedicineReady = canWildfire && (canHypercharge || canOpenWildfire) &&
            decision == XaiverMachinistBurstDecision.HoldWeave && now >= wildfirePendingUntil &&
            !preparingFullMetal && !waitingForBarrel && !preserveForBurst;
        if (!gauge.IsOverheated && !preparingOpeningTools && !reassembled && !Plugin.IsTraining &&
            !UseAreaTools && Plugin.Condition[ConditionFlag.InCombat] &&
            (Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.BurstMedicine) != 0 &&
            Plugin.GetBurstMedicineConfiguration() is { } medicineConfig &&
            XaiverMachinistMedicine.IsAutomaticEnabled(31, medicineConfig) &&
            (XaiverMachinistMedicine.TimedDue(31,medicineConfig,medicineWindow,now,
                !preparingFullMetal&&!waitingForBarrel&&!preserveForBurst &&
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed!=0,shortCycle,remaining,true,false)) ||
             XaiverMachinistMedicine.CooldownDue(manager,31,medicineConfig,medicineWindow,now,
                !preparingFullMetal&&!waitingForBarrel&&!preserveForBurst &&
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed!=0,shortCycle,remaining,true,false)) ||
             XaiverMachinistMedicine.BurstMode(31,medicineConfig,medicineWindow) &&
                medicineWindow.MayPreparePairedWindow(now, medicineConfig.MedicineStartFor(31), pairedMedicineReady,
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0, shortCycle, remaining,
                    pairedMedicineReady, false))) &&
            TryBurstMedicine(manager, playerId, now))
        {
            XaiverMachinistMedicine.AcceptedWindow(31,medicineConfig,medicineWindow);
            return true;
        }
        if ((Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.WildfirePriority) != 0)
        {
            if (decision == XaiverMachinistBurstDecision.ApplyWildfire)
                return TryApplyWildfire(manager, now);
            if (decision == XaiverMachinistBurstDecision.HoldWeave && canWildfire &&
                (canHypercharge || canOpenWildfire))
                return false; // Preserve the slot instead of taking an optional charge or early robot.
        }

        if (!shortCycle && weavesUsed == 0 && (canWildfire || robotWindow.IsPreparing) &&
            XaiverWeaveBudget.CanFitTwo(remaining) &&
            TryDeployRobot(manager, gauge, level, now, robotWindow, opening, partyBuffSeconds, fullMetalReady))
            return true;

        if ((doubleBurst.PreferSecond(now, remaining, canHypercharge) || canHypercharge && firstRepeatSecond) &&
            TryStartHypercharge(manager, now))
            return true;

        switch (decision)
        {
            case XaiverMachinistBurstDecision.HoldWeave:
                // Reserve the later slot for Wildfire. An earlier charge is useful only if both can fit.
                if (!shortCycle && weavesUsed == 0 && now >= wildfirePendingUntil &&
                    canWildfire && (canHypercharge || canOpenWildfire) && remaining > 1.4f &&
                    XaiverWeaveBudget.CanFitTwo(remaining))
                {
                    if (TryDeployRobot(manager, gauge, level, now, robotWindow, opening, partyBuffSeconds, fullMetalReady))
                        return true;
                    damageChargeAllowed = true; // A second legal weave remains reserved.
                }
                return false;
            case XaiverMachinistBurstDecision.ApplyWildfire:
                return TryApplyWildfire(manager, now);
            case XaiverMachinistBurstDecision.ActivateHypercharge:
                return TryStartHypercharge(manager, now);
        }

        if (canHypercharge && gauge.Heat >= 80 &&
            XaiverMachinistLivePolicy.CanDumpResources(Plugin.MachinistQuickOptions, opening, wildfire) &&
            TryStartHypercharge(manager, now))
            return true;

        if (now >= barrelPendingUntil &&
            (level < 100 || wildfire.SecondsToWindow is not (> 0 and <= 12)) &&
            XaiverMachinistLivePolicy.CanUseBarrel(level, gauge.Heat, gauge.IsOverheated, freeHypercharge, fullMetalReady) &&
            TryUse(manager, "Barrel Stabilizer", "Barrel Stabilizer", NoExplicitTarget, requiredRow: BarrelStabilizerRow))
        {
            barrelPendingUntil = now + StatusConfirmationMilliseconds;
            return true;
        }
        var lateToolNext = false;
        if (!fullMetalReady && wildfire.Phase is not (XaiverBurstPhase.Preparing or XaiverBurstPhase.Active) &&
            XaiverMachinistLivePolicy.CanPrepareTool(level, gauge.IsOverheated, reassembled,
                now < reassemblePendingUntil, (lateToolNext = IsDamageToolReadyForNextGcd(manager, level, remaining)) || CleanBackup()) &&
            TryPrepareTool(manager, level, now, remaining, avoidOvercapOnly: false, recheck:lateToolNext?null:CleanBackup))
            return true;
        if (TryDeployRobot(manager, gauge, level, now, robotWindow, opening, partyBuffSeconds, fullMetalReady))
            return true;
        if (canHypercharge && TryStartHypercharge(manager, now))
            return true;
        if (level is >= 30 and < 35 && !shortCycle && !preparingOpeningTools && !reassembled &&
            now >= reassemblePendingUntil &&
            !freeHypercharge && !fullMetalReady && !gauge.IsOverheated &&
            TryStartLowLevelHypercharge(manager, playerId, level, now))
            return true;
        damageChargeAllowed = true;
        return false;
    }

    private bool FullMetalEnabled() => skills.TryGetValue("Full Metal Field", out var row) &&
        Plugin.AllowsSkill(BarrelStabilizerRow, row);

    private unsafe bool TryApplyWildfire(ActionManager* manager, long now)
    {
        if (!TryUse(manager, "Wildfire", "Wildfire", targetId)) return false;
        wildfirePendingUntil = now + StatusConfirmationMilliseconds;
        return true;
    }

    private unsafe bool TryBurstMedicine(ActionManager* manager, ulong target, long now)
    {
        if (target == 0 || now < nextMedicineAttempt) return false;
        nextMedicineAttempt = now + 1500;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return false;
        foreach (var row in XaiverMachinistMedicine.AvailableRows(31))
        {
            var item = XaiverBurstMedicineChoice.AvailableItemAction(row,
                inventory->GetInventoryItemCount(row, true) > 0,
                inventory->GetInventoryItemCount(row, false) > 0);
            if (item is not { } id) continue;
            if (manager->IsRecastTimerActive(ActionType.Item, id) ||
                manager->GetActionStatus(ActionType.Item, id, NoExplicitTarget) != 0)
                return false;
            const string label = "靈巧爆發藥";
            if (Plugin.TrainingBlocksSubmission(row, label, target, itemProposal: true)) return false;
            if (!XaiverMachinistMedicine.ClaimCooldownRequest(31,medicineWindow,now,id)) return false;
            if (!XaiverLiveDiagnostics.SubmissionResult(
                    manager->UseAction(ActionType.Item, id, NoExplicitTarget, 65535), row))
                return false;
            nextMedicineAttempt = now + 5000;
            Plugin.Trace.Accepted(row, label, now, isItem: true);
            Status = $"已送出：{label}。";
            return true;
        }
        return false;
    }

    private unsafe bool TryStartHypercharge(ActionManager* manager, long now)
    {
        if (!TryUse(manager, "Hypercharge", "Hypercharge", NoExplicitTarget)) return false;
        hyperchargePendingUntil = now + StatusConfirmationMilliseconds;
        return true;
    }

    private unsafe bool TryStartLowLevelHypercharge(ActionManager* manager, ulong playerId, int level, long now)
    {
        const uint row = XaiverMachinistLowHeatNative.Row;
        if (lowHeatBackoff.IsBlocked(row,targetId,now)) return false;
        bool Gate() => XaiverMachinistLowHeatNative.CanStart(manager,skills,playerId,targetId,level,UseAreaTools,
            weavesUsed,now,hyperchargePendingUntil,seconds=>IsToolReady(manager,"Hot Shot","Air Anchor",
                requiredRow: XaiverMachinistLowHeatPolicy.Hot,secondsUntilGcd:seconds));
        if (!Gate()) return false;
        if (!Gate() || !SubmitAction(manager,row,"Hypercharge",NoExplicitTarget))
        {
            lowHeatBackoff.Record(row,targetId,now);
            return false;
        }
        hyperchargePendingUntil = now + StatusConfirmationMilliseconds;
        return true;
    }

    // The armed countdown scheduler guards context, readiness, and one send per pull.
    // Keep all MCH native dispatch behind the existing training and diagnostic gate.
    internal unsafe bool SubmitCountdownReassemble(ActionManager* manager, ulong self) =>
        self != 0 && SubmitAction(manager, ReassembleRow, "Reassemble", self);

    private unsafe bool TryPrepareTool(ActionManager* manager, int level, long now, float untilNextGcd, bool avoidOvercapOnly, Func<bool>? recheck=null)
    {
        var row = GetReadyAction(manager, "Reassemble", "Reassemble", NoExplicitTarget, level >= 84, ReassembleRow);
        if (row == 0) return false;
        if (avoidOvercapOnly)
        {
            var max = (int)ActionManager.GetMaxCharges(row, (uint)level);
            var charges = max == 1 ? 1 : (int)manager->GetCurrentCharges(row);
            float? refill = null;
            var group = manager->GetRecastGroup((int)ActionType.Action, row);
            var detail = group >= 0 ? manager->GetRecastGroupDetail(group) : null;
            var interval = ActionManager.GetAdjustedRecastTime(ActionType.Action, row) / 1000f;
            if (detail != null && detail->IsActive && float.IsFinite(interval) && interval is > 0 and <= 60 &&
                float.IsFinite(detail->Total) && float.IsFinite(detail->Elapsed) &&
                detail->Elapsed >= 0 && detail->Elapsed <= detail->Total)
                refill = Math.Min(detail->Total - detail->Elapsed, interval - detail->Elapsed % interval);
            if (!XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(charges, max, refill, untilNextGcd))
                return false;
        }
        if (recheck != null && (!recheck() || GetReadyAction(manager, "Reassemble", "Reassemble", NoExplicitTarget, level >= 84, ReassembleRow) != row)) return false;
        if (!SubmitAction(manager, row, "Reassemble", NoExplicitTarget)) return false;
        reassemblePendingUntil = now + StatusConfirmationMilliseconds;
        return true;
    }

    private static int CountAreaTargets(IPlayerCharacter actor, IBattleNpc anchor)
    {
        var from = new Vector2(actor.Position.X, actor.Position.Z);
        var forward = new Vector2(anchor.Position.X, anchor.Position.Z) - from;
        var count = 0;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { CurrentHp: > 0, IsTargetable: true } enemy ||
                !XaiverMachinistAreaPolicy.IsInSampleCone(forward,
                    new Vector2(enemy.Position.X, enemy.Position.Z) - from, enemy.HitboxRadius) ||
                (enemy.GameObjectId != anchor.GameObjectId && !XaiverTargetSelector.CanContinueAuto(actor, enemy)))
                continue;
            if (++count >= 6) break;
        }
        return Math.Max(1, count);
    }

    private readonly record struct BatteryTools(float? AirAnchor, float? ChainSaw, float? Drill, int DrillCharges);

    private unsafe BatteryTools ReadBatteryTools(ActionManager* manager, int level)
    {
        var anchorName = level >= 76 ? "Air Anchor" : "Hot Shot";
        var air = level >= 4 && skills.TryGetValue(anchorName, out var airRow) &&
            ResolveAction(manager, "Hot Shot", "Air Anchor", airRow) != 0
                ? ReadWeaponToolRecast(manager, airRow) : null;
        var chain = level >= 90 && skills.ContainsKey("Chain Saw") && Plugin.AllowsSkill(ChainSawRow)
            ? ReadWeaponToolRecast(manager, ChainSawRow) : null;
        float? drill = null;
        var charges = -1;
        if (level >= 58 && skills.TryGetValue("Drill", out var drillRow) &&
            ResolveAction(manager, "Drill", "Drill", drillRow) != 0)
        {
            var clock = ReadWeaponClock(manager);
            var shared = clock == 0 ? -1 : manager->GetRecastGroup((int)ActionType.Action, clock);
            if (XaiverMachinistToolChargeNative.TryRead(manager, drillRow, (uint)level, shared, out var current, out var maximum))
            {
                if (maximum == 2)
                {
                    charges = current;
                    var interval = ActionManager.GetAdjustedRecastTime(ActionType.Action, drillRow) / 1000f;
                    drill = charges == 2 ? 0 : ReadWeaponToolRecast(manager, drillRow, interval);
                }
                else drill = current > 0 ? 0 : ReadWeaponToolRecast(manager, drillRow);
            }
        }
        return new(air, chain, drill, charges);
    }

    private unsafe XaiverBatteryInputs ReadBatteryInputs(ActionManager* manager, IPlayerCharacter player, MCHGauge gauge,
        int level, XaiverBurstForecast window, float gcd, float nextGcd, int gain, float freeHeatSeconds, BatteryTools tools)
    {
        bool EnabledFamily(string root, string upgraded) => ResolveAction(manager, root, upgraded, 0) != 0;
        var canExcavate = level >= 96 && tools.ChainSaw.HasValue && skills.ContainsKey("Excavator") &&
            Plugin.AllowsSkill(ChainSawRow, ExcavatorRow);
        var combo = 0;
        if (manager->Combo.Timer > nextGcd && manager->Combo.Action != 0)
        {
            var previous = manager->Combo.Action;
            if (previous == SkillRow("Slug Shot") || previous == SkillRow("Heated Slug Shot")) combo = 2;
            else if (previous == SkillRow("Split Shot") || previous == SkillRow("Heated Split Shot")) combo = 1;
        }
        var canCombo = level >= 26 && !UseAreaTools &&
            EnabledFamily("Split Shot", "Heated Split Shot") &&
            EnabledFamily("Slug Shot", "Heated Slug Shot") && EnabledFamily("Clean Shot", "Heated Clean Shot");
        var overheatUntil = 0f;
        var overheatShots = 0;
        var hasOverheatShot = HasEnabledOverheatShot(level);
        if (gauge.IsOverheated && hasOverheatShot)
        {
            overheatUntil = gauge.OverheatTimeRemaining / 1000f;
            if (overheatUntil is <= 0 or > 10.5f) overheatUntil = 10;
            overheatShots = 5;
            foreach (var status in player.StatusList)
                if (status.StatusId == OverheatedStatus && status.SourceId == player.EntityId &&
                    status.RemainingTime > 0 && status.Param is >= 1 and <= 5)
                {
                    overheatShots = status.Param;
                    break;
                }
        }
        var hyper = hasOverheatShot ? ReadEnabledRecast(manager, "Hypercharge") : null;
        var heat = new XaiverBatteryHeat(hyper.HasValue, gauge.Heat, hyper ?? float.PositiveInfinity,
            freeHeatSeconds, overheatUntil, overheatShots, UseAreaTools);
        var observedExcavator = XaiverBatteryPlanner.ExcavatorSurvivesToGcd(excavatorRemaining, nextGcd) &&
            IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, nextGcd);
        return new(window.SecondsToWindow, gcd, nextGcd, tools.AirAnchor, tools.ChainSaw, tools.Drill,
            canExcavate, observedExcavator ? excavatorRemaining : 0, canCombo, combo, gauge.Battery, gain,
            heat, tools.DrillCharges, observedExcavator);
    }

    private bool CanDeployForQueenSchedule(XaiverBurstForecast window, int battery) =>
        confirmedFullQueenWindow || rescueCappedQueen ||
        !XaiverBatteryPlanner.WaitForHigherBurstQueen(window, battery, batteryPlan) &&
        (!useObservedQueenSchedule || XaiverBatteryPlanner.AllowsObservedQueenSchedule(queenSchedule, window, battery, batteryPlan));

    private bool IsLiveQueenPriority(XaiverBurstForecast window, int battery, bool opening) =>
        !holdQueenForRaidBuff &&
        CanDeployForQueenSchedule(window, battery) &&
        (confirmedFullQueenWindow || rescueCappedQueen || XaiverBatteryPlanner.QueenTakesNextLegalWeave(window, battery, batteryPlan, allowGenericOdd: false) ||
        (useObservedQueenSchedule && XaiverBatteryPlanner.CanUseFirstTransitionQueen(queenSchedule, window, battery, batteryPlan)) ||
        (!opening && XaiverBatteryPlanner.LiveOffWindowQueen(window, battery, batteryPlan)) ||
        (!opening && XaiverBatteryPlanner.LivePartialBurstQueen(window, battery, batteryPlan)));

    private unsafe bool TryDeployRobot(ActionManager* manager, MCHGauge gauge, int level, long now,
        XaiverBurstForecast window, bool opening, float partyBuffSeconds, bool fullMetalReady, int? transitionRefill = null)
    {
        if (level < 40) return false;
        if (holdQueenForRaidBuff)
        {
            TraceQueenHold(level, gauge.Battery, XaiverDecisionReason.BurstHeldByJob, "保留到實際團輔／野火");
            return false;
        }
        if (gauge.IsRobotActive || now < queenPendingUntil)
        {
            queenNote = gauge.IsRobotActive ? "女王已在場" : "女王已送出，等遊戲確認";
            return false;
        }
        // Shared by every automated deployment path, including the quick resource-dump option.
        if (!transitionRefill.HasValue && !CanDeployForQueenSchedule(window, gauge.Battery))
        {
            var reason = XaiverBatteryPlanner.WaitForHigherBurstQueen(window, gauge.Battery, batteryPlan)
                ? $"本輪等合法產電，預估 {batteryPlan.BatteryByActiveDeadline}/100 電"
                : $"按第 {queenSchedule.Cycle} 輪女王節奏保留；預估下一輪 {batteryPlan.RebuildBattery}/100 電";
            TraceQueenHold(level, gauge.Battery, XaiverDecisionReason.BurstHeldByJob, reason);
            return false;
        }
        var priority = level >= 80 && (transitionRefill.HasValue || IsLiveQueenPriority(window, gauge.Battery, opening));
        bool deploy = level < 80
            ? XaiverMachinistLivePolicy.ShouldDeployRobot(window, gauge.Battery,
                UseAreaTools ? 0 : nextBatteryGain, UseAreaTools, partyBuffSeconds >= 7)
            : priority || XaiverMachinistLivePolicy.ShouldDeployQueen(window, gauge.Battery,
                XaiverMachinistLivePolicy.IsOpeningQueen(gauge.Battery, opening,
                    openerExcavatorAt == 0 ? -1 : now - openerExcavatorAt),
                partyBuffSeconds, batteryPlan.RebuildBattery, opening, nextBatteryGain);
        if (!priority && !UseAreaTools && XaiverMachinistLivePolicy.ReserveResource(
                Plugin.MachinistQuickOptions, window, opening, gauge.Battery, nextBatteryGain))
            deploy = false;
        deploy |= gauge.Battery >= 50 &&
            (level < 80 || XaiverBatteryPlanner.AllowsOptionalQueenSpend(gauge.Battery, batteryPlan)) &&
            XaiverMachinistLivePolicy.CanDumpResources(Plugin.MachinistQuickOptions, opening, window);
        if (!deploy)
        {
            TraceQueenHold(level, gauge.Battery, XaiverDecisionReason.BurstHeldByJob, "保留給下一輪");
            return false;
        }

        var expected = level >= 80 ? QueenRow : RookRow;
        var row = ResolveAction(manager, "Rook Autoturret", "Automaton Queen", expected);
        // The high-level action is also callable directly when the game's
        // base-button replacement hasn't updated. Still respect both switches
        // and the same native readiness checks before the one submission below.
        if (row == 0 && level >= 80 && SkillRow("Rook Autoturret") == RookRow &&
            SkillRow("Automaton Queen") == QueenRow && manager->GetAdjustedActionId(QueenRow) == QueenRow &&
            Plugin.AllowsSkill(RookRow, QueenRow))
            row = QueenRow;
        if (row == 0)
        {
            bool allowed = Plugin.AllowsSkill(RookRow, expected);
            TraceQueenHold(level, gauge.Battery, allowed ? XaiverDecisionReason.NativeNotReady : XaiverDecisionReason.SkillDisabled,
                allowed ? "遊戲尚未確認目前召喚技能" : "職業設定停用或保留召喚技能");
            return false;
        }
        var nativeStatus = manager->GetActionStatus(ActionType.Action, row, NoExplicitTarget);
        if (nativeStatus != 0)
        {
            TraceQueenHold(level, gauge.Battery, XaiverDecisionReason.NativeNotReady, "女王未就緒", nativeStatus);
            return false;
        }
        var acceptedBattery = gauge.Battery;
        if (!SubmitAction(manager, row, level >= 80 ? "Automaton Queen" : "Rook Autoturret", NoExplicitTarget))
            return false;
        queenPendingUntil = now + StatusConfirmationMilliseconds;
        queenOpening60PendingUntil = opening && acceptedBattery == 60 ? queenPendingUntil : 0;
        if (!Plugin.IsTeachingProbe && !Plugin.IsTraining)
            pendingQueenReceipt = new(now, acceptedBattery, queenSchedule.Cycle, window.Phase,
                opening && acceptedBattery == 60);
        var note = transitionRefill is int refill ? $"（過渡防溢電，野火前預估回 {refill} 電）" :
            rescueCappedQueen && partyBuffSeconds < 7 ? "（滿電防溢出，未確認團輔）" : "";
        queenNote = $"已送出 {acceptedBattery} 電女王{note}";
        return true;
    }

    private void TraceQueenHold(int level, int battery, XaiverDecisionReason reason, string detail, uint native = 0)
    {
        queenNote = detail;
        if (battery >= 50)
            XaiverLiveDiagnostics.Candidate(reason, level >= 80 ? QueenRow : RookRow, native, detail: detail);
    }

    private readonly record struct DamageCharge(uint Row, string Name, int Charges, int Maximum);

    private unsafe bool TryBestDamageCharge(ActionManager* manager, int level, XaiverBurstForecast window,
        float partyBuffSeconds, bool overheated)
    {
        DamageCharge first = level >= 15 ?
            ReadDamageCharge(manager, level, window, partyBuffSeconds, overheated, "Gauss Round", "Double Check") : default;
        DamageCharge second = level >= 50 ?
            ReadDamageCharge(manager, level, window, partyBuffSeconds, overheated, "Ricochet", "Checkmate") : default;
        var chooseSecond = first.Row == 0 || (second.Row != 0 && XaiverMachinistLivePolicy.PreferSecondCharge(
            first.Charges, first.Maximum, second.Charges, second.Maximum, lastDamageWasFirst, UseAreaTools));
        if (chooseSecond)
        {
            if (SubmitDamageCharge(manager, second)) { lastDamageWasFirst = false; return true; }
            if (SubmitDamageCharge(manager, first)) { lastDamageWasFirst = true; return true; }
        }
        else
        {
            if (SubmitDamageCharge(manager, first)) { lastDamageWasFirst = true; return true; }
            if (SubmitDamageCharge(manager, second)) { lastDamageWasFirst = false; return true; }
        }
        return false;
    }

    private unsafe bool SubmitDamageCharge(ActionManager* manager, DamageCharge candidate) =>
        candidate.Row != 0 && SubmitAction(manager, candidate.Row, candidate.Name, targetId);

    private unsafe DamageCharge ReadDamageCharge(ActionManager* manager, int level, XaiverBurstForecast window,
        float partyBuffSeconds, bool overheated, string baseName, string upgradeName)
    {
        var action = ResolveAction(manager, baseName, upgradeName, 0);
        if (action == 0) return default;
        var max = (int)ActionManager.GetMaxCharges(action, (uint)level);
        var group = manager->GetRecastGroup((int)ActionType.Action, action);
        var baseAction = SkillRow(baseName);
        var baseGroup = manager->GetRecastGroup((int)ActionType.Action, baseAction);
        var recast = group > 0 ? manager->GetRecastGroupDetail(group) : null;
        var chargeInterval = ActionManager.GetAdjustedRecastTime(ActionType.Action, action) / 1000f;
        var sameGroup = group > 0 && group == baseGroup;
        var observed = XaiverMachinistLivePolicy.RecoverChargeCount((int)manager->GetCurrentCharges(action),
            sameGroup ? (int)manager->GetCurrentCharges(baseAction) : 0, max, recast != null,
            manager->IsRecastTimerActive(ActionType.Action, action),
            chargeInterval, recast == null ? float.NaN : recast->Elapsed);
        var nativeReady = XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action, targetId), action) == 0;
        if (!XaiverMachinistLivePolicy.CanUseDamageCharge(nativeReady,
            observed > 0 && manager->GetActionStatus(ActionType.Action, action, targetId, false) == 0, observed))
            return default;

        if (!overheated && partyBuffSeconds < 1 && window.Phase == XaiverBurstPhase.Preparing &&
            recast != null && recast->IsActive && chargeInterval is >= 5 and <= 120)
        {
            var next = chargeInterval * (observed + 1) - recast->Elapsed;
            if (next >= 0 && next <= chargeInterval &&
                XaiverBurstWindow.ShouldReserveCharge(window, observed, max, next))
                return default;
        }
        return new(action, action == baseAction ? baseName : upgradeName, Math.Max(1, observed), max);
    }

    private unsafe int EstimateNextBatteryGain(ActionManager* manager, int level, bool overheated, bool fullMetalReady,
        float secondsUntilGcd)
    {
        var excavatorNext = XaiverBatteryPlanner.ExcavatorSurvivesToGcd(excavatorRemaining, secondsUntilGcd) &&
            IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, secondsUntilGcd);
        if (excavatorNext && XaiverMachinistLivePolicy.IsExcavatorExpiring(excavatorRemaining - secondsUntilGcd, overheated))
            return 20;
        if (overheated || fullMetalReady || openerStep == XaiverMachinistOpener.Drill) return 0;
        if (excavatorNext ||
            IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.ChainSaw, secondsUntilGcd) ||
            IsToolReady(manager, "Hot Shot", "Air Anchor", secondsUntilGcd: secondsUntilGcd))
            return 20;
        if (level >= 58 && IsToolReady(manager, "Drill", "Drill", charged: level >= 94, secondsUntilGcd: secondsUntilGcd))
            return 0;
        return CanCleanShot(manager, level, secondsUntilGcd) ? 10 : 0;
    }

    private unsafe bool CanCleanShot(ActionManager* manager, int level, float secondsUntilGcd) =>
        !UseAreaTools && level >= 26 && manager->Combo.Timer > secondsUntilGcd && manager->Combo.Action != 0 &&
        (manager->Combo.Action == SkillRow("Slug Shot") || manager->Combo.Action == SkillRow("Heated Slug Shot")) &&
        IsToolReady(manager, "Clean Shot", "Heated Clean Shot", secondsUntilGcd: secondsUntilGcd);

    private unsafe float? ReadWeaponToolRecast(ActionManager* manager, uint row, float? chargeInterval = null)
    {
        // A tool can share the weaponskill clock and still have its own separate recast.
        // Do not pass the remaining shared GCD back as the tool's 40/60s cooldown.
        var gcdRow = ReadWeaponClock(manager);
        if (gcdRow == 0) return null;
        var gcdGroup = manager->GetRecastGroup((int)ActionType.Action, gcdRow);
        if (gcdGroup < 0) return null;
        var primary = ReadGroup(manager, manager->GetRecastGroup((int)ActionType.Action, row), gcdGroup, chargeInterval);
        var extra = ReadGroup(manager, manager->GetAdditionalRecastGroup(ActionType.Action, row), gcdGroup, chargeInterval);
        return primary is float p && extra is float e ? Math.Max(p, e) : null;

        static float? ReadGroup(ActionManager* manager, int group, int gcdGroup, float? chargeInterval)
        {
            if (group < 0 || group == gcdGroup) return 0;
            var recast = manager->GetRecastGroupDetail(group);
            if (recast == null) return null;
            if (!recast->IsActive) return 0;
            if (chargeInterval is float interval && XaiverMachinistLivePolicy.DrillChargeRemaining(
                recast->Total, recast->Elapsed, interval) is float nextCharge)
                return nextCharge;
            var remaining = recast->Total - recast->Elapsed;
            return float.IsFinite(remaining) && remaining >= 0 ? remaining : null;
        }
    }

    private unsafe float? ReadEnabledRecast(ActionManager* manager, string skill)
    {
        if (!skills.TryGetValue(skill, out var row) || !Plugin.AllowsSkill(row))
            return null;
        if (!manager->IsRecastTimerActive(ActionType.Action, row))
            return 0;
        var recast = manager->GetRecastTime(ActionType.Action, row) -
            manager->GetRecastTimeElapsed(ActionType.Action, row);
        return float.IsFinite(recast) && recast >= 0 ? recast : null;
    }

    private bool HasEnabledOverheatShot(int level)
    {
        if (level < 35) return false;
        var shot = level >= 68 ? "Blazing Shot" : "Heat Blast";
        var crossbow = SkillRow("Auto Crossbow");
        var singleRoot = SkillRow("Heat Blast");
        var single = SkillRow(shot);
        return (UseAreaOverheat(level) && crossbow != 0 && Plugin.AllowsSkill(crossbow)) ||
               (singleRoot != 0 && single != 0 && Plugin.AllowsSkill(singleRoot, single));
    }

    private unsafe bool IsDamageToolReadyForNextGcd(ActionManager* manager, int level, float secondsUntilGcd) =>
        IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, secondsUntilGcd) ||
        (level >= 4 && IsToolReady(manager, "Hot Shot", "Air Anchor", secondsUntilGcd: secondsUntilGcd)) ||
        IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.ChainSaw, secondsUntilGcd) ||
        (level >= 58 && IsToolReady(manager, "Drill", "Drill", charged: level >= 94, secondsUntilGcd: secondsUntilGcd));

    private unsafe bool IsToolReady(ActionManager* manager, string baseName, string upgradeName,
        bool charged = false, uint requiredRow = 0, float secondsUntilGcd = 0)
    {
        var action = ResolveAction(manager, baseName, upgradeName, requiredRow);
        if (action == 0 || manager->GetActionStatus(ActionType.Action, action, targetId, false) != 0)
            return false;

        if (XaiverMachinistToolChargeNative.IsTool(action))
        {
            var sharedClock = ReadWeaponClock(manager);
            var shared = sharedClock == 0 ? -1 : manager->GetRecastGroup((int)ActionType.Action, sharedClock);
            if (Plugin.ObjectTable.LocalPlayer is not { } actor || actor.ClassJob.RowId != 31 ||
                !XaiverMachinistToolChargeNative.TryRead(manager, action, actor.Level, shared, out var current, out var maximum))
                return false;
            if (current > 0) return true;
            // Zero charges can refill only when the observed tool recast proves
            // the next GCD. This is a preparation forecast, not permission to send.
            if (baseName != "Drill" || secondsUntilGcd is not (> 0 and <= 5)) return false;
            var interval = ActionManager.GetAdjustedRecastTime(ActionType.Action, action) / 1000f;
            if (!float.IsFinite(interval) || interval <= 0) return false;
            var refill = maximum == 2 ? ReadWeaponToolRecast(manager, action, interval) : ReadWeaponToolRecast(manager, action);
            return XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(refill, secondsUntilGcd);
        }
        if (charged) return manager->GetCurrentCharges(action) > 0;

        // Split Shot establishes the live GCD group. Every other recast group has to be ready.
        // This is only a preview for Reassemble; the subsequent tool checks all recasts again.
        var clock = ReadWeaponClock(manager);
        if (clock == 0) return false;
        var gcdGroup = manager->GetRecastGroup((int)ActionType.Action, clock);
        return gcdGroup >= 0 &&
            IsToolGroupReady(manager, manager->GetRecastGroup((int)ActionType.Action, action), gcdGroup, secondsUntilGcd) &&
            IsToolGroupReady(manager, manager->GetAdditionalRecastGroup(ActionType.Action, action), gcdGroup, secondsUntilGcd);
    }

    private static unsafe bool IsToolGroupReady(ActionManager* manager, int group, int gcdGroup,
        float secondsUntilGcd)
    {
        if (group < 0 || group == gcdGroup)
            return true;
        var recast = manager->GetRecastGroupDetail(group);
        return recast != null && (!recast->IsActive ||
            XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(recast->Total - recast->Elapsed, secondsUntilGcd));
    }

    private unsafe bool TryUse(ActionManager* manager, string baseName, string upgradeName, ulong target,
        bool charged = false, uint requiredRow = 0)
    {
        var resolved = ResolveAction(manager, baseName, upgradeName, requiredRow);
        target = XaiverOffensiveAoeGuard.ResolveTarget(resolved, target);
        var action = GetReadyAction(manager, baseName, upgradeName, target, charged, requiredRow);
        return action != 0 && action == resolved && SubmitAction(manager, action, action == SkillRow(baseName) ? baseName : upgradeName, target);
    }

    private unsafe bool SubmitAction(ActionManager* manager, uint action, string label, ulong target)
    {
        // A ready action may differ from the forecast. Never assume a queued
        // Queen has spent Battery; wait for the actual gauge to show room.
        var observedGauge = Plugin.JobGauges.Get<MCHGauge>();
        if (XaiverMachinistActionRows.WouldOverflowBattery(observedGauge.Battery,
                action, manager->Combo.Timer, manager->Combo.Action))
        {
            var now = Environment.TickCount64;
            var robotPending = now < queenPendingUntil || now < justSpentQueenUntil ||
                pendingQueenReceipt.Battery is >= 50 and <= 100 && now >= pendingQueenReceipt.AcceptedAt &&
                now - pendingQueenReceipt.AcceptedAt < StatusConfirmationMilliseconds;
            var robotUnavailable = false;
            if (Plugin.ObjectTable.LocalPlayer is { } actor && actor.ClassJob.RowId == 31 && actor.Level >= 40)
            {
                var expected = actor.Level >= 80 ? QueenRow : RookRow;
                var disabled = Plugin.SavedJobOptionConfiguration?.DisabledSkillsByJob;
                bool Enabled(uint row) => XaiverTimelineJobControls.EffectiveSkill(31,row,
                    XaiverSkillSwitches.Allows(disabled,31,row));
                // Positive observation only: the robot is already active or its exact
                // verified skill is explicitly disabled. Unknown rows/readiness are
                // not permission to overflow, and no debit is assumed.
                var verified = SkillRow("Rook Autoturret") == RookRow &&
                    (actor.Level < 80 || SkillRow("Automaton Queen") == QueenRow);
                robotUnavailable = observedGauge.IsRobotActive ||
                    verified && (!Enabled(RookRow) || !Enabled(expected));
            }
            if (XaiverMachinistActionRows.ShouldBlockBatteryProducer(observedGauge.Battery,action,
                manager->Combo.Timer,manager->Combo.Action,robotUnavailable,robotPending))
                return false;
        }
        if (!Plugin.AllowsSkill(action) || !XaiverNativeHostileRange.OrdinaryGcdAllows(action,target) ||
            Plugin.TrainingBlocksSubmission(action, label, target)) return false;
        if (XaiverOrdinaryGcdQueue.Active && !XaiverOrdinaryGcdQueue.TrySubmit(manager, action, target)) return false;
        if (!manager->UseAction(ActionType.Action, action, target))
        {
            XaiverLiveDiagnostics.SubmissionResult(false, action);
            return false;
        }
        XaiverLiveDiagnostics.SubmissionResult(true, action);
        Plugin.Trace.Accepted(action, label, Environment.TickCount64);
        Status = $"已送出：{UiZhTw.Label(label)}。";
        nextAttempt = Environment.TickCount64 + XaiverActionCadence.AcceptedScanMilliseconds;
        return true;
    }

    private unsafe uint GetReadyAction(ActionManager* manager, string baseName, string upgradeName,
        ulong target, bool charged, uint requiredRow = 0)
    {
        var action = ResolveAction(manager, baseName, upgradeName, requiredRow);
        if (action == 0)
            return 0;
        if (XaiverTeachingForecast.Ready(manager, action, target)) return action;
        if (!XaiverNativeHostileRange.OrdinaryGcdAllows(action,target)) return 0;
        if (XaiverMachinistToolChargeNative.IsTool(action))
        {
            var clock = ReadWeaponClock(manager);
            var shared = clock == 0 ? -1 : manager->GetRecastGroup((int)ActionType.Action, clock);
            return Plugin.ObjectTable.LocalPlayer is { } actor && actor.ClassJob.RowId == 31 &&
                XaiverMachinistToolChargeNative.HasUsableCharge(manager, action, actor.Level, shared) &&
                manager->GetActionStatus(ActionType.Action, action, target, false) == 0 ? action : 0;
        }
        if (charged ? manager->GetCurrentCharges(action) == 0 : manager->IsRecastTimerActive(ActionType.Action, action))
            return 0;
        return manager->GetActionStatus(ActionType.Action, action, target, !charged) == 0 ? action : 0;
    }

    private uint SkillRow(string name) => skills.TryGetValue(name, out var row) ? row : 0;

    // Only use verified combo rows to observe the shared weaponskill cooldown.
    // Probing another combo holder does not authorize submitting the observed row.
    private unsafe uint ReadWeaponClock(ActionManager* manager)
    {
        var clock = Observe("Split Shot", "Heated Split Shot");
        if (clock == 0) clock = Observe("Slug Shot", "Heated Slug Shot");
        if (clock == 0) clock = Observe("Clean Shot", "Heated Clean Shot");
        return clock;

        uint Observe(string root, string upgrade)
        {
            var baseRow = SkillRow(root);
            if (baseRow == 0) return 0;
            var observed = manager->GetAdjustedActionId(baseRow);
            return XaiverMachinistActionRows.IsAdjustedFamily(baseRow, SkillRow(upgrade), observed) ? observed : 0;
        }
    }

    private unsafe uint ResolveAction(ActionManager* manager, string baseName, string upgradeName, uint requiredRow)
    {
        if (!skills.TryGetValue(baseName, out var baseRow))
            return 0;
        var action = manager->GetAdjustedActionId(baseRow);
        if (action == 0 || (requiredRow != 0 && action != requiredRow) ||
            (action != baseRow && (!skills.TryGetValue(upgradeName, out var upgradedRow) || action != upgradedRow)))
            return 0;
        return Plugin.AllowsSkill(baseRow, action) ? action : 0;
    }

    private static float ReadOwnStatus(IBattleChara target, uint sourceId, uint statusId)
    {
        foreach (var status in target.StatusList)
            if (status.StatusId == statusId && status.SourceId == sourceId &&
                float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                return status.RemainingTime;
        return 0;
    }

}
