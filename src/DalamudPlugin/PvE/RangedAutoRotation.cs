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
        return Start(activation.Job);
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
    private int weavesUsed;
    private float lastRemaining;
    private bool acceptedShortDanceCycle;
    public string Status { get; private set; } = "關閉";

    public bool Start(uint job)
    {
        if (!policy.HasStarter(job))
        {
            Status = "無法驗證遠敏職業的起手技能，未啟動。";
            return false;
        }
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
        var now = Environment.TickCount64;
        if (now < nextAttempt)
            return;
        var m = ActionManager.Instance();
        if (m == null || m->ActionQueued || !float.IsFinite(m->AnimationLock) || m->AnimationLock > 0)
        {
            nextAttempt = now + 16;
            return;
        }
        nextAttempt = now + 30;

        policy.Refresh(area, automatic: true, explicitTarget: target);
        if (policy.GcdWindow || policy.GcdRemaining > lastRemaining + 0.15f)
            weavesUsed = 0;
        lastRemaining = policy.GcdRemaining;
        if (policy.GcdAction is { } gcd && Submit(m, gcd)) return;
        if (!policy.GcdWindow && XaiverWeaveBudget.CanWeave(weavesUsed, policy.GcdRemaining,
                shortGcd: policy.ShortGcd || acceptedShortDanceCycle, animationLock: m->AnimationLock))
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
            if (policy.OffGcdAction is { } weave && Submit(m, weave, weave: true)) weavesUsed++;
        }
    }

    private unsafe bool Submit(ActionManager* manager, RangedLivePreview.Candidate action, bool weave = false)
    {
        if (!Plugin.AllowsSkill(action.Row) ||
            !RangedLivePreview.IsCandidateReady(manager, action.Row, action.Target, action.Charged) ||
            Plugin.TrainingBlocksSubmission(action.Row, action.Name, action.Target) ||
            !XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, action.Row, action.Target), action.Row))
            return false;
        nextAttempt = Environment.TickCount64 + (weave ? XaiverWeaveBudget.RetryMilliseconds : 600);
        if (!weave)
        {
            weavesUsed = 0;
            acceptedShortDanceCycle = XaiverRangedAutoPolicy.IsDancerShortDanceCycle(action.Row);
        }
        Plugin.Trace.Accepted(action.Row, action.Name, Environment.TickCount64);
        Status = $"已送出：{UiZhTw.Label(action.Name)}";
        return true;
    }
}
