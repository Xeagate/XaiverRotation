namespace XaiverRotation.Engine;

public enum XaiverDecisionStage { Activation, RotationGate, Candidate, Submission }
public enum XaiverDecisionReason
{
    HostUnavailable, JobDisabled, SkillData, TargetUnavailable, WaitingForCombat, Recovery,
    ClientBusy, AnimationLock, Recast, SkillDisabled, NativeNotReady, NoCandidate, Training, NativeRejected, Accepted, BurstHeldByJob, InsufficientAoeTargets, RuntimeCheckpoint, RotationStopped,
    BossModGaze, BossModNoAttack, BossModCastWindow, BossModTargetBlocked, BossModUnsafeAction,
    EncounterTargetImmune, EncounterOwnStatusStop, NativeOwnStatusRestricted, NativeRangeOrSightRejected,
    NativeTargetMissing, NativeQueuePending, NativeCasting, NativeConfirmationPending, NativeInvalidAnimationLock,
    NoWeaveWindow, PlannerRangeGate, RangedFallbackUnavailable, BossModPositionWait, VisibleTargetRelation,
    MonkRangedScopeMissing, MonkRangedTargetUnconfirmed, MonkRangedGaugeUnavailable,
    MonkRangedSkillUnverified, MonkRangedQuestUnverified, MonkRangedCollateral,
    MonkRangedSelectionMissing, MonkRangedMeditationOnlyTarget,
    TankActionManagerUnavailable, TankInvalidGcdRemaining, TankInvalidDrkGauge, NativeRejectionBackoff,
    TankDefenseTrashThreshold, TankDefenseTrashCovered, TankDefenseTrashStagger, TankDefenseTrashNative,
    TankDefenseTrashSkill, TankDefenseTrashResource, TankDefenseTrashNoCandidate, TankDefenseTrashSelected,
    TankDefenseTimeline, TankDefenseWeave, TankDefenseCadence
}

/// <summary>Typed, anonymous explanations of existing gates. Never grants or blocks actions.</summary>
public static class XaiverDiagnosticReasonPolicy
{
    public static XaiverDecisionReason? FromBossMod(int code) => code switch
    {
        1 => XaiverDecisionReason.BossModGaze,
        2 => XaiverDecisionReason.BossModNoAttack,
        3 => XaiverDecisionReason.BossModCastWindow,
        4 => XaiverDecisionReason.BossModTargetBlocked,
        5 => XaiverDecisionReason.BossModUnsafeAction,
        _ => null,
    };

    public static bool IsExplicitWait(XaiverDecisionReason reason) => reason is
        XaiverDecisionReason.BossModGaze or XaiverDecisionReason.BossModNoAttack or
        XaiverDecisionReason.BossModCastWindow or XaiverDecisionReason.BossModTargetBlocked or XaiverDecisionReason.BossModUnsafeAction or
        XaiverDecisionReason.EncounterTargetImmune or XaiverDecisionReason.EncounterOwnStatusStop or XaiverDecisionReason.NativeOwnStatusRestricted or
        XaiverDecisionReason.NativeRangeOrSightRejected or XaiverDecisionReason.NativeTargetMissing or
        XaiverDecisionReason.NativeQueuePending or XaiverDecisionReason.NativeCasting or XaiverDecisionReason.NativeConfirmationPending or
        XaiverDecisionReason.NativeInvalidAnimationLock or XaiverDecisionReason.NoWeaveWindow or
        XaiverDecisionReason.PlannerRangeGate or XaiverDecisionReason.RangedFallbackUnavailable or XaiverDecisionReason.BossModPositionWait or
        XaiverDecisionReason.MonkRangedScopeMissing or XaiverDecisionReason.MonkRangedTargetUnconfirmed or
        XaiverDecisionReason.MonkRangedGaugeUnavailable or XaiverDecisionReason.MonkRangedSkillUnverified or
        XaiverDecisionReason.MonkRangedQuestUnverified or XaiverDecisionReason.MonkRangedCollateral or
        XaiverDecisionReason.MonkRangedSelectionMissing or XaiverDecisionReason.MonkRangedMeditationOnlyTarget or
        XaiverDecisionReason.TankActionManagerUnavailable or XaiverDecisionReason.TankInvalidGcdRemaining or XaiverDecisionReason.TankInvalidDrkGauge or
        XaiverDecisionReason.NativeRejectionBackoff;
}

