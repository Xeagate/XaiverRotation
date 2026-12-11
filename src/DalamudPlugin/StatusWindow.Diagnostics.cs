using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed partial class StatusWindow
{
    private enum DiagnosticMode { Live, Offline, Teaching }
    private DiagnosticMode diagnosticMode;
    private bool diagnosticFollowJob = true;
    private uint diagnosticPick;
    private long diagnosticsLiveSince = long.MaxValue;
    private uint diagnosticsLiveJob;
    private bool diagnosticsInCombat;
    private bool diagnosticsOfflineOpened;
    private enum DiagnosticLane { Always, Gcd, OffGcd, Unknown }
    private readonly record struct DiagnosticRow(XaiverRotationDiagnostic Report, DiagnosticLane Lane, string Name);

    private static string DiagnosticFocus(uint job) => job switch
    {
        19 => "騎士：魔法連段、神聖魔法、保護與減傷",
        21 => "戰士：獸魂、原初解放、量譜溢出與自療",
        32 => "暗黑騎士：暗血、MP、至黑之夜與免費觸發",
        37 => "絕槍戰士：晶壤、爆發窗口、續劍連段",
        24 => "白魔法師：治療百合、苦難百合與實際補量需求",
        28 => "學者：以太超流、妖精與護盾／治療需求",
        33 => "占星術士：抽卡、配卡、團輔與治療窗口",
        40 => "賢者：蛇膽、蛇刺、護盾與治療需求",
        20 => "武僧：身形、脈輪、必殺技與爆發窗口",
        22 => "龍騎士：連段、側背身位與跳躍插技",
        30 => "忍者：結印順序、忍氣、爆發與忍術替換",
        34 => "武士：閃、劍氣、居合術與回返",
        39 => "鐮刀師：靈魂、衣裝量譜與附體連段",
        41 => "蝰蛇劍士：雙劍／合劍連段、身位與祖靈",
        23 => "吟遊詩人：歌曲、詩心、靈魂之聲與團輔",
        31 => "機工士：熱量、電量、野火、超荷、女王與插技窗口",
        38 => "舞者：舞步、幻扇、伶俐與團輔",
        25 => "黑魔法師：冰火循環、MP、異言與移動施法",
        27 => "召喚士：召喚階段、寶石與後續技能",
        35 => "赤魔法師：黑白魔元、連續詠唱與近戰爆發",
        42 => "繪靈法師：畫布、構想技能、調色與爆發",
        _ => "目前職業沒有診斷設定。",
    };

    private void DrawDiagnostics()
    {
        var current = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var now = Environment.TickCount64;
        bool inCombat = Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP &&
            Plugin.Condition[ConditionFlag.InCombat] &&
            Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 };
        if (diagnosticsLiveJob != current || diagnosticsInCombat != inCombat)
        {
            diagnosticsLiveJob = current;
            diagnosticsInCombat = inCombat;
            diagnosticsLiveSince = inCombat ? now : long.MaxValue;
        }

        ImGui.TextUnformatted("求解器狀態");
        ImGui.TextDisabled("動作可用性檢查與阻擋原因");
        ImGui.Checkbox("跟隨目前職業##diagnostics", ref diagnosticFollowJob);
        if (diagnosticFollowJob)
            diagnosticPick = XaiverRoleLab.Find(current).Row;
        else if (XaiverRoleLab.Find(diagnosticPick).Row == 0)
            diagnosticPick = XaiverRoleLab.Jobs[0].Row;
        var job = XaiverRoleLab.Find(diagnosticPick);
        if (!diagnosticFollowJob && ImGui.BeginCombo("診斷職業", $"{UiZhTw.Label(job.Code)}（{job.Code}）"))
        {
            foreach (var option in XaiverRoleLab.Jobs)
                if (ImGui.Selectable($"{UiZhTw.Label(option.Code)}（{option.Code}）##diagnostic-{option.Row}", diagnosticPick == option.Row))
                    diagnosticPick = option.Row;
            ImGui.EndCombo();
            job = XaiverRoleLab.Find(diagnosticPick);
        }
        if (job.Row == 0)
        {
            ImGui.TextDisabled("尚未讀到 PvE 戰鬥職業。取消跟隨可手動選擇職業。");
            return;
        }

        ImGui.TextUnformatted(DiagnosticFocus(job.Row));
        if (ImGui.RadioButton("即時判定", diagnosticMode == DiagnosticMode.Live)) diagnosticMode = DiagnosticMode.Live;
        ImGui.SameLine();
        if (ImGui.RadioButton("離線驗證", diagnosticMode == DiagnosticMode.Offline)) diagnosticMode = DiagnosticMode.Offline;
        ImGui.SameLine();
        if (ImGui.RadioButton("教學診斷", diagnosticMode == DiagnosticMode.Teaching)) diagnosticMode = DiagnosticMode.Teaching;
        ImGui.Spacing();

        if (diagnosticMode != DiagnosticMode.Offline) diagnosticsOfflineOpened = false;
        switch (diagnosticMode)
        {
            case DiagnosticMode.Offline:
                if (!diagnosticsOfflineOpened || labJob != job.Row)
                {
                    diagnosticsOfflineOpened = true;
                    labJob = job.Row;
                    roleResource = -1;
                    // The controls use this job's fixture; don't bring yesterday's result over.
                    PreviewResetForDiagnostics();
                }
                ImGui.TextDisabled("使用所選職業自己的模擬資料；不當作遊戲內驗收結果。");
                DrawJobLab(job.Row);
                return;
            case DiagnosticMode.Teaching:
                if (current != job.Row) ImGui.TextDisabled("切換至所選職業後才能讀取教學診斷。");
                else if (TeachingTiming is { } timing) ImGui.TextWrapped(timing());
                else ImGui.TextDisabled("目前沒有教學診斷資料。");
                return;
        }

        if (!inCombat || current != job.Row)
        {
            ImGui.TextDisabled(current != job.Row ? "切換至所選職業後，才能查看它的實戰判定。" :
                "目前沒有實戰判定。進入 PvE 戰鬥後，這裡只顯示本職業實際記錄。");
            return;
        }
        DrawLiveDecisionBoard(job.Row, now);
    }

    private void PreviewResetForDiagnostics()
    {
        preview = null;
        roleCombat = roleTarget = roleBurst = roleGcd = roleWeave = roleReady = roleNeedsHealing = true;
        roleArea = false;
    }

    private void DrawLiveDecisionBoard(uint job, long now)
    {
        var report = XaiverLiveDiagnostics.Recent.Snapshot(job)
            .Where(r => r.Tick >= diagnosticsLiveSince && now - r.Tick is >= 0 and <= 12_000)
            .GroupBy(r => (r.Row, Stage: r.Row == 0 ? r.Stage : XaiverDecisionStage.Candidate))
            .Select(g => g.First()).ToArray();
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        var rows = report.Select(r =>
        {
            if (r.Row == 0) return new DiagnosticRow(r, DiagnosticLane.Always, r.Stage switch
            {
                XaiverDecisionStage.Activation => "循環啟用",
                XaiverDecisionStage.RotationGate => "循環執行條件",
                _ => "一般判定",
            });
            if (!sheet.TryGetRow(r.Row, out var skill))
                return new DiagnosticRow(r, DiagnosticLane.Unknown, $"技能 {r.Row}");
            return new DiagnosticRow(r, skill.ActionCategory.RowId switch
            {
                2 or 3 => DiagnosticLane.Gcd,
                4 => DiagnosticLane.OffGcd,
                _ => DiagnosticLane.Unknown,
            }, UiZhTw.Label(skill.Name.ToString()));
        }).ToArray();

        var next = rows.FirstOrDefault();
        var stage = rows.Length == 0 ? "未觀測" : DiagnosticLaneLabel(next.Lane);
        if (ImGui.BeginTable("##job-diagnostic-summary", 4, ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingStretchSame))
        {
            ImGui.TableNextColumn(); Metric("已觀測", rows.Length.ToString());
            ImGui.TableNextColumn(); Metric("已接受", rows.Count(r => r.Report.Reason == XaiverDecisionReason.Accepted).ToString());
            ImGui.TableNextColumn(); Metric("未通過／等待", rows.Count(r => r.Report.Reason is not (XaiverDecisionReason.Accepted or XaiverDecisionReason.Training)).ToString());
            ImGui.TableNextColumn(); Metric("最近階段", stage);
            ImGui.EndTable();
        }
        ImGui.Spacing();
        if (ImGui.BeginTable("##job-diagnostic-lanes", 2, ImGuiTableFlags.SizingStretchSame))
        {
            ImGui.TableNextColumn();
            DrawDiagnosticLane(DiagnosticLane.Always, rows);
            DrawDiagnosticLane(DiagnosticLane.Gcd, rows);
            ImGui.TableNextColumn();
            DrawDiagnosticLane(DiagnosticLane.OffGcd, rows);
            if (rows.Any(r => r.Lane == DiagnosticLane.Unknown))
                DrawDiagnosticLane(DiagnosticLane.Unknown, rows);
            ImGui.Separator();
            ImGui.TextUnformatted("階段流");
            ImGui.TextWrapped("一般檢查 → 武器技／法術（GCD）→ 能力技（oGCD）");
            if (rows.Length == 0) ImGui.TextDisabled("沒有實際判定，不標記通過或異常。");
            else if (next.Report.Reason is not (XaiverDecisionReason.Accepted or XaiverDecisionReason.Training))
                ImGui.TextWrapped($"最近阻擋：{next.Name}｜{ExplainDiagnostic(next.Report.Reason)}");
            else
                ImGui.TextWrapped($"最近觀測：{next.Name}｜{ExplainDiagnostic(next.Report.Reason)}");
            ImGui.EndTable();
        }
        ImGui.TextDisabled("僅顯示本次開啟後最近 12 秒有紀錄的判定。技能未就緒、沒插技空間等可以是正常等待。");
    }

    private static void Metric(string name, string value)
    {
        ImGui.TextDisabled(name);
        ImGui.TextUnformatted(value);
    }

    private static void DrawDiagnosticLane(DiagnosticLane lane, DiagnosticRow[] rows)
    {
        var selected = rows.Where(r => r.Lane == lane).ToArray();
        ImGui.Separator();
        ImGui.TextUnformatted($"{DiagnosticLaneLabel(lane)}・{selected.Length} 項");
        if (selected.Length == 0) ImGui.TextDisabled("沒有觀測到判定");
        foreach (var row in selected)
        {
            var accepted = row.Report.Reason == XaiverDecisionReason.Accepted;
            var rejected = row.Report.Reason == XaiverDecisionReason.NativeRejected;
            var color = accepted ? new Vector4(.57f, .83f, .70f, 1) : rejected ?
                new Vector4(1, .60f, .61f, 1) : new Vector4(.86f, .74f, .51f, 1);
            ImGui.TextColored(color, accepted ? "✓" : rejected ? "!" : "·");
            ImGui.SameLine();
            ImGui.TextWrapped($"{row.Name}｜{ExplainDiagnostic(row.Report.Reason)}");
            if (!string.IsNullOrEmpty(row.Report.Detail)) ImGui.TextWrapped(row.Report.Detail);
            if (row.Report.NativeStatus != 0) ImGui.TextDisabled($"遊戲回報 {row.Report.NativeStatus}");
        }
        ImGui.Spacing();
    }

    private static string DiagnosticLaneLabel(DiagnosticLane lane) => lane switch
    {
        DiagnosticLane.Always => "一般（Always）", DiagnosticLane.Gcd => "GCD",
        DiagnosticLane.OffGcd => "oGCD", _ => "未分類",
    };

    private static string ExplainDiagnostic(XaiverDecisionReason reason) => reason switch
    {
        XaiverDecisionReason.Accepted => "遊戲已接受",
        XaiverDecisionReason.Training => "教學推薦，未施放",
        XaiverDecisionReason.NativeRejected => "遊戲拒絕技能",
        XaiverDecisionReason.NativeNotReady => "遊戲回報技能未就緒",
        XaiverDecisionReason.HostUnavailable => "遊戲狀態不可讀",
        XaiverDecisionReason.JobDisabled => "本職業未啟用",
        XaiverDecisionReason.SkillData => "未取得技能資料",
        XaiverDecisionReason.TargetUnavailable => "沒有可用目標",
        XaiverDecisionReason.WaitingForCombat => "等待進戰",
        XaiverDecisionReason.Recovery => "等待角色復歸",
        XaiverDecisionReason.ClientBusy => "等待已排隊技能或詠唱",
        XaiverDecisionReason.AnimationLock => "等待動畫鎖結束",
        XaiverDecisionReason.Recast => "等待公共冷卻",
        XaiverDecisionReason.SkillDisabled => "該技能已停用",
        XaiverDecisionReason.BurstHeldByJob => "本職業爆發策略要求保留",
        XaiverDecisionReason.InsufficientAoeTargets => "有效範圍目標不足",
        _ => "目前沒有符合條件的候選",
    };
}
