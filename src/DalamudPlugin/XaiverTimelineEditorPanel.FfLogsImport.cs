using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private string ffLogsJson = "";
    private string ffLogsLink = "";
    private readonly HashSet<uint> ffLogsSelectedSkills = [];
    private IReadOnlyList<XaiverFfLogsTimelineImport.SkillChoice> ffLogsSkillChoices = [];
    private Task<XaiverFfLogsTimelineImport.Report>? ffLogsFetch;
    private string? ffLogsError;
    private XaiverFfLogsTimelineImport.Report? ffLogsReport;
    private XaiverFfLogsTimelineImport.Preview? ffLogsPreview;
    private XaiverFfLogsTimelineImport.Preview? ffLogsPendingReplace;
    private bool ffLogsConfirmDuty;
    private int ffLogsFightId;
    private int ffLogsSourceId;
    private IReadOnlyList<XaiverFfLogsTimelineImport.Actor> ffLogsActors = [];

    private void DrawFfLogsImport(FileDialogManager dialogs)
    {
        ImGui.TextWrapped("貼上 FF Logs 單場戰報網址，讀取公開戰鬥紀錄；匯入敵方讀條會建立絕對時間錨點；所選角色的技能可作為編輯底稿。");
        ImGui.BeginDisabled(ffLogsFetch is not null || jsonEdited);
        ImGui.InputText("戰報網址", ref ffLogsLink, 1024);
        if (ImGui.Button("讀取戰報網址"))
        {
            ClearFfLogsPreview();
            var requestedLink = ffLogsLink;
            ffLogsFetch = Task.Run(() => ReadFfLogsConfigured(requestedLink));
        }
        ImGui.SameLine();
        ImGui.BeginDisabled(ffApiExpanded);
        if (ImGui.Button("設定FFLogs API")) OpenFfLogsApi();
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        DrawFfLogsApi();
        if (ffLogsFetch is { IsCompleted: true } done)
        {
            ffLogsFetch = null;
            try
            {
                ffLogsReport = done.GetAwaiter().GetResult();
                var selected = ffLogsReport.Fights.Single();
                ffLogsFightId = selected.Id;
                ffLogsActors = XaiverFfLogsTimelineImport.ActorsFor(ffLogsReport, selected);
            }
            catch (FormatException ex) { ffLogsError = ex.Message; }
            catch (Exception) { ffLogsError = "無法取得 FF Logs 戰報，請確認授權或網路連線。"; }
        }
        if (ffLogsFetch is not null) { ImGui.TextDisabled("正在讀取戰報…"); return; }
        ImGui.TextDisabled("首次點「設定FFLogs API」填寫憑證；儲存於 Windows 認證管理員，Secret 預設遮蔽。預覽只顯示提示；確認同職業戰報與目前副本後，所選合法技能可套用至本人施放。");
        if (ImGui.CollapsingHeader("離線匯入備用"))
        {
            if (ImGui.InputTextMultiline("##XaiverFfLogsJson", ref ffLogsJson, XaiverTimelinePlan.MaxJsonChars + 1,
                    new Vector2(-1, Math.Clamp(ImGui.GetContentRegionAvail().Y * .42f, 90f, 210f))))
                ClearFfLogsPreview();
            if (ImGui.Button("讀取貼上的事件")) ReadFfLogsInput(ffLogsJson);
            ImGui.SameLine();
            if (ImGui.Button("開啟 FF Logs／PR 紀錄檔"))
                dialogs.OpenFileDialog("選擇 FF Logs 或 PR 戰鬥紀錄", ".json", (accepted, path) =>
                {
                    if (!accepted) return;
                    ClearFfLogsPreview();
                    try
                    {
                        if (jsonEdited) throw new FormatException("請先套用或捨棄進階 JSON 的修改。");
                        if (new FileInfo(path).Length > XaiverTimelinePlan.MaxJsonChars * 4L + 3L)
                            throw new FormatException("紀錄檔過大，請縮小範圍後再匯入。");
                        ffLogsJson = "";
                        ReadFfLogsInput(File.ReadAllText(path));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
                    {
                        ffLogsError = ex is FormatException ? ex.Message : "無法讀取所選的紀錄檔。";
                    }
                });
        }
        if (ffLogsError is not null) ActionTimelineWindow.DrawCueText(ffLogsError);
        if (ffLogsReport is not { } report) return;

        if (report.IsMappedExport)
            ImGui.TextWrapped("此匯出已對應玩家技能，不保留逐筆角色 ID；要區分角色，請在參考編輯器分開匯出。");
        var fight = report.Fights.FirstOrDefault(x => x.Id == ffLogsFightId);
        if (ImGui.BeginCombo("戰鬥##FfLogsFight", fight.Id != 0 ? $"#{fight.Id} {fight.Name}" : "選擇戰鬥"))
        {
            try
            {
                foreach (var item in report.Fights)
                    if (ImGui.Selectable($"#{item.Id} {item.Name}##FfLogsFight{item.Id}", item.Id == ffLogsFightId))
                    {
                        ffLogsFightId = item.Id;
                        ffLogsActors = XaiverFfLogsTimelineImport.ActorsFor(report, item);
                        ffLogsSourceId = 0;
                        ResetFfLogsSelection();
                        ffLogsSkillChoices = [];
                    }
            }
            finally { ImGui.EndCombo(); }
        }
        if (fight.Id == 0) return;
        var actor = ffLogsActors.FirstOrDefault(x => x.Id == ffLogsSourceId);
        if (ImGui.BeginCombo("施放者##FfLogsActor", actor.Id != 0 ? FfLogsActorLabel(actor) : "選擇施放者"))
        {
            try
            {
                foreach (var item in ffLogsActors)
                    if (ImGui.Selectable($"{FfLogsActorLabel(item)}##FfLogsActor{item.Id}", item.Id == ffLogsSourceId))
                    {
                        ffLogsSourceId = item.Id;
                        ResetFfLogsSelection();
                        ffLogsSkillChoices = XaiverFfLogsTimelineImport.SkillsFor(report, fight.Id, item.Id);
                    }
            }
            finally { ImGui.EndCombo(); }
        }
        // Combo changes take effect next frame; never preview a stale actor's selection.
        if (fight.Id != ffLogsFightId || actor.Id == 0 || actor.Id != ffLogsSourceId) return;
        if (ffLogsSkillChoices.Count == 0)
            ffLogsSkillChoices = XaiverFfLogsTimelineImport.SkillsFor(report, fight.Id, actor.Id);
        if (ffLogsSkillChoices.Count == 0) { ImGui.TextDisabled("這位施放者沒有可匯入技能。"); return; }
        ImGui.TextUnformatted($"勾選要匯入的技能（已選 {ffLogsSelectedSkills.Count}／{ffLogsSkillChoices.Count} 種）");
        if (ImGui.Button("全選技能"))
        {
            ffLogsSelectedSkills.UnionWith(ffLogsSkillChoices.Select(s => s.ActionId));
            InvalidateFfLogsSkillPreview();
        }
        ImGui.SameLine();
        if (ImGui.Button("清除選取")) ResetFfLogsSelection();
        // Group by functional category; collapse each group by default instead of a single long list.
        var grouped = ffLogsSkillChoices.GroupBy(s => FfLogsSkillCategory(s.ActionId)).OrderBy(g => g.Key);
        foreach (var group in grouped)
        {
            var category = XaiverFfLogsSkillCategories.Label(group.Key);
            var rows = group.ToArray();
            var picked = rows.Count(s => ffLogsSelectedSkills.Contains(s.ActionId));
            if (!ImGui.CollapsingHeader($"{category}（{picked}／{rows.Length} 種）###FfLogsSkillGroup{group.Key}")) continue;
            ImGui.PushID((int)group.Key);
            try
            {
                if (ImGui.Button("全選本類"))
                {
                    ffLogsSelectedSkills.UnionWith(rows.Select(s => s.ActionId));
                    InvalidateFfLogsSkillPreview();
                }
                ImGui.SameLine();
                if (ImGui.Button("清除本類"))
                {
                    ffLogsSelectedSkills.ExceptWith(rows.Select(s => s.ActionId));
                    InvalidateFfLogsSkillPreview();
                }
                if (!ImGui.BeginTable("XaiverFfLogsSkillChoices", 2, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY,
                    new Vector2(0, Math.Clamp(rows.Length * ImGui.GetFrameHeightWithSpacing() + 32, 80, 210)))) continue;
                try
                {
                    ImGui.TableSetupScrollFreeze(0, 1);
                    ImGui.TableSetupColumn("技能名稱");
                    ImGui.TableSetupColumn("施放次數", ImGuiTableColumnFlags.WidthFixed, 95);
                    ImGui.TableHeadersRow();
                    foreach (var skill in rows)
                    {
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        bool selected = ffLogsSelectedSkills.Contains(skill.ActionId);
                        if (ImGui.Checkbox($"{FfLogsLocalActionName(skill.ActionId, skill.Name)}##FfLogsSkill{skill.ActionId}", ref selected))
                        {
                            if (selected) ffLogsSelectedSkills.Add(skill.ActionId); else ffLogsSelectedSkills.Remove(skill.ActionId);
                            InvalidateFfLogsSkillPreview();
                        }
                        ImGui.TableNextColumn(); ImGui.TextUnformatted($"{skill.Count}");
                    }
                }
                finally { ImGui.EndTable(); }
            }
            finally { ImGui.PopID(); }
        }
        ImGui.BeginDisabled(ffLogsSelectedSkills.Count == 0);
        try
        {
            if (ImGui.Button("預覽所選技能與時間") && ffLogsSelectedSkills.Count != 0)
            {
                InvalidateFfLogsSkillPreview();
                try
                {
                    ffLogsPreview = XaiverFfLogsTimelineImport.CreatePreview(report, fight.Id, actor.Id,
                        new HashSet<uint>(ffLogsSelectedSkills), FfLogsLocalActionName);
                }
                catch (FormatException ex) { ffLogsError = ex.Message; }
            }
        }
        finally { ImGui.EndDisabled(); }
        DrawFfLogsExistingAxisAlignment(report, fight, actor);
        if (ffLogsPreview is not { } preview) return;
        ImGui.TextWrapped(preview.PhaseCount > 0 ? $"已取得 {preview.PhaseCount} 個實際階段起點，轉換後可看全場階段。" : "戰報未提供明確階段起點；保留完整施放紀錄，不猜測 P1–P5。");
        ImGui.TextWrapped(preview.AnchorCount > 0
            ? $"匯入 {preview.AnchorCount} 個敵方讀條錨點（戰報時間，非實戰同步訊號）。"
            : "紀錄沒有可辨識的敵方讀條；保留開戰與結束錨點。");
        ImGui.TextWrapped($"{preview.Rows.Count} 筆技能提示；來源資料中有 {report.Skipped} 筆非支援事件已略過。時間以所選戰鬥起點為 0。");
        if (ImGui.BeginTable("XaiverFfLogsPreview", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY, new Vector2(0, 155)))
        {
            try
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn("開戰起算");
                ImGui.TableSetupColumn("技能 ID");
                ImGui.TableSetupColumn("技能名稱（繁中）");
                ImGui.TableHeadersRow();
                foreach (var row in preview.Rows)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn(); ImGui.TextUnformatted($"{row.OffsetMs / 1000d:0.000} 秒");
                    ImGui.TableNextColumn(); ImGui.TextUnformatted($"{row.ActionId}");
                    ImGui.TableNextColumn(); ImGui.TextUnformatted(row.Name);
                }
            }
            finally { ImGui.EndTable(); }
        }
        if (!jsonEdited && ImGui.Button("轉成可編輯時間軸…"))
        {
            ffLogsPendingReplace = preview;
            ffLogsConfirmDuty = false;
        }
        if (jsonEdited || !ReferenceEquals(ffLogsPendingReplace, preview)) return;
        // Confirm inside the existing themed panel, never open a modal/window.
        ImGui.TextWrapped("這會開啟新的未存草稿。原檔不會覆寫，已載入的時間軸不會變更或啟動；可用復原回到原草稿。");
        var player = Plugin.ObjectTable.LocalPlayer;
        var context = XaiverTimelineObservation.Context();
        var sameJob = player is not null && context.IsValid &&
            string.Equals(actor.JobCode, XaiverRoleLab.Find(context.Job).Code, StringComparison.OrdinalIgnoreCase);
        bool Allowed(uint id) => Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(id, out var row) &&
            XaiverTimelineExecutor.CanBindLiveRaidAction(row, context.Job);
        if (sameJob)
        {
            ImGui.Checkbox("確認此同職業戰報對應目前副本，所選合法技能套用至本人施放", ref ffLogsConfirmDuty);
            var eligible = preview.Rows.Count(row => Allowed(row.ActionId));
            ImGui.TextWrapped($"可轉為排程施放 {eligible} 筆；其餘維持提示。預覽與草稿不會送招。");
        }
        else ImGui.TextWrapped("所選施放者與本人職業不符或目前環境無法確認；所有技能維持提示。");
        if (ImGui.Button("確認取代"))
        {
            try
            {
                var converted = sameJob && ffLogsConfirmDuty
                    ? XaiverFfLogsTimelineImport.CreateExecutableDraft(preview, context.Job, context.Territory, Allowed).Draft
                    : preview.Draft;
                Reset(converted);
                selectedTab = EditorTab;
                ClearFfLogsPreview();
                ffLogsJson = "";
            }
            catch (FormatException ex) { ffLogsError = ex.Message; }
        }
        ImGui.SameLine();
        if (ImGui.Button("取消##FfLogsReplace")) ffLogsPendingReplace = null;
    }

    private static string FfLogsActorLabel(XaiverFfLogsTimelineImport.Actor actor) =>
        $"#{actor.Id} {actor.Name}｜{(actor.JobCode.Length == 0 ? "職業未提供" : UiZhTw.Label(actor.JobCode) + " " + actor.JobCode)}";

    private static XaiverFfLogsSkillCategory FfLogsSkillCategory(uint id)
    {
        if (!Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(id, out var row) || row.IsPvP)
            return XaiverFfLogsSkillCategory.Other;
        return XaiverFfLogsSkillCategories.Classify(id, row.IsPlayerAction || row.IsRoleAction ||
            XaiverLocalActionRows.Key(row) is not null, row.CanTargetHostile);
    }

    private static string FfLogsLocalActionName(uint id, string original)
    {
        // Only the current client's exact action ID may provide its canonical localized name.
        if (Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(id, out var row) && !row.IsPvP)
        {
            var name = XaiverLocalActionRows.DisplayName(row);
            if (name.Any(c => c is >= '\u3400' and <= '\u9FFF')) return name;
        }
        // The raw source remains in the report; do not fabricate a translation.
        return $"技能 #{id}（未辨識繁中名稱）";
    }

    private void ReadFfLogsInput(string text)
    {
        ClearFfLogsPreview();
        try
        {
            ffLogsReport = XaiverFfLogsTimelineImport.Read(text);
            if (ffLogsReport.IsMappedExport)
            {
                var fight = ffLogsReport.Fights.Single();
                ffLogsFightId = fight.Id;
                ffLogsActors = XaiverFfLogsTimelineImport.ActorsFor(ffLogsReport, fight);
                ffLogsSourceId = ffLogsActors.Single().Id;
            }
        }
        catch (FormatException ex) { ffLogsError = ex.Message; }
    }

    private void InvalidateFfLogsSkillPreview()
    {
        ffLogsConfirmDuty = false;
        ClearExistingAxisAlignment();
        ffLogsPreview = null;
        ffLogsPendingReplace = null;
        ffLogsError = null;
    }

    private void ResetFfLogsSelection()
    {
        ffLogsSelectedSkills.Clear();
        InvalidateFfLogsSkillPreview();
    }

    private void ClearFfLogsPreview()
    {
        ffLogsReport = null;
        ResetFfLogsSelection();
        ffLogsSkillChoices = [];
        ffLogsFightId = ffLogsSourceId = 0;
        ffLogsActors = [];
    }
}