// Deliberately no actor IDs, action IDs, names, coordinates, or raw status lists.
public enum XaiverObservedTargetRelation { Unobserved, Absent, EnemySelf, LocalPlayer, PartyLiving, PartyUnavailable, Other }
public enum XaiverObservedCastRelation { Unobserved, NoActiveCast, ActiveActionCast, InvalidOrUnknown }
public enum XaiverVisibleSelectionKind { None, BattleNpc, Other }
public readonly record struct XaiverTargetRelationSnapshot(XaiverVisibleSelectionKind Selection,
    bool? Targetable,bool? Alive,bool? NpcInCombat,bool? AutoEligible,
    XaiverObservedTargetRelation EnemyTarget,XaiverObservedCastRelation CastObservation,
    XaiverObservedTargetRelation CastTarget);

public enum XaiverRotationStopTrigger
{
    Unknown, ModeOffRequest, ZoneTransition, Cutscene, DutyCompleted, Death, Wipe,
    ControlsClosed, OutOfCombatStop, RecoveryUnconfirmed, RecoveryEnded, IntermissionScopeLost,
    TrainingChanged, JobDisabled, TimelineStopped, ContextChanged, ArmContextUnavailable,
    ActivationFailed, ExecutorHalted, RuntimeException, IntermissionReplaced
}

public static class XaiverRotationStopClassifier
{
    // Match whole known host labels only. Dynamic executor/status text is never decoded.
    public static XaiverRotationStopTrigger FromReason(string reason) => reason switch
    {
        "關閉" => XaiverRotationStopTrigger.ModeOffRequest,
        "區域切換，已停止自動循環。" => XaiverRotationStopTrigger.ZoneTransition,
        "正在播放過場，已停止自動循環。" => XaiverRotationStopTrigger.Cutscene,
        "副本已完成，已停止自動循環。" => XaiverRotationStopTrigger.DutyCompleted,
        "角色倒下，已停止自動循環；復活後請手動啟動。" => XaiverRotationStopTrigger.Death,
        "已偵測到團滅，上一場循環已重設。請重新啟動。" => XaiverRotationStopTrigger.Wipe,
        "所有 Xaiver 控制視窗都已關閉，自動循環已停止。" or
            "已隱藏最後一個控制視窗，自動循環已停止。" => XaiverRotationStopTrigger.ControlsClosed,
        "退戰等待時間已到，自動循環已關閉。" => XaiverRotationStopTrigger.OutOfCombatStop,
        "無法確認仍是原戰鬥，上一場循環已重設。請重新啟動。" => XaiverRotationStopTrigger.RecoveryUnconfirmed,
        "復活後原戰鬥已結束，請重新啟動循環。" => XaiverRotationStopTrigger.RecoveryEnded,
        "過場後原戰鬥授權或控制狀態不再成立，已安全停止。" or
            "絕巴哈過場後原戰鬥授權或控制狀態不再成立，已安全停止。" => XaiverRotationStopTrigger.IntermissionScopeLost,
        "練習模式已切換；請重新選擇控制模式。" => XaiverRotationStopTrigger.TrainingChanged,
        "已停用此職業的 PvE 預設，自動循環已停止。" => XaiverRotationStopTrigger.JobDisabled,
        "已停止時間軸起手及自動循環。" => XaiverRotationStopTrigger.TimelineStopped,
        "已切換角色、職業或區域。" or
            "角色、職業或區域已變更，循環已關閉。" => XaiverRotationStopTrigger.ContextChanged,
        "循環執行中發生錯誤，已停止。可在 /xllog 查看詳細原因。" => XaiverRotationStopTrigger.RuntimeException,
        "已手動重新選擇循環，撤銷過場保留。" => XaiverRotationStopTrigger.IntermissionReplaced,
        _ => XaiverRotationStopTrigger.Unknown,
    };
}

