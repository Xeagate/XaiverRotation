using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private string ffLogsJson = "";
    private string ffLogsLink = "", ffLogsActionFilter = "";
    private Task<XaiverFfLogsTimelineImport.Report>? ffLogsFetch;
    private string? ffLogsError;
    private XaiverFfLogsTimelineImport.Report? ffLogsReport;
    private XaiverFfLogsTimelineImport.Preview? ffLogsPreview;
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
        ImGui.TextDisabled("首次點「設定FFLogs API」填寫憑證；儲存於 Windows 認證管理員，Secret 預設遮蔽。僅讀取技能提示。");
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
                        ffLogsPreview = null;
                        ffLogsError = null;
                    }
            }
            finally { ImGui.EndCombo(); }
        }
        if (fight.Id == 0) return;
        var actor = ffLogsActors.FirstOrDefault(x => x.Id == ffLogsSourceId);
        if (ImGui.BeginCombo("施放者##FfLogsActor", actor.Id != 0 ? $"#{actor.Id} {actor.Name}" : "選擇施放者"))
        {
            try
            {
                foreach (var item in ffLogsActors)
                    if (ImGui.Selectable($"#{item.Id} {item.Name}##FfLogsActor{item.Id}", item.Id == ffLogsSourceId))
                    {
                        ffLogsSourceId = item.Id;
                        ffLogsPreview = null;
                        ffLogsError = null;
                    }
            }
            finally { ImGui.EndCombo(); }
        }
        if (actor.Id == 0) return;
        if (ImGui.InputText("技能 ID（留空匯入所選施放者整場）", ref ffLogsActionFilter, 256))
        {
            ffLogsPreview = null;
            ffLogsError = null;
        }
        if (ImGui.Button("預覽技能與時間"))
        {
            ffLogsPreview = null;
            ffLogsError = null;
            try
            {
                HashSet<uint>? filter = null;
                if (!string.IsNullOrWhiteSpace(ffLogsActionFilter))
                {
                    filter = [];
                    foreach (var part in ffLogsActionFilter.Split([',', '，', '、'], StringSplitOptions.TrimEntries))
                    {
                        if (!uint.TryParse(part, out var id) || id == 0)
                            throw new FormatException("技能 ID 必須是正整數，以逗號分隔。");
                        filter.Add(id);
                    }
                }
                ffLogsPreview = XaiverFfLogsTimelineImport.CreatePreview(report, fight.Id, actor.Id, filter);
            }
            catch (FormatException ex) { ffLogsError = ex.Message; }
        }
        if (ffLogsPreview is not { } preview) return;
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
                ImGui.TableSetupColumn("紀錄名稱");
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
        if (!jsonEdited && ImGui.Button("轉成可編輯時間軸…")) ImGui.OpenPopup("確認取代編輯器草稿##FfLogs");
        if (!ImGui.BeginPopupModal("確認取代編輯器草稿##FfLogs", ImGuiWindowFlags.AlwaysAutoResize)) return;
        try
        {
            ImGui.TextWrapped("這會開啟新的未存草稿。原檔不會覆寫，已載入的時間軸不會變更或啟動；可用復原回到原草稿。");
            if (ImGui.Button("確認取代"))
            {
                Reset(preview.Draft);
                selectedTab = EditorTab;
                ClearFfLogsPreview();
                ffLogsJson = "";
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消")) ImGui.CloseCurrentPopup();
        }
        finally { ImGui.EndPopup(); }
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

    private void ClearFfLogsPreview()
    {
        ffLogsReport = null;
        ffLogsPreview = null;
        ffLogsError = null;
        ffLogsFightId = ffLogsSourceId = 0;
        ffLogsActors = [];
    }
}
