using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private string jobOpenerNotice = "";

    internal void LoadJobOpener(uint job, string label, string? stored)
    {
        var next = XaiverJobOpenerDraft.Create(job, label);
        if (stored is not null)
        {
            try
            {
                next = XaiverJobOpenerDraft.Open(job, stored);
                savedSnapshot = next.ToJson();
            }
            catch (FormatException)
            {
                jobOpenerNotice = "原有草稿未通過職業或格式驗證，未載入。原資料會保留，直到你明確儲存新草稿。";
            }
        }
        Reset(next);
        historyInitialized = true;
    }

    internal void DrawJobOpener(uint job, string label, Configuration config)
    {
        ImGui.PushID((int)job);
        try
        {
            if (!ImGui.IsAnyItemActive()) editHistory.EndGroup();
            ImGui.TextUnformatted($"{label}｜起手循環");
            ImGui.SameLine();
            ImGui.TextDisabled(dirty ? "● 未儲存" : "已儲存");
            ImGui.TextWrapped("換職會切換草稿；這裡的修改不會啟動技能、覆蓋內建循環或替換已載入的時間軸。");
            DrawEditHistory();
            if (ImGui.Button("驗證並儲存此職業起手")) SaveJobOpener(job, config);
            ImGui.SameLine();
            if (ImGui.Button("複製起手 JSON"))
            {
                try
                {
                    ImGui.SetClipboardText(XaiverJobOpenerDraft.Serialize(job, draft));
                    jobOpenerNotice = "已複製，可到「時間軸編輯」從剪貼簿開啟草稿。";
                }
                catch (FormatException ex) { jobOpenerNotice = ex.Message; }
            }
            if (jobOpenerNotice.Length > 0) ImGui.TextWrapped(jobOpenerNotice);
            ImGui.Separator();
            if (draft.Root["opener"] is JsonArray { Count: 0 })
                ImGui.TextDisabled("還沒有起手步驟。按「新增GCD」，再展開該格新增插技。");
            DrawOpener(fixedJob: job);
        }
        finally { ImGui.PopID(); }
    }

    private void SaveJobOpener(uint job, Configuration config)
    {
        string snapshot;
        try { snapshot = XaiverJobOpenerDraft.Serialize(job, draft); }
        catch (FormatException ex) { jobOpenerNotice = ex.Message; return; }

        var old = config.OpenerDraftsByJob;
        var next = old is null ? new Dictionary<uint, string>() : new Dictionary<uint, string>(old);
        next[job] = snapshot;
        config.OpenerDraftsByJob = next;
        try
        {
            config.Save();
            savedSnapshot = snapshot;
            dirty = false;
            jobOpenerNotice = "此職業的起手草稿已儲存；沒有載入或預備執行。";
        }
        catch (Exception ex)
        {
            config.OpenerDraftsByJob = old ?? new();
            Plugin.Log.Warning(ex, "無法儲存職業起手草稿");
            jobOpenerNotice = "無法確認儲存成功。本次編輯仍留在畫面上。";
        }
    }
}
