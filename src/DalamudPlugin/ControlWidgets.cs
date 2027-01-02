using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class ControlWidgets
{
    private static readonly Dictionary<uint,uint> RecastRows = new();
    private static readonly Dictionary<uint,string> RecastReferences = new()
    {
        [19]="Fast Blade",[20]="Bootshine",[21]="Heavy Swing",[22]="True Thrust",[23]="Heavy Shot",[24]="Stone",
        [25]="Fire",[27]="Ruin",[28]="Ruin",[30]="Spinning Edge",[31]="Split Shot",[32]="Hard Slash",[33]="Malefic",
        [34]="Hakaze",[35]="Jolt",[37]="Keen Edge",[38]="Cascade",[39]="Slice",[40]="Dosis",[41]="Steel Fangs",[42]="Fire in Red",
    };

    public static void DrawMode(CombatAutoRotation rotation, Configuration config)
    {
        var job = XaiverRoleLab.Find(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);
        var blocked = rotation.IsEnabled ? null : CombatAutoRotation.StartBlockedReason();
        var mayStart = blocked is null;
        var configured = Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP &&
            job.Capability == XaiverJobCapability.ManualStart && config.RotationEnabledFor(job.Row);
        var area = rotation.AreaPreferenceFor(config, job.Row);
        ImGui.BeginDisabled(!configured);
        if (ImGui.Checkbox("群體功能（全職業）", ref area)) rotation.TrySetAreaPreference(config, job.Row, area);
        ImGui.EndDisabled();
        ImGui.TextWrapped("開啟：實際技能可命中 3 個已交戰敵人時自動切群體；不足 3 個自動回單體。關閉：普通輸出維持單體。");
        if (config.AreaLegacyAmbiguous) DisabledWrapped("舊各職業群體設定不一致，暫保守關閉；請選擇共用開關。");
        if (rotation.PendingAreaMode is not null) DisabledWrapped("群體功能待套用。");

        if (rotation.IsEnabled)
        {
            if (XaiverWindowSurface.ControlButton("停止循環")) rotation.Stop();
        }
        else
        {
            ImGui.BeginDisabled(!mayStart);
            if (XaiverWindowSurface.ControlButton("啟用手動選敵", primary: true)) rotation.Start(config.AreaFor(job.Row));
            ImGui.EndDisabled();
            if (blocked is not null) ImGui.TextWrapped(blocked);
        }
    }

    public static void Header(CombatAutoRotation rotation)
    {
        var job = XaiverRoleLab.Find(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);
        var jobName = job.Code is null ? "未選職業" : $"{UiZhTw.Label(job.Code)}（{job.Code}）";
        var targetName = Plugin.TargetManager.Target?.Name.ToString() ?? "無目標";
        var status = Plugin.ClientState.IsPvP ? "PvP・已停用" :
            rotation.IsRunning ? (Plugin.IsTraining ? "練習中・只提示" : "循環執行中") :
            rotation.IsEnabled ? "已選模式・待戰鬥或目標" :
            Plugin.Condition[ConditionFlag.InCombat] ? "戰鬥中・待啟動" : "非戰鬥中";
        var inlineStatus = ImGui.CalcTextSize(jobName).X + ImGui.CalcTextSize(status).X +
            ImGui.GetStyle().ItemSpacing.X <= ImGui.GetContentRegionAvail().X;
        ImGui.TextWrapped(jobName);
        if (inlineStatus) ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        try { ImGui.TextWrapped(status); }
        finally { ImGui.PopStyleColor(); }
        ImGui.TextWrapped($"目標：{targetName}");
    }

    internal static void DisabledWrapped(string text)
    {
        ImGui.PushTextWrapPos(0);
        try { ImGui.TextDisabled(text); }
        finally { ImGui.PopTextWrapPos(); }
    }

    public static void GcdBar()
    {
        if (!TryReadRecast(out var elapsed, out var total))
        {
            DisabledWrapped("公共冷卻（GCD）：未取得");
            return;
        }
        var remain = Math.Clamp(total - elapsed, 0, total);
        XaiverWindowSurface.ResourceBar(Math.Clamp(elapsed / total, 0, 1),
            $"公共冷卻（GCD）　{remain:F2} / {total:F2} 秒", Plugin.GcdBarHeight);
    }

    private static unsafe bool TryReadRecast(out float elapsed, out float total)
    {
        elapsed = total = 0;
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { } actor ||
            !RecastReferences.TryGetValue(actor.ClassJob.RowId, out var baseline))
            return false;
        var job = actor.ClassJob.RowId;
        if (!RecastRows.TryGetValue(job, out var row))
        {
            uint baseClass = job switch { 19=>1, 20=>2, 21=>3, 22=>4, 23=>5, 24=>6, 25=>7, 27 or 28=>26, 30=>29, _=>job };
            foreach (var x in XaiverLocalActionRows.KnownPveRows())
                if (!x.IsPvP && (x.ClassJob.RowId == job || x.ClassJob.RowId == baseClass) && XaiverLocalActionRows.Key(x) == baseline)
                {
                    if (row != 0) return false;
                    row = x.RowId;
                }
            if (row == 0) return false;
            RecastRows[job] = row;
        }
        var am = ActionManager.Instance();
        if (am == null) return false;
        var adjusted = am->GetAdjustedActionId(row);
        if (adjusted == 0) return false;
        total = am->GetRecastTime(ActionType.Action, adjusted);
        elapsed = am->IsRecastTimerActive(ActionType.Action,adjusted)
            ? am->GetRecastTimeElapsed(ActionType.Action, adjusted) : total;
        return float.IsFinite(total) && float.IsFinite(elapsed) && total > 0 && elapsed >= 0;
    }

    internal static unsafe void DrawNextAction(CombatAutoRotation rotation, bool traceTeachingHud = false)
    {
        ImGui.TextUnformatted("下一招與預計目標");
        if (traceTeachingHud && XaiverTeachingFrameTrace.Recording)
            XaiverTeachingFrameTrace.Hud(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0, 0, 0, "no-candidate");
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor)
        {
            DisabledWrapped("目前沒有可讀取的 PvE 戰鬥資料。");
            return;
        }
        if (Plugin.TimelineSkillForThisDraw is { } timed && timed.Job == actor.ClassJob.RowId)
        {
            ImGui.TextWrapped($"時間軸技能提示：{UiZhTw.Label(timed.Label)}");
            DisabledWrapped("只提示，不送出技能。");
            if (traceTeachingHud && XaiverTeachingFrameTrace.Recording)
                XaiverTeachingFrameTrace.Hud(actor.ClassJob.RowId, 0, timed.ActionId, "timeline-job-cue");
            return;
        }
        if (!rotation.IsEnabled || rotation.ActiveJob != actor.ClassJob.RowId)
        {
            DisabledWrapped("循環未啟用，不推估下一招。");
            return;
        }

        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        if ((inCombat || Plugin.TimelineExecutor.Active) &&
            Plugin.NextAction.Read(Environment.TickCount64) is { } candidate &&
            (candidate.Stage != XaiverNextActionStage.Scheduled || Plugin.TimelineExecutor.Active))
        {
            var source = candidate.Stage == XaiverNextActionStage.Scheduled ? "時間軸下一步" :
                Plugin.IsTraining ? "練習建議" : "即時候選（尚未送出）";
            ImGui.TextWrapped($"{source}：{UiZhTw.Label(candidate.Label)}");
            ImGui.TextWrapped($"預計目標：{ActionTargetLabel(actor.GameObjectId, candidate.Target)}");
            if (traceTeachingHud && XaiverTeachingFrameTrace.Recording)
                XaiverTeachingFrameTrace.Hud(actor.ClassJob.RowId, candidate.Target, candidate.Row, candidate.Stage.ToString());
            if (candidate.Stage == XaiverNextActionStage.Scheduled) DisabledWrapped("等待起手時機或動作就緒。");
            else if (!Plugin.IsTraining) DisabledWrapped("遊戲尚未接受此候選。");
            return;
        }
        if (inCombat && rotation.ActiveJob == 31 && rotation.SelectedEncounterTarget != 0 &&
            rotation.MachinistOpenerStep != XaiverMachinistOpener.Done)
        {
            ImGui.TextWrapped($"機工士起手下一步：{XaiverInCombatOpener.Label(rotation.MachinistOpenerStep)}");
            if (traceTeachingHud && XaiverTeachingFrameTrace.Recording)
                XaiverTeachingFrameTrace.Hud(actor.ClassJob.RowId, rotation.SelectedEncounterTarget, 0,
                    $"opener-label:{rotation.MachinistOpenerStep}");
            ImGui.TextWrapped($"預計目標：{ActionTargetLabel(actor.GameObjectId, rotation.SelectedEncounterTarget)}");
            DisabledWrapped("依即時技能條件決定是否送出。");
            return;
        }
        if (!inCombat)
        {
            DisabledWrapped(rotation.PostCombatStopSeconds is { } seconds
                ? $"已離戰，將於 {seconds} 秒後關閉循環。"
                : "等待進入戰鬥或已預備的時間軸倒數。");
            return;
        }

        var manager = ActionManager.Instance();
        if (rotation.WaitingForTarget)
            ImGui.TextWrapped("等待可用的 PvE 目標，尚未選定下一招。");
        else if (manager == null)
            DisabledWrapped("無法取得技能狀態。");
        else if (manager->ActionQueued)
            DisabledWrapped("等待遊戲處理已排入的技能。");
        else if (actor.IsCasting)
            DisabledWrapped("詠唱中，尚未確定下一招。");
        else if (float.IsFinite(manager->AnimationLock) && manager->AnimationLock > 0)
            DisabledWrapped($"動畫鎖：{manager->AnimationLock:F2} 秒。");
        else if (TryReadRecast(out var elapsed, out var total) && total - elapsed > .05f)
            DisabledWrapped($"GCD 尚有 {total - elapsed:F2} 秒，沒有可確認的插技候選。");
        else DisabledWrapped("等待符合條件的技能或目標；尚未決定下一招。");
    }

    private static string ActionTargetLabel(ulong player, ulong target)
    {
        // The sentinel is not a selected opponent. Never replace it with the UI's current target.
        if (target == 0) return "尚未確認";
        if (target == player) return "自身";
        if (target == 0xE000_0000) return "自身／不需指定";
        var selected = Plugin.ObjectTable.SearchById(target);
        return selected is null || selected.GameObjectId != target
            ? "已無法確認目標" : selected.Name.ToString();
    }

    public static void DrawTrace(bool compact, bool includeTraining = true)
    {
        var playback = Plugin.TimelinePlayback;
        if (playback.InProgress && playback.LatestCue is { } cue && playback.Elapsed - cue.At is >= 0 and <= 4500)
            ActionTimelineWindow.DrawCueText($"時間軸：{ActionTimelineWindow.CueLabel(cue)}");
        if (Plugin.IsTraining)
        {
            if (!includeTraining) return;
            DisabledWrapped("練習模式・不會送出技能");
            if (Plugin.TrainingHint.Read(Environment.TickCount64) is { } hint)
            {
                var action = Plugin.DataManager.GetExcelSheet<GameAction>();
                if (action.TryGetRow(hint.Row, out var iconRow) && iconRow.Icon != 0 &&
                    Plugin.Textures.TryGetFromGameIcon(new GameIconLookup((uint)iconRow.Icon), out var icon) &&
                    icon.TryGetWrap(out var iconWrap, out _))
                {
                    ImGui.Image(iconWrap.Handle, new Vector2(compact ? 34f : 48f));
                    ImGui.SameLine();
                }
                ImGui.TextWrapped($"建議：{UiZhTw.Label(hint.Name)}");
            }
            else DisabledWrapped("等待可用技能或戰鬥目標。");
            return;
        }
        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        var now = inCombat ? Environment.TickCount64 : 0;
        var trace = Plugin.Trace.NewestFirst();
        if (trace.Count == 0)
        {
            DisabledWrapped("尚未送出技能。");
            return;
        }
        var last = trace[0];
        var drawIcon = false;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (sheet.TryGetRow(last.Row, out var row) && row.Icon != 0 &&
            Plugin.Textures.TryGetFromGameIcon(new GameIconLookup((uint)row.Icon), out var texture) &&
            texture.TryGetWrap(out var wrap, out _))
        {
            var side = compact ? 34f : 48f;
            var feedback = inCombat && Plugin.ShowsSkillPressFeedback
                ? XaiverSkillPressFrame.Sample(now, last.Tick) : default;
            if (feedback.Flash > 0)
            {
                var start = ImGui.GetCursorScreenPos();
                var size = new Vector2(side);
                // Reserve a stable box: only the icon moves a pixel or two, never the surrounding layout.
                ImGui.Dummy(size);
                var draw = ImGui.GetWindowDrawList();
                var inset = new Vector2(side * .045f * feedback.Press);
                var pressed = new Vector2(0, side * .035f * feedback.Press);
                draw.AddImage(wrap.Handle, start + inset + pressed, start + size - inset + pressed,
                    Vector2.Zero, Vector2.One, 0xFFFFFFFFu);
                var alpha = (uint)(190 * feedback.Flash) << 24;
                draw.AddRect(start, start + size, alpha | 0x00FFFFFFu, 4, ImDrawFlags.RoundCornersAll, 1.5f);
            }
            else ImGui.Image(wrap.Handle, new Vector2(side));
            drawIcon = true;
        }
        if (drawIcon) ImGui.SameLine();
        ImGui.BeginGroup();
        DisabledWrapped(inCombat ? "最近送出・不等於命中" : "非戰鬥中・僅顯示最近紀錄");
        ImGui.TextWrapped(UiZhTw.Label(last.Name));
        ImGui.EndGroup();
        if (!compact)
        {
            ImGui.Spacing();
            for (var i = 1; i < trace.Count; i++)
            {
                var entry = trace[i];
                if (inCombat)
                {
                    var seconds = Math.Max(0, now - entry.Tick) / 1000d;
                    ImGui.BulletText($"{seconds:F1} 秒前　{UiZhTw.Label(entry.Name)}");
                }
                else
                {
                    ImGui.BulletText(UiZhTw.Label(entry.Name));
                }
            }
        }
    }
}
