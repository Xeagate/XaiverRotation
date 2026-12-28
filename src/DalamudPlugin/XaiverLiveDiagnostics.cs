using System;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverLiveDiagnostics
{
    internal static XaiverRotationDiagnostics Recent { get; } = new();
    [ThreadStatic] private static uint currentJob;
    [ThreadStatic] private static int candidateSamples;
    [ThreadStatic] private static bool observedSubmission;
    private static uint sampleJob;
    private static long nextSample;
    private static readonly XaiverRuntimeGateJournal frameJournal = new();
    private static readonly XaiverRuntimeGateJournal controllerJournal = new();

    internal static void RuntimeGate(XaiverRuntimeGateState state, long now, bool controller = false)
    {
        var journal = controller ? controllerJournal : frameJournal;
        if (!journal.ShouldRecord(state, now)) return;
        string mode = state.Mode switch
        {
            XaiverFloatingMode.Auto => "自動選敵", XaiverFloatingMode.Manual => "手動選敵", _ => "關閉",
        };
        var detail =
            $"{(controller ? "循環入口" : "共通入口")}：{state.Gate}；模式={mode}；練習={state.Training}；進戰={state.InCombat}{(controller ? "" : $"；控制窗={state.ControlsVisible}")}；時間軸啟用={state.TimelineActive}；本幀時間軸優先={state.TimelineOwnsActions}";
        Recent.Record(new(state.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint,
            0, 0, detail, Environment.TickCount64) { Checkpoint = XaiverAnonymousCheckpoint.From(state, controller) });
    }


    internal static void Record(uint job, XaiverDecisionStage stage, XaiverDecisionReason reason,
        string detail = "", uint row = 0, uint nativeStatus = 0) =>
        Recent.Record(new(job, stage, reason, row, nativeStatus, detail, Environment.TickCount64));

    internal static void Candidate(XaiverDecisionReason reason, uint row, uint nativeStatus = 0, string detail = "")
    {
        if (currentJob == 0 || candidateSamples <= 0 || row == 0) return;
        candidateSamples--;
        Record(currentJob, XaiverDecisionStage.Candidate, reason, detail, row: row, nativeStatus: nativeStatus);
    }

    internal static uint Readiness(uint initialNativeStatus, uint row)
    {
        if (initialNativeStatus != 0) Candidate(XaiverDecisionReason.NativeNotReady, row, initialNativeStatus);
        return initialNativeStatus;
    }

    internal static bool SubmissionResult(bool accepted, uint row)
    {
        if (currentJob != 0)
        {
            observedSubmission = true;
            Record(currentJob, XaiverDecisionStage.Submission,
                accepted ? XaiverDecisionReason.Accepted : XaiverDecisionReason.NativeRejected, row: row);
        }
        return accepted;
    }

    internal static void Training(uint row)
    {
        if (currentJob == 0) return;
        observedSubmission = true;
        Record(currentJob, XaiverDecisionStage.Submission, XaiverDecisionReason.Training, row: row);
    }

    internal static bool Ready(uint row, bool ready)
    {
        if (!ready) Candidate(XaiverDecisionReason.NativeNotReady, row);
        return ready;
    }

    internal static DecisionScope Begin(uint job, IPlayerCharacter actor)
    {
        var now = Environment.TickCount64;
        var sample = job != sampleJob || now >= nextSample;
        if (sample)
        {
            sampleJob = job;
            nextSample = now + 300;
        }
        currentJob = job;
        candidateSamples = sample ? 10 : 0;
        observedSubmission = false;
        return new(job, actor, sample);
    }

    internal readonly struct DecisionScope(uint job, IPlayerCharacter actor, bool sample) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                if (sample && !observedSubmission) ObserveIdle(job, actor);
            }
            catch (Exception ex)
            {
                // An unreadable diagnostic snapshot must not stop the combat engine.
                Plugin.Log.Debug(ex, "Xaiver diagnostic snapshot unavailable.");
            }
            finally
            {
                currentJob = 0;
                candidateSamples = 0;
            }
        }
    }

    private static unsafe void ObserveIdle(uint job, IPlayerCharacter actor)
    {
        var manager = ActionManager.Instance();
        var reason = XaiverDecisionReason.NoCandidate;
        var detail = "";
        if (manager == null) reason = XaiverDecisionReason.HostUnavailable;
        else if (manager->ActionQueued || actor.IsCasting) reason = XaiverDecisionReason.ClientBusy;
        else if (float.IsFinite(manager->AnimationLock) && manager->AnimationLock > 0)
            reason = XaiverDecisionReason.AnimationLock;
        else
        {
            var gcd = manager->GetRecastGroupDetail(57);
            if (gcd != null && gcd->IsActive && float.IsFinite(gcd->Total - gcd->Elapsed) && gcd->Total > gcd->Elapsed)
            {
                reason = XaiverDecisionReason.Recast;
                detail = "偵測到 GCD 冷卻；此讀值不代表所有能力都在冷卻。";
            }
        }
        Record(job, XaiverDecisionStage.RotationGate, reason, detail);
    }
}
