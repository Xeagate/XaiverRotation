using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>A view of the current client/solver queues. Never advances or submits an action.</summary>
internal static class XaiverQueuePanel
{
    private readonly record struct Timing(bool? NativeQueued, float? AnimationLock, float? GcdRemaining, float? Cycle);
    private const int MaxVisiblePending = 8;

    internal static void Draw(CombatAutoRotation rotation)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            Plugin.Condition[ConditionFlag.Unconscious])
        {
            ImGui.TextWrapped("目前無法讀取 PvE 技能佇列。此頁面不會送出技能。");
            return;
        }

        var now = Environment.TickCount64;
        var combat = Plugin.Condition[ConditionFlag.InCombat];
        var countdown = !combat ? XaiverTimelineExecutor.ReadCountdown() : null;
        var timing = ReadTiming();
        var executor = Plugin.TimelineExecutor;
        var activeForJob = rotation.IsEnabled && rotation.ActiveJob == player.ClassJob.RowId;
        var openerActive = activeForJob && executor.Active;
        var pending = openerActive ? executor.PendingCount : 0;
        var candidate = activeForJob && (combat || openerActive) ? Plugin.NextAction.Read(now) : null;
        if (candidate is { Stage: XaiverNextActionStage.Scheduled } && !openerActive) candidate = null;
        var diagnostic = activeForJob && combat
            ? XaiverLiveDiagnostics.Recent.Snapshot(player.ClassJob.RowId)
                .Where(d => now >= d.Tick && now - d.Tick <= 3000)
                .Select(d => (XaiverRotationDiagnostic?)d).FirstOrDefault()
            : null;

        void Decision() => DrawDecision(rotation, combat, countdown, player.IsCasting, timing, candidate, diagnostic, openerActive);
        void Queue() => DrawPending(timing.NativeQueued, executor, pending);
        void Window() => DrawWeaveWindow(timing, player.IsCasting, openerActive ? executor.ConfirmedWeaves : null);

        ImGui.TextDisabled("唯讀：讀取原生佇列和原有循環，不會額外排入或送出技能。");
        if (ImGui.GetContentRegionAvail().X < 620f)
        {
            Decision();
            ImGui.Separator();
            Queue();
            ImGui.Separator();
            Window();
            return;
        }

        if (!ImGui.BeginTable("##XaiverQueueColumns", 2, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.BordersInnerV))
            return;
        try
        {
            ImGui.TableSetupColumn("判定鏈", ImGuiTableColumnFlags.WidthStretch, 1.24f);
            ImGui.TableSetupColumn("佇列與窗口", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Decision();
            ImGui.TableNextColumn();
            Queue();
            ImGui.Separator();
            Window();
        }
        finally { ImGui.EndTable(); }
    }

    private static void DrawDecision(CombatAutoRotation rotation, bool combat, long? countdown, bool casting, Timing timing,
        XaiverNextActionCandidate? candidate, XaiverRotationDiagnostic? diagnostic, bool openerActive)
    {
        ImGui.TextUnformatted("判定鏈");
        ImGui.Separator();
        Pair("執行器狀態", openerActive ? Plugin.TimelineExecutor.Status : rotation.Status);
        Pair("循環模式", rotation.SelectedMode switch
        {
            XaiverFloatingMode.Auto => "自動",
            XaiverFloatingMode.Manual => "手動",
            _ => "關閉",
        });
        Pair("戰鬥中", combat ? "是" : "否");
        Pair("倒數", countdown is { } ms ? $"{ms / 1000f:0.00} 秒" : "未偵測到");
        Pair("詠唱中", casting ? "是" : "否");
        Pair("動畫鎖", timing.AnimationLock is { } lockSeconds ? $"{lockSeconds:0.000} 秒" : "未取得");
        Pair("GCD", timing.GcdRemaining is { } remaining
            ? remaining > .05f ? $"剩 {remaining:0.00} 秒" : "已就緒"
            : "未取得");
        Pair("下一步動作", candidate is { } c
            ? $"{UiZhTw.Label(c.Label)}　#{c.Row}（{(c.Stage == XaiverNextActionStage.Scheduled ? "起手待排程" : "循環候選")}）"
            : "尚無候選");
        if (diagnostic is { } d)
        {
            Pair("最近判定", $"{Stage(d.Stage)}／{Reason(d.Reason)}{(d.Row == 0 ? "" : $"　#{d.Row}")}");
            if (!string.IsNullOrWhiteSpace(d.Detail)) ImGui.TextWrapped(d.Detail);
        }
        else Pair("最近判定", "尚無近期紀錄");
    }

    private static void DrawPending(bool? nativeQueued, XaiverTimelineExecutor executor, int pending)
    {
        ImGui.TextUnformatted("技能佇列");
        ImGui.Separator();
        Pair("遊戲原生佇列", nativeQueued switch
        {
            true => "有一項待遊戲處理",
            false => "目前沒有待處理技能",
            null => "未取得",
        });
        Pair("時間軸起手", $"{pending} 項尚未處理");
        for (var i = 0; i < Math.Min(pending, MaxVisiblePending); i++)
        {
            if (executor.PeekPending(i) is not { } action) continue;
            var when = action.At < 0 ? $"倒數 {-action.At / 1000d:0.###} 秒" : $"戰鬥 +{action.At / 1000d:0.###} 秒";
            var kind = action.Kind switch
            {
                XaiverOpenerActionKind.Gcd => "GCD",
                XaiverOpenerActionKind.Ability => "插技",
                XaiverOpenerActionKind.Item => "物品",
                _ => "技能",
            };
            ImGui.TextWrapped($"{i + 1}. {when}　{kind}　{UiZhTw.Label(action.Label)}　#{action.Row}");
        }
        if (pending > MaxVisiblePending) ImGui.TextDisabled($"另有 {pending - MaxVisiblePending} 項。");
        ImGui.TextDisabled("即時循環候選不是已排入的技能。");
    }

    private static void DrawWeaveWindow(Timing timing, bool casting, int? confirmed)
    {
        ImGui.TextUnformatted("執行窗口");
        ImGui.Separator();
        if (timing.Cycle is not { } cycle || timing.GcdRemaining is not { } remaining || remaining <= .05f)
        {
            ImGui.TextDisabled("目前未觀察到可顯示的 GCD 窗口。");
            return;
        }
        var shortCycle = XaiverWeaveBudget.IsShortCycle(cycle);
        var slots = shortCycle ? 1 : 2;
        for (var i = 0; i < slots; i++)
        {
            if (i != 0) ImGui.SameLine();
            ImGui.BeginDisabled();
            ImGui.Button($"{(confirmed is null ? "未取得" : i < confirmed.Value ? "已接受" : "未使用")}##XaiverWeaveSlot{i}", new Vector2(66, 34));
            ImGui.EndDisabled();
        }
        Pair("窗口內能力技", confirmed is { } used
            ? $"{used} / {slots}（起手已由遊戲接受）" : $"未取得 / {slots}（依觀察到的 GCD 估計容量）");
        if (casting || timing.NativeQueued == true)
            Pair("窗口判定", casting ? "等待詠唱結束" : "等待原生佇列");
        else if (confirmed is { } count && timing.NativeQueued == false && timing.AnimationLock is { } anim)
            Pair("窗口判定", XaiverWeaveBudget.Check(count, remaining, shortCycle, anim) switch
            {
                XaiverWeaveCheck.Allowed => "符合一般插技窗口；仍須通過技能與職業條件",
                XaiverWeaveCheck.AnimationLock => "等待動畫鎖",
                XaiverWeaveCheck.ShortCycleLimit or XaiverWeaveCheck.CycleLimit => "已達插技數量上限",
                XaiverWeaveCheck.WouldClipGcd => "剩餘時間不足，避免延誤 GCD",
                _ => "無法確認",
            });
        else Pair("窗口判定", "未取得即時職業執行器的插技計數");
    }

    private static unsafe Timing ReadTiming()
    {
        var manager = ActionManager.Instance();
        if (manager == null) return default;
        float? lockSeconds = float.IsFinite(manager->AnimationLock) && manager->AnimationLock >= 0
            ? manager->AnimationLock : null;
        var gcd = manager->GetRecastGroupDetail(57);
        if (gcd == null) return new(manager->ActionQueued, lockSeconds, null, null);
        if (!gcd->IsActive) return new(manager->ActionQueued, lockSeconds, 0f, null);
        var total = gcd->Total;
        var elapsed = gcd->Elapsed;
        if (!float.IsFinite(total) || total <= 0 || !float.IsFinite(elapsed) || elapsed < 0)
            return new(manager->ActionQueued, lockSeconds, null, null);
        return new(manager->ActionQueued, lockSeconds, Math.Clamp(total - elapsed, 0f, total), total);
    }

    private static void Pair(string label, string value) => ImGui.TextWrapped($"{label}：{value}");
    private static string Stage(XaiverDecisionStage stage) => stage switch
    {
        XaiverDecisionStage.Activation => "啟動",
        XaiverDecisionStage.RotationGate => "循環門檻",
        XaiverDecisionStage.Candidate => "候選",
        _ => "提交",
    };
    private static string Reason(XaiverDecisionReason reason) => reason switch
    {
        XaiverDecisionReason.HostUnavailable => "遊戲狀態不可用",
        XaiverDecisionReason.JobDisabled => "職業未啟用",
        XaiverDecisionReason.SkillData => "技能資料未就緒",
        XaiverDecisionReason.TargetUnavailable => "目標不可用",
        XaiverDecisionReason.WaitingForCombat => "等待進入戰鬥",
        XaiverDecisionReason.Recovery => "循環恢復中",
        XaiverDecisionReason.ClientBusy => "原生佇列或詠唱忙碌",
        XaiverDecisionReason.AnimationLock => "動畫鎖尚未解除",
        XaiverDecisionReason.Recast => "冷卻中",
        XaiverDecisionReason.SkillDisabled => "技能未啟用",
        XaiverDecisionReason.NativeNotReady => "遊戲判定技能未就緒",
        XaiverDecisionReason.NoCandidate => "沒有合適候選",
        XaiverDecisionReason.Training => "練習模式只提示",
        XaiverDecisionReason.NativeRejected => "遊戲拒絕",
        XaiverDecisionReason.Accepted => "遊戲已接受（非命中）",
        XaiverDecisionReason.BurstHeldByJob => "職業保留爆發",
        _ => "未知",
    };
}
