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
    private const int DiagnosticWindowMs = 12_000;
    private const int DiagnosticMetricColumns = 3;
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
        var loggedIn = Plugin.ClientState.IsLoggedIn;
        var pvp = loggedIn && Plugin.ClientState.IsPvP;
        var alive = Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 };
        bool inCombat = loggedIn && !pvp && alive && Plugin.Condition[ConditionFlag.InCombat];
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
        if (job.Row != 0 && diagnosticMode != DiagnosticMode.Live)
            ImGui.TextWrapped(DiagnosticFocus(job.Row));
        if (ImGui.RadioButton("即時判定", diagnosticMode == DiagnosticMode.Live)) diagnosticMode = DiagnosticMode.Live;
        ImGui.SameLine();
        if (ImGui.RadioButton("離線驗證", diagnosticMode == DiagnosticMode.Offline)) diagnosticMode = DiagnosticMode.Offline;
        ImGui.SameLine();
        if (ImGui.RadioButton("教學診斷", diagnosticMode == DiagnosticMode.Teaching)) diagnosticMode = DiagnosticMode.Teaching;
        ImGui.Spacing();

        if (diagnosticMode != DiagnosticMode.Offline) diagnosticsOfflineOpened = false;
        if (job.Row == 0 && diagnosticMode != DiagnosticMode.Live)
        {
            ImGui.TextDisabled("尚未讀到 PvE 戰鬥職業。取消跟隨可手動選擇職業。");
            return;
        }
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

        var context = !loggedIn ? "尚未登入" :
            pvp ? "PvP・不採樣" :
            job.Row == 0 ? "尚未取得戰鬥職業" :
            current != job.Row ? "職業不符" :
            !alive ? "角色無法行動" : inCombat ? "PvE 戰鬥中" : "戰鬥外";
        var canRead = inCombat && job.Row != 0 && current == job.Row;
        DrawLiveDecisionBoard(job, now, canRead, context);
    }

    private void PreviewResetForDiagnostics()
    {
        preview = null;
        roleCombat = roleTarget = roleBurst = roleGcd = roleWeave = roleReady = roleNeedsHealing = true;
        roleArea = false;
    }

    private void DrawLiveDecisionBoard(XaiverJobEntry selected, long now, bool canRead, string context)
    {
        var job = selected.Row;
        var rows = canRead ? ReadLiveDiagnosticRows(job, now) : Array.Empty<DiagnosticRow>();
        var hasSamples = rows.Length != 0;

        ImGui.TextUnformatted("即時判定｜本場監控");
        var jobLabel = job == 0 ? "未取得職業" : $"{UiZhTw.Label(selected.Code)}（{selected.Code}）";
        ImGui.TextWrapped($"職業：{jobLabel}　｜　戰鬥狀態：{context}");
        if (job != 0) ImGui.TextWrapped(DiagnosticFocus(job));
        ImGui.TextDisabled(hasSamples ? "資料來源：本場實際判定・最近 12 秒" : "資料來源：等待本場實際判定");

        if (job != 0) XaiverDecisionPanel.DrawAnonymousExport(job);
        var metricColumns = DiagnosticColumns(DiagnosticMetricColumns, 11f);
        if (ImGui.BeginTable("##job-diagnostic-summary", metricColumns,
            ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInner | ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                var accepted = rows.Count(r => r.Report.Reason == XaiverDecisionReason.Accepted);
                var rejected = rows.Count(r => r.Report.Reason == XaiverDecisionReason.NativeRejected);
                DiagnosticMetric("本窗已觀測", hasSamples ? rows.Length.ToString() : "—");
                DiagnosticMetric("遊戲已接受", hasSamples ? accepted.ToString() : "—");
                DiagnosticMetric("遊戲已拒絕", hasSamples ? rejected.ToString() : "—");
            }
            finally { ImGui.EndTable(); }
        }

        ImGui.Spacing();
        if (!hasSamples)
        {
            var reason = canRead
                ? "最近 12 秒尚未收到本職業的實際判定。未取得資料，不會標記為通過或失敗。"
                : context switch
                {
                    "尚未登入" => "登入並切換至 PvE 戰鬥職業後，才能讀取實戰診斷。",
                    "PvP・不採樣" => "這裡只顯示 PvE 實戰判定，不混入 PvP 資料。",
                    "尚未取得戰鬥職業" => "切換至支援的 PvE 戰鬥職業後，即可開始觀測。",
                    "職業不符" => "切換至所選職業或開啟「跟隨目前職業」後，才能讀取實戰判定。",
                    "角色無法行動" => "暫停採樣；角色復歸後重新顯示本職業判定。",
                    _ => "進入 PvE 戰鬥後，這裡會顯示本職業的實際判定。",
                };
            if (BeginDiagnosticCard("##diagnostics-live-empty"))
            {
                try
                {
                    DiagnosticCell();
                    ImGui.TextUnformatted("尚無本場判定");
                    ImGui.TextWrapped(reason);
                }
                finally { ImGui.EndTable(); }
            }
            return;
        }

        var latest = rows[0];
        if (BeginDiagnosticCard("##diagnostics-live-latest"))
        {
            try
            {
                DiagnosticCell();
                ImGui.TextUnformatted($"最近一次判定　｜　{DiagnosticStageLabel(latest.Report.Stage)}");
                DrawDiagnosticResult(latest);
            }
            finally { ImGui.EndTable(); }
        }

        ImGui.Spacing();
        DrawWaitingConditions(rows);

        ImGui.Spacing();
        ImGui.TextUnformatted("近期判定明細");
        ImGui.TextWrapped("依技能分類，只保留各技能或一般階段的最近判定。等待冷卻、動畫鎖不代表技能失敗。");
        var laneColumns = DiagnosticColumns(2, 21f);
        if (ImGui.BeginTable("##job-diagnostic-lanes", laneColumns,
            ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInner | ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawDiagnosticLane(DiagnosticLane.Always, rows);
                DrawDiagnosticLane(DiagnosticLane.Gcd, rows);
                DrawDiagnosticLane(DiagnosticLane.OffGcd, rows);
                if (rows.Any(r => r.Lane == DiagnosticLane.Unknown))
                    DrawDiagnosticLane(DiagnosticLane.Unknown, rows);
            }
            finally { ImGui.EndTable(); }
        }
    }

    private DiagnosticRow[] ReadLiveDiagnosticRows(uint job, long now)
    {
        var report = XaiverLiveDiagnostics.Recent.Snapshot(job)
            .Where(r => r.Tick >= diagnosticsLiveSince && now - r.Tick is >= 0 and <= DiagnosticWindowMs)
            .GroupBy(r => (r.Row, Stage: r.Row == 0 ? r.Stage : XaiverDecisionStage.Candidate))
            .Select(g => g.First()).ToArray();
        if (report.Length == 0) return Array.Empty<DiagnosticRow>();
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        return report.Select(r =>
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
    }

    private static int DiagnosticColumns(int preferred, float minimumEm)
    {
        var minWidth = minimumEm * ImGui.GetFontSize() + 2 * ImGui.GetStyle().CellPadding.X;
        return ImGui.GetContentRegionAvail().X >= minWidth * preferred ? preferred : 1;
    }

    private static bool BeginDiagnosticCard(string id) => ImGui.BeginTable(id, 1,
        ImGuiTableFlags.BordersOuter | ImGuiTableFlags.SizingStretchSame);

    private void DiagnosticCell()
    {
        ImGui.TableNextColumn();
        ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg,
            appearance.Look.SecondaryBackground.WithAlpha(1f).ToAbgr());
    }

    private void DiagnosticMetric(string name, string value)
    {
        DiagnosticCell();
        ImGui.TextUnformatted(name);
        ImGui.TextUnformatted(value);
    }

    private void DrawDiagnosticLane(DiagnosticLane lane, DiagnosticRow[] rows)
    {
        DiagnosticCell();
        var selected = rows.Where(r => r.Lane == lane).ToArray();
        ImGui.TextUnformatted($"{DiagnosticLaneLabel(lane)}・{selected.Length} 項");
        ImGui.Separator();
        if (selected.Length == 0) ImGui.TextWrapped("沒有觀測到判定");
        foreach (var row in selected)
        {
            DrawDiagnosticResult(row);
            ImGui.Spacing();
        }
    }

    private static bool IsDiagnosticWait(XaiverDecisionReason reason) => XaiverDiagnosticReasonPolicy.IsExplicitWait(reason) || reason is
        XaiverDecisionReason.TargetUnavailable or XaiverDecisionReason.WaitingForCombat or XaiverDecisionReason.Recovery or
        XaiverDecisionReason.ClientBusy or XaiverDecisionReason.AnimationLock or XaiverDecisionReason.Recast or
        XaiverDecisionReason.NativeNotReady or XaiverDecisionReason.BurstHeldByJob or XaiverDecisionReason.InsufficientAoeTargets;

    private void DrawWaitingConditions(DiagnosticRow[] rows)
    {
        var waits = rows.Where(r => IsDiagnosticWait(r.Report.Reason)).ToArray();
        if (!BeginDiagnosticCard("##diagnostics-live-waits")) return;
        try
        {
            DiagnosticCell();
            ImGui.TextUnformatted($"等待條件　｜　{waits.Length} 項");
            if (waits.Length == 0)
                ImGui.TextWrapped("最近觀測沒有等待條件；未記錄的判定不代表已通過。");
            const int previewCount = 6;
            foreach (var row in waits.Take(previewCount))
            {
                ImGui.Separator();
                DrawDiagnosticResult(row);
            }
            if (waits.Length > previewCount &&
                ImGui.TreeNode($"其他 {waits.Length - previewCount} 項等待條件##MoreDiagnosticWaits"))
            {
                try
                {
                    foreach (var row in waits.Skip(previewCount))
                    {
                        ImGui.Separator();
                        DrawDiagnosticResult(row);
                    }
                }
                finally { ImGui.TreePop(); }
            }
        }
        finally { ImGui.EndTable(); }
    }

    private void DrawDiagnosticResult(DiagnosticRow row)
    {
        var light = appearance.Look.IsLight;
        var (label, ink) = row.Report.Reason switch
        {
            XaiverDecisionReason.Accepted => ("接受", light ? 0x07533Eu : 0x91E6BFu),
            XaiverDecisionReason.NativeRejected => ("拒絕", light ? 0x802332u : 0xF5A6AFu),
            XaiverDecisionReason.Training => ("教學", light ? 0x244F79u : 0xACD8FFu),
            _ when IsDiagnosticWait(row.Report.Reason) => ("等待", light ? 0x693E1Au : 0xF5D393u),
            _ => ("未送出", light ? 0x44546Au : 0xCFD8E4u),
        };
        ImGui.PushStyleColor(ImGuiCol.Text, XaiverColor.FromHex(ink).ToAbgr());
        try { ImGui.TextUnformatted($"【{label}】"); }
        finally { ImGui.PopStyleColor(); }
        if (ImGui.CalcTextSize(row.Name).X <= ImGui.GetContentRegionAvail().X -
            ImGui.CalcTextSize($"【{label}】").X - ImGui.GetStyle().ItemSpacing.X)
            ImGui.SameLine();
        ImGui.TextWrapped(row.Name);
        ImGui.TextWrapped($"原因：{ExplainDiagnostic(row.Report.Reason)}");
        if (!string.IsNullOrEmpty(row.Report.Detail)) ImGui.TextWrapped(row.Report.Detail);
        if (row.Report.NativeStatus != 0) ImGui.TextWrapped($"遊戲回報：{row.Report.NativeStatus}");
    }

    private static string DiagnosticStageLabel(XaiverDecisionStage stage) => stage switch
    {
        XaiverDecisionStage.Activation => "啟用檢查",
        XaiverDecisionStage.RotationGate => "循環條件",
        XaiverDecisionStage.Candidate => "候選技能",
        XaiverDecisionStage.Submission => "送出回報",
        _ => "未分類",
    };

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
        XaiverDecisionReason.RuntimeCheckpoint => "共通執行檢查點",
        XaiverDecisionReason.RotationStopped => "循環已停止",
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
        _ => XaiverLiveDiagnostics.ExtendedReasonLabel(reason) ?? "目前沒有符合條件的候選",
    };
}
