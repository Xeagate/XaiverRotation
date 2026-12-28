using System.Text.Json;
using System.Text.Json.Serialization;

namespace XaiverRotation.Engine;

public enum XaiverAnonymousGate
{
    Unknown, Wipe, ZoneTransition, Cutscene, DutyCompleted, Death, EmergencyAccepted, EmergencyUnavailable,
    ModeOff, ControlsClosed, OutOfCombatStop, Gaze, TimelineFault, TimelineOwner, Dispatch,
    AwaitRecovery, AwaitCombat, NoTarget, SelectSkill, ScopedIntermission, AwaitIntermissionTarget, IntermissionScopeLost,
    UcobAddsRetired, UcobAwaitGolden, UcobOrdinaryScopeLost
}

public readonly record struct XaiverAnonymousCheckpoint(
    bool Controller, XaiverAnonymousGate Gate, XaiverFloatingMode Mode, bool Training, bool InCombat,
    bool? ControlsVisible, bool TimelineActive, bool TimelineOwnsActions)
{
    // Exact mapping only. Never parse or expose arbitrary journal strings.
    public static XaiverAnonymousCheckpoint From(XaiverRuntimeGateState state, bool controller) => new(
        controller, state.Gate switch
        {
            "團滅重置；本幀不執行循環" => XaiverAnonymousGate.Wipe,
            "區域切換，已停止自動循環。" => XaiverAnonymousGate.ZoneTransition,
            "正在播放過場，已停止自動循環。" => XaiverAnonymousGate.Cutscene,
            "副本已完成，已停止自動循環。" => XaiverAnonymousGate.DutyCompleted,
            "角色倒下，已停止自動循環；復活後請手動啟動。" => XaiverAnonymousGate.Death,
            "緊急無敵已送出，避免同幀重複送出" => XaiverAnonymousGate.EmergencyAccepted,
            "緊急無敵資料異常，本幀保留原生提交安全" => XaiverAnonymousGate.EmergencyUnavailable,
            "循環模式未啟用；獨立減傷或備戰仍可能作用" => XaiverAnonymousGate.ModeOff,
            "所有主要控制窗已關閉；執行既有安全停止" => XaiverAnonymousGate.ControlsClosed,
            "已達離戰停止設定" => XaiverAnonymousGate.OutOfCombatStop,
            "原生已確認凝視窗口；本幀暫緩出招" => XaiverAnonymousGate.Gaze,
            "時間軸提交異常；本幀不重複送出" => XaiverAnonymousGate.TimelineFault,
            "時間軸本幀擁有提交權" => XaiverAnonymousGate.TimelineOwner,
            "交給原共通循環入口" => XaiverAnonymousGate.Dispatch,
            "等待復活或戰鬥續接確認" => XaiverAnonymousGate.AwaitRecovery,
            "等待進戰；未送出一般循環" => XaiverAnonymousGate.AwaitCombat,
            "共用選敵後無有效攻擊目標；僅可執行合法無目標技能" => XaiverAnonymousGate.NoTarget,
            "已確認有效目標，進入職業技能選擇；不代表技能已送出" => XaiverAnonymousGate.SelectSkill,
            "已確認同場絕巴哈過場；暫停送出並保留原循環模式" => XaiverAnonymousGate.ScopedIntermission,
            "已確認過場後等待有效交戰目標；不開怪、不補放" => XaiverAnonymousGate.AwaitIntermissionTarget,
            "過場後原戰鬥授權失效" => XaiverAnonymousGate.IntermissionScopeLost,
            "絕巴哈雙子退場已確認；暫停普通循環並保留原模式。" => XaiverAnonymousGate.UcobAddsRetired,
            "絕巴哈雙子退場後等待黃金巴哈姆特實際讀條及有效選取；不開怪、不補放" => XaiverAnonymousGate.UcobAwaitGolden,
            "普通循環過場後原戰鬥授權失效" => XaiverAnonymousGate.UcobOrdinaryScopeLost,
            _ => XaiverAnonymousGate.Unknown,
        }, state.Mode, state.Training, state.InCombat, controller ? null : state.ControlsVisible,
        state.TimelineActive, state.TimelineOwnsActions);
}

