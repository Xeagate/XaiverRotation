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

    internal void DrawJobOpener(uint job, string label, Configuration config, int profile)
    {
        ImGui.PushID((int)job);
        try
        {
            if (!ImGui.IsAnyItemActive()) editHistory.EndGroup();
            ImGui.TextUnformatted($"{label}｜起手循環");
            ImGui.SameLine();
            ImGui.TextDisabled(dirty ? "● 未儲存" : "已儲存");
            ImGui.TextWrapped("換職會切換草稿；這裡的修改不會啟動技能、覆蓋內建循環或替換已載入的時間軸。");
            DrawJobOpenerPreferences();
            DrawEditHistory();
            if (ImGui.Button("驗證並儲存此職業起手")) SaveJobOpener(job, config, profile);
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

    private void DrawJobOpenerPreferences()
    {
        var (enabled, leadMs) = XaiverJobOpenerDraft.Preferences(draft);
        if (ImGui.Checkbox("啟用起手", ref enabled))
        {
            XaiverJobOpenerDraft.SetPreferences(draft, enabled, leadMs);
            Changed();
        }
        ImGui.TextDisabled("只把此方案標記為要採用的草稿，不會啟用自動施放。");
        if (ImGui.InputInt("預讀時間（ms）", ref leadMs, 100, 500))
        {
            XaiverJobOpenerDraft.SetPreferences(draft, enabled, leadMs);
            Changed(EditGroup("預讀時間（ms）"));
        }
        DrawQuickCountdown(potion: true);
        DrawQuickCountdown(potion: false);
    }

    private void DrawQuickCountdown(bool potion)
    {
        var label = potion ? "開場爆發藥" : "倒數技能";
        if (!ImGui.TreeNode(label)) return;
        try
        {
            var row = XaiverJobOpenerDraft.QuickCountdown(draft, potion);
            if (row is null)
            {
                if (ImGui.Button("新增倒數項目"))
                {
                    try { XaiverJobOpenerDraft.AddQuickCountdown(draft, potion); Changed(); }
                    catch (FormatException ex) { jobOpenerNotice = ex.Message; }
                }
                return;
            }
            EditText(row, "name", "倒數名稱");
            Number(row, "secondsRemaining", "剩餘秒數", 4);
            if (potion)
            {
                Id(row, "itemId", "爆發藥物品 ID（普通品質編號）", true, false);
                Boolean(row, "hq", "HQ 物品");
            }
            else
            {
                Id(row, "actionId", "PvE 技能 ID", true, true);
                Boolean(row, "precast", "對敵預讀技能");
                if (ImGui.Button("套用預讀時間到倒數"))
                {
                    XaiverJobOpenerDraft.ApplyPrecastLead(draft);
                    Changed();
                }
            }
            if (ImGui.Button("移除此倒數項目") && draft.Root["countdown"] is JsonArray countdown)
            {
                countdown.Remove(row);
                Changed();
            }
        }
        finally { ImGui.TreePop(); }
    }

    private void SaveJobOpener(uint job, Configuration config, int profile)
    {
        string snapshot;
        try { snapshot = XaiverJobOpenerDraft.Serialize(job, draft); }
        catch (FormatException ex) { jobOpenerNotice = ex.Message; return; }

        var old = profile == 0 ? config.OpenerDraftsByJob : config.AlternateOpenerDraftsByJob;
        var oldSelection = config.SelectedOpenerProfileByJob;
        var next = old is null ? new Dictionary<uint, string>() : new Dictionary<uint, string>(old);
        next[job] = snapshot;
        if (profile == 0) config.OpenerDraftsByJob = next;
        else config.AlternateOpenerDraftsByJob = next;
        config.SelectedOpenerProfileByJob = oldSelection is null ? new() : new(oldSelection);
        config.SelectedOpenerProfileByJob[job] = profile;
        try
        {
            config.Save();
            savedSnapshot = snapshot;
            dirty = false;
            jobOpenerNotice = "此職業的起手草稿已儲存；沒有載入或預備執行。";
        }
        catch (Exception ex)
        {
            if (profile == 0) config.OpenerDraftsByJob = old ?? new();
            else config.AlternateOpenerDraftsByJob = old ?? new();
            config.SelectedOpenerProfileByJob = oldSelection ?? new();
            Plugin.Log.Warning(ex, "無法儲存職業起手草稿");
            jobOpenerNotice = "無法確認儲存成功。本次編輯仍留在畫面上。";
        }
    }
}
