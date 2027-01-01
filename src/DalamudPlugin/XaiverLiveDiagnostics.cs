using System;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverLiveDiagnostics
{
    internal static XaiverRotationDiagnostics Recent { get; } = new();
    internal static XaiverStallSnapshotJournal Retained { get; } = new();
    [ThreadStatic] private static uint currentJob;
    [ThreadStatic] private static int candidateSamples;
    [ThreadStatic] private static bool observedSubmission;
    [ThreadStatic] private static bool observedGate;
    [ThreadStatic] private static int submitGateSamples;
    private static uint sampleJob;
    private static long nextSample;
    private static readonly XaiverRuntimeGateJournal frameJournal = new();
    private static readonly XaiverRuntimeGateJournal controllerJournal = new();
    private static uint relationJob;
    private static long nextRelationSample, relationRecordedAt=-1;
    private static XaiverTargetRelationSnapshot? lastRelation;

    // Sample only typed relations. Keep no actor IDs, names, cast IDs, state
    // values, positions or target identities in logs or exported observations.
    internal static void ObserveTargetRelation(IPlayerCharacter actor,IGameObject? visible,bool? autoEligible,long now)
    {
        var job=actor.ClassJob.RowId;
        if(job==0 || now<0)return;
        if(job==relationJob && now<nextRelationSample)return;
        if(job!=relationJob) { lastRelation=null;relationRecordedAt=-1; }
        relationJob=job;
        nextRelationSample=now+300;
        try
        {
            var snapshot=XaiverNativeTargetRelationReader.Read(actor,visible,autoEligible);
            if(lastRelation==snapshot && relationRecordedAt>=0 && now-relationRecordedAt<5000)return;
            lastRelation=snapshot;relationRecordedAt=now;
            string RelationLabel(XaiverObservedTargetRelation value)=>value switch
            {
                XaiverObservedTargetRelation.Absent=>"空",
                XaiverObservedTargetRelation.EnemySelf=>"敵方自身",
                XaiverObservedTargetRelation.LocalPlayer=>"本人",
                XaiverObservedTargetRelation.PartyLiving=>"存活隊友",
                XaiverObservedTargetRelation.PartyUnavailable=>"無生命值隊友",
                XaiverObservedTargetRelation.Other=>"其他",
                _=>"未觀察",
            };
            var detail=snapshot.Selection==XaiverVisibleSelectionKind.BattleNpc
                ? $"可選={snapshot.Targetable}；存活={snapshot.Alive}；敵方交戰={snapshot.NpcInCombat}；自動目標條件={snapshot.AutoEligible?.ToString()??"不適用"}；敵方目前目標={RelationLabel(snapshot.EnemyTarget)}；讀條={snapshot.CastObservation}；讀條目標={RelationLabel(snapshot.CastTarget)}"
                : "目前沒有可分類的明示敵方目標";
            Recent.Record(new(job,XaiverDecisionStage.RotationGate,XaiverDecisionReason.VisibleTargetRelation,0,0,
                detail,now){TargetObservation=snapshot});
        }
        catch { /* Optional diagnostics must never change combat outcomes. */ }
    }

    internal static void RuntimeGate(XaiverRuntimeGateState state, long now, bool controller = false)
    {
        var journal = controller ? controllerJournal : frameJournal;
        var record = journal.ShouldRecord(state, now);
        if (record)
        {
            string mode = state.Mode switch
            {
                XaiverFloatingMode.Auto => "自動選敵", XaiverFloatingMode.Manual => "手動選敵", _ => "關閉",
            };
            var detail =
                $"{(controller ? "循環入口" : "共通入口")}：{state.Gate}；模式={mode}；練習={state.Training}；進戰={state.InCombat}{(controller ? "" : $"；控制窗={state.ControlsVisible}")}；時間軸啟用={state.TimelineActive}；本幀時間軸優先={state.TimelineOwnsActions}";
            Recent.Record(new(state.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint,
                0, 0, detail, Environment.TickCount64) { Checkpoint = XaiverAnonymousCheckpoint.From(state, controller) });
        }
        // Capture after the frame checkpoint, before the next frame can replace the ring.
        // This is read-only, in-memory, and uses the same anonymous export as the button.
        if (!controller)
        {
            try
            {
                if (Retained.Observe(state, now, Plugin.Trace.LatestAcceptedAt,
                    Plugin.SavedJobOptionConfiguration?.ShowAdvancedDiagnostics == true))
                    CaptureRetained(state.Job, Environment.TickCount64, stopped: false);
            }
            catch { /* Optional diagnostics must never block gameplay. */ }
        }
    }

    private static void CaptureRetained(uint job, long now, bool stopped)
    {
        var anonymous = XaiverAnonymousDiagnosticExport.Serialize(job, Recent.Snapshot(job),
            typeof(Plugin).Assembly.GetName().Version, now, DateTimeOffset.UtcNow);
        Retained.Remember(job, anonymous, stopped);
    }

    internal static void Record(uint job, XaiverDecisionStage stage, XaiverDecisionReason reason,
        string detail = "", uint row = 0, uint nativeStatus = 0, XaiverRotationStopTrigger? stopTrigger = null)
    {
        var now = Environment.TickCount64;
        Recent.Record(new(job, stage, reason, row, nativeStatus, detail, now) { StopTrigger = stopTrigger });
        // Retain an unexpected explicit stop independently of the long-pause snapshot.
        // Wipes, normal transitions, deaths and user Off must not replace an earlier fault.
        if (reason == XaiverDecisionReason.RotationStopped && stopTrigger is not
            (XaiverRotationStopTrigger.Wipe or XaiverRotationStopTrigger.Death or
             XaiverRotationStopTrigger.ZoneTransition or XaiverRotationStopTrigger.Cutscene or
             XaiverRotationStopTrigger.DutyCompleted or XaiverRotationStopTrigger.ModeOffRequest or
             XaiverRotationStopTrigger.OutOfCombatStop))
        {
            try
            {
                if (Plugin.SavedJobOptionConfiguration?.ShowAdvancedDiagnostics == true)
                    CaptureRetained(job, now, stopped: true);
            }
            catch { /* Optional diagnostics must never change the stop path. */ }
        }
    }

    internal static void Candidate(XaiverDecisionReason reason, uint row, uint nativeStatus = 0, string detail = "")
    {
        if (currentJob == 0 || candidateSamples <= 0 || row == 0) return;
        candidateSamples--;
        Record(currentJob, XaiverDecisionStage.Candidate, reason, detail, row: row, nativeStatus: nativeStatus);
    }

    // A final submission veto should not be lost behind the ordinary
    // ten-candidate sample budget. No native send occurred; keep Candidate.
    internal static void SubmissionGate(XaiverDecisionReason reason,uint row)
    {
        if (currentJob == 0 || submitGateSamples <= 0 || row == 0) return;
        submitGateSamples--;
        Record(currentJob, XaiverDecisionStage.Candidate, reason, row:row);
    }

    internal static void Gate(XaiverDecisionReason reason)
    {
        if (currentJob == 0 || submitGateSamples <= 0) return;
        submitGateSamples--;
        observedGate = true;
        Record(currentJob, XaiverDecisionStage.RotationGate, reason);
    }

    internal static string? ExtendedReasonLabel(XaiverDecisionReason reason) => reason switch
    {
        XaiverDecisionReason.BossModGaze => "BMR 凝視；暫緩新出招",
        XaiverDecisionReason.BossModNoAttack => "BMR 禁止攻擊",
        XaiverDecisionReason.BossModCastWindow => "BMR 詠唱窗口不足",
        XaiverDecisionReason.BossModTargetBlocked => "BMR 判定目標不可攻擊",
        XaiverDecisionReason.BossModUnsafeAction => "BMR 既有技能安全條件拒絕",
        XaiverDecisionReason.EncounterTargetImmune => "敵方已確認無敵",
        XaiverDecisionReason.EncounterOwnStatusStop => "本人已確認停手狀態",
        XaiverDecisionReason.NativeOwnStatusRestricted => "本人原生技能類別限制",
        XaiverDecisionReason.NativeRangeOrSightRejected => "原生射程或視線檢查拒絕",
        XaiverDecisionReason.NativeTargetMissing => "原生目標或資料不可用",
        XaiverDecisionReason.NativeQueuePending => "原生技能佇列尚未完成",
        XaiverDecisionReason.NativeCasting => "本人仍在詠唱",
        XaiverDecisionReason.NativeConfirmationPending => "等待原生技能接受回覆",
        XaiverDecisionReason.NativeInvalidAnimationLock => "動畫鎖讀值無效",
        XaiverDecisionReason.TankActionManagerUnavailable => "坦克原生技能管理器不可用",
        XaiverDecisionReason.TankInvalidGcdRemaining => "坦克公共冷卻剩餘讀值無效",
        XaiverDecisionReason.TankInvalidDrkGauge => "黑騎暗血量譜讀值超出有效範圍",
        XaiverDecisionReason.TankDefenseTrashThreshold => "坦克小怪：敵數／HP／近距交戰證據未達門檻",
        XaiverDecisionReason.TankDefenseTrashCovered => "坦克小怪：已有原策略承認的保護狀態",
        XaiverDecisionReason.TankDefenseTrashStagger => "坦克小怪：雙長減交錯窗口尚未滿",
        XaiverDecisionReason.TankDefenseTrashNative => "坦克小怪候選：原生冷卻／狀態未就緒",
        XaiverDecisionReason.TankDefenseTrashSkill => "坦克小怪候選：技能資料／解鎖／開關未通過",
        XaiverDecisionReason.TankDefenseTrashResource => "坦克小怪候選：資源未達門檻",
        XaiverDecisionReason.TankDefenseTrashNoCandidate => "坦克小怪：本次未找到合法減傷",
        XaiverDecisionReason.TankDefenseTrashSelected => "坦克小怪：已選合法候選，未代表提交或命中",
        XaiverDecisionReason.TankDefenseTimeline => "坦克減傷：時間軸保留",
        XaiverDecisionReason.TankDefenseWeave => "坦克減傷：本幀無合法插技",
        XaiverDecisionReason.TankDefenseCadence => "坦克減傷：保留上次提交後防堆疊間隔",
        XaiverDecisionReason.NativeRejectionBackoff => "同招同目標此前遭原生拒絕，短暫退避中",
        XaiverDecisionReason.NoWeaveWindow => "本幀公共冷卻中且沒有合法插技窗口",
        XaiverDecisionReason.PlannerRangeGate => "職業距離初篩未通過",
        XaiverDecisionReason.RangedFallbackUnavailable => "近戰範圍外未選到合法遠距備援",
        XaiverDecisionReason.BossModPositionWait => "依既有設定等待身位窗口",
        XaiverDecisionReason.VisibleTargetRelation => "原生目標關係（匿名）",
        XaiverDecisionReason.MonkRangedScopeMissing => "武僧遠離：沒有同幀合法目標範圍",
        XaiverDecisionReason.MonkRangedTargetUnconfirmed => "武僧遠離：尚未確認同一可攻擊交戰敵方",
        XaiverDecisionReason.MonkRangedGaugeUnavailable => "武僧遠離：鬥氣尚不符合發動條件",
        XaiverDecisionReason.MonkRangedSkillUnverified => "武僧遠離：原生技能資料或等級變形不符",
        XaiverDecisionReason.MonkRangedQuestUnverified => "武僧遠離：技能解鎖未確認",
        XaiverDecisionReason.MonkRangedCollateral => "武僧遠離：可能波及其他敵方，或群體命中不足",
        XaiverDecisionReason.MonkRangedSelectionMissing => "武僧遠離：單敵例外需保留明示選取目標",
        XaiverDecisionReason.MonkRangedMeditationOnlyTarget => "武僧遠離：目前只有自用補鬥氣的目標參考",

        _ => null,
    };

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
        submitGateSamples = sample ? 4 : 0;
        observedSubmission = false;
        observedGate = false;
        return new(job, actor, sample);
    }

    internal readonly struct DecisionScope(uint job, IPlayerCharacter actor, bool sample) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                if (sample && !observedSubmission && !observedGate) ObserveIdle(job, actor);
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
                submitGateSamples = 0;
                observedGate = false;
            }
        }
    }

    private static unsafe void ObserveIdle(uint job, IPlayerCharacter actor)
    {
        var manager = ActionManager.Instance();
        var reason = XaiverDecisionReason.NoCandidate;
        var detail = "";
        if (manager == null) reason = XaiverDecisionReason.HostUnavailable;
        else if (manager->ActionQueued) reason = XaiverDecisionReason.NativeQueuePending;
        else if (actor.IsCasting) reason = XaiverDecisionReason.NativeCasting;
        else if (Plugin.WaitingForActionConfirmation(manager, Environment.TickCount64))
            reason = XaiverDecisionReason.NativeConfirmationPending;
        else if (!float.IsFinite(manager->AnimationLock)) reason = XaiverDecisionReason.NativeInvalidAnimationLock;
        else if (manager->AnimationLock > 0) reason = XaiverDecisionReason.AnimationLock;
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
