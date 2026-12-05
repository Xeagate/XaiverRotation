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
    internal static void Draw(CombatAutoRotation rotation, XaiverAppearance appearance)
    {
        var palette = XaiverQueuePalette.Resolve(appearance.Look, Plugin.UsesNativeGlass ? appearance.PanelOpacity() : 1f);
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            Plugin.Condition[ConditionFlag.Unconscious])
        {
            DrawLayout(null, palette,
                () => DrawMetrics(palette, [("執行器狀態", "未取得"), ("戰鬥中", "—"), ("倒數", "—"),
                    ("詠唱中", "—"), ("動畫鎖", "—"), ("循環模式", "—"), ("GCD", "—"),
                    ("下一步動作", "—"), ("最近判定", "目前無法讀取 PvE 狀態")]),
                () => ImGui.TextDisabled("目前無法讀取技能佇列。"),
                () => DrawWeaveWindow(palette, default, false, null));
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

        void Decision() => DrawDecision(palette, rotation, combat, countdown, player.IsCasting, timing, candidate, diagnostic, openerActive);
        void Queue() => DrawPending(palette, timing.NativeQueued, executor, pending);
        void Window() => DrawWeaveWindow(palette, timing, player.IsCasting, openerActive ? executor.ConfirmedWeaves : null);

        DrawLayout(pending + (timing.NativeQueued == true ? 1 : 0), palette, Decision, Queue, Window);
    }

    private static void DrawLayout(int? pending, XaiverQueuePalette palette, Action decision, Action queue, Action window)
    {
        var width = ImGui.GetContentRegionAvail().X;
        var em = ImGui.GetFontSize();
        var sideBySide = width >= em * 49f;
        // The taller left card mirrors the reference, while the two right cards remain independent.
        var decisionRows = (sideBySide ? width * .60f : width) >= em * 30f ? 8 : 15;
        var line = em * 2f + ImGui.GetStyle().ItemSpacing.Y + 2f;
        var decisionHeight = em * 5f + decisionRows * line;
        var queueHeight = em * 7.5f + Math.Min(pending ?? 0, MaxVisiblePending) * line;
        var windowHeight = em * 15f;

        void Left() => Card(palette, "XaiverQueueDecisionCard", "判定鏈", decisionHeight, decision);
        void Right()
        {
            Card(palette, "XaiverPendingQueueCard", "技能佇列", queueHeight, queue, pending is { } count ? $"{count} 項待執行" : "未取得");
            ImGui.Dummy(new Vector2(1, em * .75f));
            Card(palette, "XaiverWeaveWindowCard", "執行窗口", windowHeight, window);
        }

        if (!sideBySide) { Left(); Right(); }
        else if (ImGui.BeginTable("##XaiverQueueColumns", 2, ImGuiTableFlags.SizingStretchProp))
        {
            try
            {
                ImGui.TableSetupColumn("判定鏈", ImGuiTableColumnFlags.WidthStretch, 1.66f);
                ImGui.TableSetupColumn("佇列與窗口", ImGuiTableColumnFlags.WidthStretch, 1f);
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); Left();
                ImGui.TableNextColumn(); Right();
            }
            finally { ImGui.EndTable(); }
        }
        ImGui.TextDisabled("唯讀監看：不會額外排入或送出技能。");
    }

    private static void Card(XaiverQueuePalette palette, string id, string heading, float height, Action body, string? caption = null)
    {
        var em = ImGui.GetFontSize();
        ImGui.PushStyleColor(ImGuiCol.ChildBg, palette.CardFill.ToAbgr());
        ImGui.PushStyleColor(ImGuiCol.Border, palette.Border.ToAbgr());
        ImGui.PushStyleColor(ImGuiCol.Text, palette.CardText.ToAbgr());
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, em * .78f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(em, em * .88f));
        var visible = ImGui.BeginChild(id, new Vector2(0, height), true);
        try
        {
            if (!visible) return;
            var x = ImGui.GetCursorPosX();
            var width = ImGui.GetContentRegionAvail().X;
            ImGui.TextUnformatted(heading);
            if (caption is not null && width > ImGui.CalcTextSize(heading + caption).X + em)
            {
                ImGui.SameLine();
                ImGui.SetCursorPosX(x + width - ImGui.CalcTextSize(caption).X);
                ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(palette.CardCaption.ToAbgr()), caption);
            }
            else if (caption is not null) ImGui.TextUnformatted(caption);
            ImGui.Dummy(new Vector2(1, em * .65f));
            body();
        }
        finally
        {
            ImGui.EndChild();
            ImGui.PopStyleVar(3);
            ImGui.PopStyleColor(3);
        }
    }

    private static void DrawDecision(XaiverQueuePalette palette, CombatAutoRotation rotation, bool combat, long? countdown, bool casting, Timing timing,
        XaiverNextActionCandidate? candidate, XaiverRotationDiagnostic? diagnostic, bool openerActive)
    {
        var mode = rotation.SelectedMode switch
        {
            XaiverFloatingMode.Auto => "自動",
            XaiverFloatingMode.Manual => "手動",
            _ => "關閉",
        };
        var next = candidate is { } c ? $"{UiZhTw.Label(c.Label)}　#{c.Row}" : "—";
        var recast = timing.GcdRemaining is { } remaining ? remaining > .05f ? $"剩 {remaining:0.00} 秒" : "已就緒" : "未取得";
        DrawMetrics(palette, [
            ("執行器狀態", openerActive ? Plugin.TimelineExecutor.Status : rotation.Status),
            ("戰鬥中", combat ? "是" : "否"),
            ("倒數", countdown is { } ms ? $"{ms / 1000f:0.00} 秒" : "未偵測到"),
            ("詠唱中", casting ? "是" : "否"),
            ("動畫鎖", timing.AnimationLock is { } lockSeconds ? $"{lockSeconds:0.000} 秒" : "未取得"),
            ("循環模式", mode),
            ("GCD", recast),
            ("原生佇列", timing.NativeQueued is { } queued ? queued ? "有待執行" : "空" : "未取得"),
            ("起手執行中", openerActive ? "是" : "否"),
            ("取得候選", candidate is { } planned
                ? planned.Stage == XaiverNextActionStage.Scheduled ? "起手待排程" : "循環候選" : "尚無候選"),
            ("下一步動作", next),
            ("最近判定階段", diagnostic is { } d ? Stage(d.Stage) : "尚無近期紀錄"),
            ("最近判定原因", diagnostic is { } reason ? Reason(reason.Reason) : "—"),
            ("判定技能", diagnostic is { Row: > 0 } action ? $"#{action.Row}" : "—"),
            ("判定詳情", diagnostic is { } detail && !string.IsNullOrWhiteSpace(detail.Detail) ? detail.Detail : "—"),
        ]);
    }

    private static void DrawMetrics(XaiverQueuePalette palette, (string Label, string Value)[] rows)
    {
        var wide = ImGui.GetContentRegionAvail().X >= ImGui.GetFontSize() * 27f;
        if (!wide || !ImGui.BeginTable("##XaiverDecisionMetrics", 2, ImGuiTableFlags.SizingStretchSame))
        {
            foreach (var (label, value) in rows) Pair(palette, label, value);
            return;
        }
        try
        {
            var halfway = (rows.Length + 1) / 2;
            for (var i = 0; i < halfway; i++)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); Pair(palette, rows[i].Label, rows[i].Value);
                ImGui.TableNextColumn();
                if (i + halfway < rows.Length) Pair(palette, rows[i + halfway].Label, rows[i + halfway].Value);
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static void DrawPending(XaiverQueuePalette palette, bool? nativeQueued, XaiverTimelineExecutor executor, int pending)
    {
        if (nativeQueued == false && pending == 0)
            ImGui.TextUnformatted("目前沒有待執行的動作。");
        else if (nativeQueued == true)
            Pair(palette, "遊戲原生佇列", "有一項待遊戲處理");
        else if (nativeQueued is null)
            ImGui.TextDisabled("未取得遊戲原生佇列。");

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
            Pair(palette, $"{i + 1}. {when}・{kind}", $"{UiZhTw.Label(action.Label)}　#{action.Row}");
        }
        if (pending > MaxVisiblePending) ImGui.TextDisabled($"另有 {pending - MaxVisiblePending} 項。");
        ImGui.TextDisabled("即時循環候選不是已排入的技能。");
    }

    private static void DrawWeaveWindow(XaiverQueuePalette palette, Timing timing, bool casting, int? confirmed)
    {
        var cycleActive = timing.Cycle is { } && timing.GcdRemaining is > .05f;
        var shortCycle = timing.Cycle is { } cycle && XaiverWeaveBudget.IsShortCycle(cycle);
        var slots = shortCycle ? 1 : 2;
        var em = ImGui.GetFontSize();
        var slotSize = new Vector2(em * 3f, em * 4.45f);
        var gap = em * .75f;
        ImGui.Dummy(new Vector2(1, em * .7f));
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var left = start.X + Math.Max(0, (width - slots * slotSize.X - (slots - 1) * gap) / 2);
        var draw = ImGui.GetWindowDrawList();
        for (var i = 0; i < slots; i++)
        {
            var pos = new Vector2(left + i * (slotSize.X + gap), start.Y);
            var used = cycleActive && confirmed is { } count && i < count;
            draw.AddRectFilled(pos, pos + slotSize, (used ? palette.UsedSlot : palette.TileFill).ToAbgr(), em * .65f);
            draw.AddRect(pos, pos + slotSize, palette.Border.ToAbgr(), em * .65f);
        }
        ImGui.Dummy(new Vector2(width, slotSize.Y));
        ImGui.Dummy(new Vector2(1, em * .35f));
        Pair(palette, "窗口內能力技", cycleActive
            ? confirmed is { } confirmedCount ? $"{confirmedCount} / {slots}" : $"未取得 / {slots}"
            : "—");
        if (!cycleActive || timing.GcdRemaining is not { } remaining)
        {
            ImGui.TextDisabled("未觀察到進行中的 GCD 窗口。");
            return;
        }
        if (casting || timing.NativeQueued == true)
            Pair(palette, "窗口判定", casting ? "等待詠唱結束" : "等待原生佇列");
        else if (confirmed is { } count && timing.NativeQueued == false && timing.AnimationLock is { } anim)
            Pair(palette, "窗口判定", XaiverWeaveBudget.Check(count, remaining, shortCycle, anim) switch
            {
                XaiverWeaveCheck.Allowed => "可插技，仍須符合技能條件",
                XaiverWeaveCheck.AnimationLock => "等待動畫鎖",
                XaiverWeaveCheck.ShortCycleLimit or XaiverWeaveCheck.CycleLimit => "已達插技上限",
                XaiverWeaveCheck.WouldClipGcd => "剩餘時間不足",
                _ => "無法確認",
            });
        else ImGui.TextDisabled("格數為估計容量；未取得即時循環插技計數。");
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

    private static void Pair(XaiverQueuePalette palette, string label, string value)
    {
        var em = ImGui.GetFontSize();
        var width = Math.Max(1f, ImGui.GetContentRegionAvail().X);
        var size = new Vector2(width, em * 2f);
        var at = ImGui.GetCursorScreenPos();
        ImGui.Dummy(size);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, palette.TileFill.ToAbgr(), em * .52f);
        var pad = em * .62f;
        if (width < pad * 2) return;
        var textY = at.Y + (size.Y - em) * .5f;
        var split = at.X + width * .50f;
        draw.PushClipRect(at + new Vector2(pad, 0), new Vector2(split - pad * .25f, at.Y + size.Y), true);
        draw.AddText(new Vector2(at.X + pad, textY), palette.Label.ToAbgr(), label);
        draw.PopClipRect();
        var valueWidth = ImGui.CalcTextSize(value).X;
        var valueX = Math.Max(split, at.X + width - pad - valueWidth);
        draw.PushClipRect(new Vector2(split, at.Y), at + size - new Vector2(pad, 0), true);
        draw.AddText(new Vector2(valueX, textY), (value is "否" or "關閉" ? palette.Attention : palette.Value).ToAbgr(), value);
        draw.PopClipRect();
        if ((valueWidth > width * .50f - pad || ImGui.CalcTextSize(label).X > width * .50f - pad * 1.25f) &&
            ImGui.IsMouseHoveringRect(at, at + size))
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted($"{label}：{value}");
            ImGui.EndTooltip();
        }
    }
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
