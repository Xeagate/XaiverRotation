using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private XaiverTimelinePlan? jobRowsPlan;
    private List<XaiverJobTimelineRows.Row> jobRows = new();
    private int jobRowIndex;
    private uint jobAction;
    private string jobSearch = "";
    private double jobClock;

    private static bool CanEditJobSkill(uint job, uint action, bool live, uint territory)
    {
        var role = XaiverRoleLab.Find(job);
        if (role.Row == 0 || !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(action, out var skill) || skill.IsPvP)
            return false;
        var level = XaiverUltimateTimelines.DutyLevel(territory);
        return (level == 0 || skill.ClassJobLevel <= level) &&
            (!live || XaiverTimelineExecutor.CanBindLiveRaidAction(skill, job)) &&
            XaiverSkillPanel.GetSkills(role).Any(s => s.Id == action);
    }

    private void SelectJobRow(int index)
    {
        jobRowIndex = index;
        jobAction = jobRows[index].Action;
        jobClock = jobRows[index].Value;
        jobSearch = "";
    }

    private void DrawJobRows()
    {
        if (XaiverUcobDefenseEditor.Handles(draft)) { DrawUcobDefenseEditor(); return; }
        if (validated is not { } plan)
        {
            ImGui.TextWrapped(validationPending ? "驗證中…" : validationStatus);
            return;
        }
        if (!ReferenceEquals(jobRowsPlan, plan))
        {
            jobRows = XaiverJobTimelineRows.Read(draft, plan);
            jobRowsPlan = plan;
            if (jobRows.Count > 0) SelectJobRow(Math.Clamp(jobRowIndex, 0, jobRows.Count - 1));
        }
        if (jobRows.Count == 0)
        {
            ImGui.TextWrapped("此軸沒有指定職業的可編輯技能。一般 PTL 請到「時間軸編輯器」安排技能；起手請到「自訂起手」。");
            return;
        }
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        string Label(uint id) => sheet.TryGetRow(id, out var skill) ? XaiverLocalActionRows.DisplayName(skill) : $"#{id}";
        string Summary(int i)
        {
            var r = jobRows[i];
            var whom = r.Job == 0 ? "共用" : XaiverRoleLab.Find(r.Job).Code;
            var timing = r.Key switch
            {
                "Offset" => $"+{r.Value:0.###} 秒",
                "TriggerActionId" => $"讀條 #{r.Value}",
                "DelayMs" => $"{r.Value} ms",
                "ActionId" => $"#{r.Value}",
                _ => "依序"
            };
            var what = r.Skill == null ? r.Caption : $"{Label(r.Action)}（{(r.Live ? "送招" : "提示")}）";
            return $"{i + 1}　{whom}　{timing}　{what}";
        }
        ImGui.TextWrapped("依每一列的職業顯示可用技能，不需要先切換角色職業。不會將提示改成自動施放。");
        if (ImGui.BeginCombo("時間軸節點", Summary(jobRowIndex), ImGuiComboFlags.HeightLarge))
        {
            try
            {
                for (int i = 0; i < jobRows.Count; i++)
                    if (ImGui.Selectable($"{Summary(i)}###job-row-{i}", i == jobRowIndex)) SelectJobRow(i);
            }
            finally { ImGui.EndCombo(); }
        }
        var row = jobRows[jobRowIndex];
        ImGui.TextWrapped($"節點：{row.Caption}");
        var blocked = UcobEditBlocked();
        if (blocked) ImGui.TextWrapped("請先脫戰、取消跟隨及停止預備或執行。");
        ImGui.BeginDisabled(blocked);
        try
        {
            if (row.Skill != null)
            {
                ImGui.TextWrapped(row.Live ? "保留原有送招模式。須另行允許本場送招。" : "僅提示，不會送招。");
                if (ImGui.BeginCombo("職業技能", Label(jobAction), ImGuiComboFlags.HeightLarge))
                {
                    try
                    {
                        ImGui.InputTextWithHint("##JobEditSearch", "技能名稱或 ID", ref jobSearch, 96);
                        var role = XaiverRoleLab.Find(row.Job);
                        var level = XaiverUltimateTimelines.DutyLevel(plan.Territory);
                        var skills = XaiverSkillPanel.GetSkills(role).Where(s => sheet.TryGetRow(s.Id, out var action) &&
                            !action.IsPvP && (level == 0 || action.ClassJobLevel <= level) &&
                            (!row.Live || XaiverTimelineExecutor.CanBindLiveRaidAction(action, row.Job))).ToArray();
                        if (DrawOpenerSkillGrid(skills, jobAction, UiZhTw.SearchKey(jobSearch), slot: null) is { } selected)
                        {
                            jobAction = selected.Id;
                            ImGui.CloseCurrentPopup();
                        }
                    }
                    finally { ImGui.EndCombo(); }
                }
            }
            if (row.Clock != null)
            {
                var caption = row.Key switch
                {
                    "Offset" => "行為組相對錨點（秒）",
                    "DelayMs" => "序列延遲（毫秒）",
                    _ => "觸發讀條 ID"
                };
                ImGui.InputDouble(caption, ref jobClock, 0, 0, row.Key == "Offset" ? "%.3f" : "%.0f");
                if (row.Key == "Offset") ImGui.TextWrapped("同一行為組內的所有節點會一起移動。");
            }
            if (ImGui.Button("更新這一列") && !blocked)
                Attempt(() =>
                {
                    var next = XaiverJobTimelineRows.Edit(draft, jobRowIndex, row.Job, plan.Territory, jobAction,
                        row.Skill == null ? "" : Label(jobAction), jobClock, CanEditJobSkill);
                    var index = jobRowIndex;
                    Reset(next, switchTab: false, recentId: RecentDraftId, fileOrigin: DraftFileOrigin);
                    jobRowIndex = index;
                    Check();
                    status = "已更新草稿。按「驗證並套用」使用，跨次保留請另存新檔。";
                });
        }
        finally { ImGui.EndDisabled(); }
    }
}