public readonly record struct XaiverRotationDiagnostic(
    uint Job, XaiverDecisionStage Stage, XaiverDecisionReason Reason, uint Row, uint NativeStatus, string Detail, long Tick)
{
    public XaiverAnonymousCheckpoint? Checkpoint { get; init; }
    public XaiverTargetRelationSnapshot? TargetObservation { get; init; }
    public XaiverRotationStopTrigger? StopTrigger { get; init; }
    public long? FirstObservedTick { get; init; }
    public int ObservedCount { get; init; }
}

/// <summary>Bounded diagnostics. Does not infer that a rejected candidate stopped the rotation.</summary>
public sealed class XaiverRotationDiagnostics(int capacity = 96)
{
    private readonly object gate = new();
    private readonly List<XaiverRotationDiagnostic> entries = [];
    private readonly int cap = Math.Clamp(capacity, 1, 256);

    public void Record(XaiverRotationDiagnostic entry)
    {
        if (entry.Job == 0 || entry.Tick < 0) return;
        lock (gate)
        {
            // Independent streams: frame, controller, visible target relation.
            // A transition, stop, stale gap or new time window
            // breaks the observation episode. No inferred uninterrupted duration.
            bool SameValue(XaiverRotationDiagnostic a) => a.Job == entry.Job && a.Stage == entry.Stage &&
                a.Reason == entry.Reason && a.Row == entry.Row && a.NativeStatus == entry.NativeStatus &&
                a.Detail == entry.Detail && a.TargetObservation == entry.TargetObservation &&
                a.Checkpoint == entry.Checkpoint && a.StopTrigger == entry.StopTrigger;
            bool IsStream = entry.Checkpoint.HasValue || entry.TargetObservation.HasValue;
            bool SameStream(XaiverRotationDiagnostic a) =>
                entry.Checkpoint is { } checkpoint && a.Checkpoint is { } previous && previous.Controller == checkpoint.Controller ||
                entry.TargetObservation.HasValue && a.TargetObservation.HasValue;
            var index = entry.Reason == XaiverDecisionReason.RotationStopped ? -1 :
                IsStream ? entries.FindLastIndex(a => SameStream(a) || a.Job == entry.Job &&
                    a.Reason == XaiverDecisionReason.RotationStopped)
                : entries.FindLastIndex(SameValue);
            entry = entry with { FirstObservedTick = entry.Tick, ObservedCount = 1 };
            if (index >= 0 && SameValue(entries[index]))
            {
                var previous = entries[index];
                var age = entry.Tick - previous.Tick;
                var first = previous.FirstObservedTick ?? previous.Tick;
                bool sameEpisode = age >= 0 && age <= (IsStream ? 6000 : 500) &&
                    entry.Tick - first <= 120_000 && (IsStream || index == entries.Count - 1);
                if (sameEpisode)
                {
                    entry = entry with { FirstObservedTick = first, ObservedCount = previous.ObservedCount < int.MaxValue
                        ? Math.Max(1, previous.ObservedCount) + 1 : int.MaxValue };
                    entries.RemoveAt(index);
                }
                // Retain independent checkpoint/target episodes; for older
                // non-stream tuples retain prior deduplication semantics.
                else if (!IsStream) entries.RemoveAt(index);
            }
            if (entries.Count >= cap) entries.RemoveAt(0);
            entries.Add(entry);
        }
    }

    public IReadOnlyList<XaiverRotationDiagnostic> Snapshot(uint job)
    {
        lock (gate) return entries.Where(x => x.Job == job).Reverse().ToArray();
    }
}
