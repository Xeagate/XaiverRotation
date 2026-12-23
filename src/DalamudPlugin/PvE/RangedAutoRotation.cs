using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using System;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class RangedAutoRotation : IRotation
{
    private bool runtimeArea;
    bool IRotation.Start(XaiverRotationActivation activation)
    {
        runtimeArea = activation.Area;
        var started = Start(activation.Job);
        dancerEncounterAt = started && activation.Job == 38 && !activation.Resuming
            ? activation.EncounterStartedAt : -1;
        return started;
    }

    bool IRotation.TrySetAreaMode(bool areaMode)
    {
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == 38 && Plugin.JobGauges.Get<DNCGauge>().IsDancing)
            return false;
        runtimeArea = areaMode;
        return true;
    }

    void IRotation.Update(IPlayerCharacter player, IBattleNpc? enemy)
    {
        if (enemy is not null) Update(runtimeArea, player, enemy);
    }

    private readonly RangedLivePreview policy = new();
    private long nextAttempt;
    private long nextBardMedicineAttempt;
    private int weavesUsed;
    private float lastRemaining;
    private bool acceptedShortDanceCycle;
    private long dancerEncounterAt = -1;
    public string Status { get; private set; } = "關閉";

    public bool Start(uint job)
    {
        if (!policy.HasStarter(job))
        {
            Status = "無法驗證遠敏職業的起手技能，未啟動。";
            return false;
        }
        policy.Dispel.Reset();
        nextAttempt = 0;
        weavesUsed = 0;
        lastRemaining = 0;
        acceptedShortDanceCycle = false;
        Status = "已啟動遠敏自動循環（預覽）。";
        return true;
    }

    public void Stop(string reason) => Status = reason;

    private unsafe void Update(bool area, IPlayerCharacter player, IBattleNpc target)
    {
        area = area && XaiverOffensiveAoeGuard.AreaRoute(player.ClassJob.RowId, player.Level);
        var now = Environment.TickCount64;
        if (now < nextAttempt && !Plugin.IsTeachingProbe)
            return;
        var m = ActionManager.Instance();
        if (m == null || m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock) || (m->AnimationLock > 0 && !XaiverTeachingForecast.Active))
        {
            nextAttempt = now + 16;
            return;
        }
        nextAttempt = now + XaiverActionCadence.PollMilliseconds;

        policy.Refresh(area, automatic: true, explicitTarget: target, dancerEncounterAt: dancerEncounterAt);
        if (policy.GcdWindow || policy.GcdRemaining > lastRemaining + 0.15f)
            weavesUsed = 0;
        lastRemaining = policy.GcdRemaining;
        if (policy.GcdAction is { } gcd && Submit(m, gcd)) return;
        if (!policy.GcdWindow && XaiverWeaveBudget.CanWeave(weavesUsed, policy.GcdRemaining,
                shortGcd: policy.ShortGcd || acceptedShortDanceCycle, animationLock: XaiverTeachingForecast.WeaveLock(m->AnimationLock)))
        {
            if (!policy.ShortGcd && !acceptedShortDanceCycle &&
                XaiverJobUtilityWeave.Find(m, player, target) is { } utility)
            {
                if (Submit(m, new(utility.Row, utility.Target, utility.Name, false), weave: true))
                {
                    weavesUsed++;
                    return;
                }
                if (Plugin.IsTraining) return;
            }
            if (policy.OffGcdAction is { Row: 3561 or 7408 } support)
            {
                if (Submit(m, support, weave: true))
                {
                    weavesUsed++;
                    return;
                }
                // Never try a vanished/rejected Paean twice in this dispatch cycle.
                if (support.Row == XaiverDispelPolicy.Paean) return;
            }
            if (player.ClassJob.RowId == 23 && Plugin.BardQuickOptions.Has(XaiverBardQuickOption.BurstMedicine) &&
                !Plugin.IsTraining && BardMedicineWindow(player) &&
                XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0,
                    policy.ShortGcd || acceptedShortDanceCycle, policy.GcdRemaining, true, false) &&
                TryBardMedicine(m, player.GameObjectId, now))
            {
                weavesUsed++;
                return;
            }
            if (policy.OffGcdAction is { } weave && Submit(m, weave, weave: true)) weavesUsed++;
        }
    }

    private static bool BardMedicineWindow(IPlayerCharacter player)
    {
        foreach (var status in player.StatusList)
            if (status.SourceId == player.EntityId && float.IsFinite(status.RemainingTime) &&
                (status.StatusId == 125 && status.RemainingTime is >= 15 and <= 20.5f ||
                 status.StatusId is 141 or 2722 && status.RemainingTime is >= 10 and <= 20.5f))
                return true;
        return false;
    }

    private unsafe bool TryBardMedicine(ActionManager* manager, ulong target, long now)
    {
        if (target == 0 || now < nextBardMedicineAttempt) return false;
        nextBardMedicineAttempt = now + 1500;
        const ulong self = 0xE000_0000;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return false;
        foreach (var row in XaiverMachinistMedicine.AvailableRows(23))
        {
            var item = XaiverBurstMedicineChoice.AvailableItemAction(row,
                inventory->GetInventoryItemCount(row, true) > 0,
                inventory->GetInventoryItemCount(row, false) > 0);
            if (item is not { } id) continue;
            if (manager->IsRecastTimerActive(ActionType.Item, id) ||
                manager->GetActionStatus(ActionType.Item, id, self) != 0) return false;
            const string label = "靈巧爆發藥";
            if (Plugin.TrainingBlocksSubmission(row, label, target)) return false;
            if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Item, id, self, 65535), row))
                return false;
            nextBardMedicineAttempt = now + 5000;
            nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds;
            Plugin.Trace.Accepted(row, label, now, isItem: true);
            Status = $"已送出：{label}。";
            return true;
        }
        return false;
    }

    private unsafe bool Submit(ActionManager* manager, RangedLivePreview.Candidate action, bool weave = false)
    {
        if (!Plugin.AllowsSkill(action.Row) ||
            !RangedLivePreview.IsCandidateReady(manager, action.Row, action.Target, action.Charged) ||
            Plugin.TrainingBlocksSubmission(action.Row, action.Name, action.Target) ||
            (action.Row == XaiverDispelPolicy.Paean &&
                (!weave || !policy.Dispel.Confirm(manager, action.Cleanse, action.Row, action.Target))) ||
            !XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, action.Row, action.Target), action.Row))
            return false;
        nextAttempt = Environment.TickCount64 + (weave ? XaiverWeaveBudget.RetryMilliseconds : XaiverActionCadence.AcceptedScanMilliseconds);
        if (!weave)
        {
            weavesUsed = 0;
            acceptedShortDanceCycle = XaiverRangedAutoPolicy.IsDancerShortDanceCycle(action.Row);
        }
        var acceptedAt = Environment.TickCount64;
        if (action.Row == XaiverDispelPolicy.Paean) policy.Dispel.Accepted(action.Cleanse, acceptedAt);
        if (!weave) policy.ObserveAccepted(action, acceptedAt);
        Plugin.Trace.Accepted(action.Row, action.Name, acceptedAt);
        Status = $"已送出：{UiZhTw.Label(action.Name)}";
        return true;
    }
}