/// <summary>Explicit, in-memory and bounded export. No identity or arbitrary diagnostic text is serialized.</summary>
public static class XaiverAnonymousDiagnosticExport
{
    public const int MaximumEntries = 96;
    public const long MaximumAgeMs = 120_000;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Serialize(uint job, IReadOnlyList<XaiverRotationDiagnostic> entries,
        Version? version, long now, DateTimeOffset capturedAt)
    {
        var rows = entries.Where(e => job != 0 && e.Job == job && e.Tick >= 0 && now >= e.Tick &&
            now - e.Tick <= MaximumAgeMs && Enum.IsDefined(e.Stage) && Enum.IsDefined(e.Reason))
            .OrderByDescending(e => e.Tick).Take(MaximumEntries).Select(e => new
            {
                ageMs = now - e.Tick,
                firstObservedAgeMs = e.FirstObservedTick is { } first && first >= 0 && first <= e.Tick && now - first <= MaximumAgeMs
                    ? (long?)(now - first) : null,
                observedCount = e.FirstObservedTick is { } countFirst && countFirst >= 0 &&
                    countFirst <= e.Tick && now - countFirst <= MaximumAgeMs
                    ? Math.Max(1, e.ObservedCount) : (int?)null,
                stopTrigger = e.Reason == XaiverDecisionReason.RotationStopped && e.StopTrigger is { } trigger &&
                    Enum.IsDefined(trigger) ? trigger : (XaiverRotationStopTrigger?)null,
                stage = e.Stage,
                reason = e.Reason,
                actionRow = e.Row == 0 ? (uint?)null : e.Row,
                nativeStatus = e.NativeStatus == 0 ? (uint?)null : e.NativeStatus,
                targetObservation = e.Reason == XaiverDecisionReason.VisibleTargetRelation && e.TargetObservation is { } t
                    ? new
                    {
                        selection = Enum.IsDefined(t.Selection) ? t.Selection : XaiverVisibleSelectionKind.None,
                        targetable = t.Targetable,
                        alive = t.Alive,
                        npcInCombat = t.NpcInCombat,
                        autoEligible = t.AutoEligible,
                        enemyTarget = Enum.IsDefined(t.EnemyTarget) ? t.EnemyTarget : XaiverObservedTargetRelation.Unobserved,
                        castObservation = Enum.IsDefined(t.CastObservation) ? t.CastObservation : XaiverObservedCastRelation.Unobserved,
                        castTarget = Enum.IsDefined(t.CastTarget) ? t.CastTarget : XaiverObservedTargetRelation.Unobserved,
                    } : null,
                checkpoint = e.Reason == XaiverDecisionReason.RuntimeCheckpoint && e.Checkpoint is { } c
                    ? new
                    {
                        source = c.Controller ? "controller" : "frame",
                        gate = Enum.IsDefined(c.Gate) ? c.Gate : XaiverAnonymousGate.Unknown,
                        mode = Enum.IsDefined(c.Mode) ? c.Mode : (XaiverFloatingMode?)null,
                        training = c.Training,
                        inCombat = c.InCombat,
                        controlsVisible = c.Controller ? null : c.ControlsVisible,
                        timelineActive = c.TimelineActive,
                        timelineOwnsActions = c.TimelineOwnsActions,
                    } : null,
            }).ToArray();

        return JsonSerializer.Serialize(new
        {
            format = "xaiver-anonymous-diagnostic",
            schemaVersion = 2,
            pluginVersion = version?.ToString(),
            exportedAtUtc = capturedAt.ToUniversalTime(),
            jobId = job == 0 ? (uint?)null : job,
            maximumEntries = MaximumEntries,
            maximumAgeMs = MaximumAgeMs,
            sampledAndDeduplicated = true,
            observationCountsAreContinuousDuration = false,
            acceptanceMeansHit = false,
            entries = rows,
        }, Options);
    }
}
