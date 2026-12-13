using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using RowAction = Lumina.Excel.Sheets.Action;
using RowStatus = Lumina.Excel.Sheets.Status;
using Kind = XaiverRotation.Engine.XaiverEncounterLists.Category;

namespace Xaiver.Dalamud;

// Kept separate from the forecast and the job settings. No encounter automation consumes these tags.
internal sealed class XaiverEncounterListsPanel(Configuration configuration)
{
    private readonly XaiverStatusRegistryPanel registry = new(configuration);
    private static readonly string[] Categories =
        ["無敵", "優先關注", "可驅散負面狀態", "禁詠唱關注", "坦克重擊", "範圍攻擊", "擊退", "停詠唱關注"];
    private readonly List<(uint Id, string Name)> results = new();
    private readonly List<(uint Id, string Name)> filtered = new();
    private readonly HashSet<uint> current = new();
    private readonly HashSet<uint> targetStatuses = new();
    private const int PageSize = 10;
    private int category = 1, page;
    private string filter = "", note = "";
    private bool confirmReset, rebuild = true;

    internal void Draw()
    {
        ImGui.Separator();
        if (!ImGui.CollapsingHeader("狀態與敵方技能清單")) return;
        ImGui.TextWrapped("僅供比對，不改變選敵、施放或移動。");
        if (!ImGui.BeginTabBar("##EncounterRules")) return;
        try
        {
            registry.Draw();
            Tab("狀態", 0);
            Tab("敵方技能", 4);
        }
        finally { ImGui.EndTabBar(); }
    }

    private void Tab(string label, int start)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try
        {
            ImGui.TextWrapped("可從 RSR 複製單一分類的 ID 清單，再貼到對應分類。");
            if (category < start || category >= start + 4) Select(start);
            if (ImGui.BeginCombo("分類", Categories[category]))
            {
                try
                {
                    for (var i = start; i < start + 4; ++i)
                        if (ImGui.Selectable(Categories[i], i == category)) Select(i);
                }
                finally { ImGui.EndCombo(); }
            }
            var kind = (Kind)category;
            var ids = configuration.EncounterWatchLists?.GetValueOrDefault(kind.ToString())
                ?? XaiverEncounterLists.Defaults(kind);
            if (ImGui.InputTextWithHint("##WatchFilter", "依名稱或 ID 篩選", ref filter, 96))
            {
                results.Clear();
                note = "";
                confirmReset = false;
                page = 0;
                rebuild = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("查表新增")) Search(kind, ids);
            if (ImGui.Button("複製本類"))
            {
                try { ImGui.SetClipboardText(JsonSerializer.Serialize(ids)); note = "已複製 ID 陣列。"; }
                catch { note = "無法複製清單。"; }
            }
            ImGui.SameLine();
            if (ImGui.Button("貼上合併"))
            {
                try { Merge(kind, ids, ImGui.GetClipboardText()); }
                catch { note = "無法讀取清單。"; }
                return;
            }
            ImGui.SameLine();
            if (ImGui.Button("重設本類")) confirmReset = true;
            if (confirmReset)
            {
                ImGui.TextWrapped("還原這個分類的 Xaiver 範例？自訂項目會被取代。");
                if (ImGui.Button("確認還原")) { Save(kind, null); return; }
                ImGui.SameLine();
                if (ImGui.Button("取消還原")) confirmReset = false;
            }
            if (note.Length > 0) ImGui.TextWrapped(note);
            foreach (var item in results)
            {
                if (ImGui.SmallButton($"加入##Watch{item.Id}"))
                {
                    Merge(kind, ids, $"[{item.Id}]");
                    return;
                }
                ImGui.SameLine();
                ImGui.TextWrapped($"{item.Id}　{item.Name}");
            }
            DrawSaved(kind, ids);
        }
        finally { ImGui.EndTabItem(); }
    }

    private void Select(int index)
    {
        category = index;
        filter = note = "";
        results.Clear();
        confirmReset = false;
        rebuild = true;
        page = 0;
    }

    private void DrawSaved(Kind kind, uint[] ids)
    {
        if (rebuild)
        {
            filtered.Clear();
            foreach (var id in ids.Take(XaiverEncounterLists.Limit).Distinct().Order())
            {
                var name = Resolve(kind, id) ?? "目前資料表無可用項目";
                if (XaiverEncounterLists.Matches(filter, id, name)) filtered.Add((id, name));
            }
            rebuild = false;
        }
        current.Clear();
        targetStatuses.Clear();
        if (Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.Transitioning &&
            !Plugin.ViewingCutscene && Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 } player)
        {
            if (XaiverEncounterLists.IsStatus(kind))
            {
                foreach (var status in player.StatusList) current.Add(status.StatusId);
                if (Plugin.TargetManager.Target is IBattleNpc target && XaiverPveTarget.IsAttackable(target))
                    foreach (var status in target.StatusList) targetStatuses.Add(status.StatusId);
            }
            else if (Plugin.TargetManager.Target is IBattleNpc { IsCasting: true, CastActionId: > 0 } enemy &&
                XaiverPveTarget.IsAttackable(enemy) &&
                XaiverEncounterTiming.ReadTargetCast(enemy.CurrentCastTime, enemy.TotalCastTime) is > 0)
                current.Add(enemy.CastActionId);
        }

        ImGui.TextUnformatted($"本類 {ids.Length} 筆　符合 {filtered.Count} 筆");
        if (filtered.Count == 0) return;
        page = Math.Clamp(page, 0, (filtered.Count - 1) / PageSize);
        if (page > 0 && ImGui.SmallButton("上一頁")) --page;
        if ((page + 1) * PageSize < filtered.Count && ImGui.SmallButton("下一頁")) ++page;
        for (var i = page * PageSize; i < Math.Min((page + 1) * PageSize, filtered.Count); ++i)
        {
            var (id, name) = filtered[i];
            if (ImGui.SmallButton($"移除##Watch{id}"))
            {
                Save(kind, ids.Where(value => value != id).ToArray());
                return;
            }
            ImGui.SameLine();
            var tag = !current.Contains(id) ? "" : XaiverEncounterLists.IsStatus(kind) ? "〔本人〕" : "〔目標讀條〕";
            if (targetStatuses.Contains(id)) tag += "〔目標〕";
            ImGui.TextWrapped($"{tag}{id}　{name}");
        }
    }

    private void Search(Kind kind, uint[] ids)
    {
        results.Clear();
        if (string.IsNullOrWhiteSpace(filter)) { note = "請先輸入名稱或 ID。"; return; }
        var saved = ids.ToHashSet();
        void Offer(uint id, string name)
        {
            if (id != 0 && !saved.Contains(id) && XaiverEncounterLists.Matches(filter, id, name))
                results.Add((id, name));
        }
        if (uint.TryParse(filter, out var exact))
        {
            if (Resolve(kind, exact) is { } name) Offer(exact, name);
        }
        else if (XaiverEncounterLists.IsStatus(kind))
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<RowStatus>())
            {
                if (Eligible(kind, row)) Offer(row.RowId, row.Name.ToString());
                if (results.Count >= PageSize) break;
            }
        }
        else
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<RowAction>())
            {
                if (Eligible(row)) Offer(row.RowId, row.Name.ToString());
                if (results.Count >= PageSize) break;
            }
        }
        note = results.Count == 0 ? "找不到可新增項目，或已在本類。" : "可新增項目（最多顯示 10 筆）";
    }

    private static bool Eligible(Kind kind, RowStatus row) => !row.Name.IsEmpty &&
        (kind != Kind.Dispellable || row.CanDispel) && (kind != Kind.NoCasting || row.StatusCategory == 2);
    private static bool Eligible(RowAction row) => !row.Name.IsEmpty && !row.IsPvP && !row.IsPlayerAction && row.Cast100ms > 0;

    private static string? Resolve(Kind kind, uint id)
    {
        if (id == 0) return null;
        if (XaiverEncounterLists.IsStatus(kind))
            return Plugin.DataManager.GetExcelSheet<RowStatus>().TryGetRow(id, out var s) && Eligible(kind, s)
                ? s.Name.ToString() : null;
        return Plugin.DataManager.GetExcelSheet<RowAction>().TryGetRow(id, out var a) && Eligible(a)
            ? a.Name.ToString() : null;
    }

    private void Merge(Kind kind, uint[] ids, string? data)
    {
        var merged = XaiverEncounterLists.Merge(ids, data, id => Resolve(kind, id) != null);
        if (merged == null) { note = "未變更。請確認 ID 陣列、分類、版本與筆數（最多 4096 筆）。"; return; }
        Save(kind, merged);
    }

    private void Save(Kind kind, uint[]? ids)
    {
        var settings = configuration.EncounterWatchLists ??= new();
        var key = kind.ToString();
        var previous = settings.GetValueOrDefault(key);
        if (ids == null) settings.Remove(key);
        else settings[key] = ids;
        try { configuration.Save(); }
        catch
        {
            if (previous != null) settings[key] = previous;
            else settings.Remove(key);
            note = "清單儲存失敗。";
            return;
        }
        registry.Invalidate();
        Select(category);
        note = "已儲存本類清單。";
    }
}
