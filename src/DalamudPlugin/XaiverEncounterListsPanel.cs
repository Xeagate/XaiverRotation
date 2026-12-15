using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Interface.Textures;
using System.Text.Json;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using RowAction = Lumina.Excel.Sheets.Action;
using RowStatus = Lumina.Excel.Sheets.Status;
using Kind = XaiverRotation.Engine.XaiverEncounterLists.Category;

namespace Xaiver.Dalamud;

// Kept separate from the forecast and the job settings. No encounter automation consumes these tags.
internal sealed class XaiverEncounterListsPanel(Configuration configuration, Func<Kind, uint[]?>? readAeCache = null, Func<XaiverPublicListSnapshot?>? readOnlineCache = null, Func<Task<XaiverPublicListSnapshot>>? refreshOnline = null)
{
    private readonly XaiverStatusRegistryPanel registry = new(configuration, readAeCache);
    private static readonly string[] Categories =
        ["無敵", "優先目標", "可驅散負面狀態", "禁詠唱關注", "死刑（坦克重擊）", "範圍攻擊（AoE）", "擊退", "停詠唱關注"];
    private static readonly string[] Help =
    [
        "無敵狀態標記，不會自動換目標。", "優先關注的目標狀態，不等於選敵順序。",
        "可驅散的高風險候選，不是自動驅散開關。", "注意本人詠唱時機，不會自動停手。",
        "可能的坦克重擊，須另查實際受擊者。", "範圍傷害候選，不一定命中全隊。",
        "擊退候選，不會自動開防擊退。", "注意讀條結束時間，不會自動取消詠唱。"
    ];
    private const int PageSize = 20;
    private readonly record struct Entry(uint Id, string Name, uint Icon = 0);
    private sealed class Column
    {
        internal string Message = "", ReferenceName = "";
        internal int Page, AddPage;
        internal bool Confirm, UseReference;
        internal uint[]? Reference;
        internal List<Entry>? Saved, Offers;
    }

    private readonly Column[] columns = Categories.Select(_ => new Column()).ToArray();
    private readonly string[] filters = ["", ""];
    private readonly string[] messages = ["", ""];
    private readonly HashSet<uint> current = new(), targetStatuses = new();
    private string picker = "";
    private readonly XaiverPublicListCenter onlineCenter = new(XaiverPublicListCenter.DefaultCachePath);
    private Task<XaiverPublicListSnapshot>? onlineFetch;
    private XaiverPublicListSnapshot? onlineSnapshot;
    private DateTimeOffset? onlineCheckedAt;
    private List<Entry>? onlineRows;
    private int onlineKind, onlinePage;
    private bool onlineOpened;
    private string onlineFilter = "", onlineMessage = "";


    internal void Draw()
    {
        ImGui.Separator();
        if (!ImGui.CollapsingHeader("狀態與敵方技能清單")) return;
        ImGui.TextWrapped("僅供比對，不改變選敵、施放或移動。");
        if (!ImGui.BeginTabBar("##EncounterRules")) return;
        try
        {
            registry.Draw();
            DrawOnlineListCenter();
            Tab("狀態", 0);
            Tab("敵方技能", 4);
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawOnlineListCenter()
    {
        if (!ImGui.BeginTabItem("在線資料中心")) return;
        try
        {
            if (!onlineOpened)
            {
                onlineOpened = true;
                onlineSnapshot = (readOnlineCache ?? onlineCenter.TryReadCache)();
            }
            if (onlineFetch is { IsCompleted: true } completed)
            {
                if (completed.IsCompletedSuccessfully)
                {
                    onlineSnapshot = completed.Result;
                    onlineRows = null;
                    onlineMessage = "八份公開清單已驗證並保存。";
                }
                else
                {
                    _ = completed.Exception;
                    onlineMessage = "刷新失敗，保留上次通過核對的資料。";
                }
                onlineCheckedAt = DateTimeOffset.Now;
                onlineFetch = null;
            }
            ImGui.TextWrapped("只讀公開的 AE 固定來源。更新後只供查看，不會修改自訂清單或戰鬥設定。");
            if (onlineFetch is null && ImGui.SmallButton("立即刷新"))
            {
                onlineMessage = "正在下載並核對公開名單……";
                onlineFetch = Task.Run(refreshOnline ?? (() => onlineCenter.RefreshAsync()));
            }
            if (onlineMessage.Length > 0) ImGui.TextWrapped(onlineMessage);
            if (onlineSnapshot is not null)
                ImGui.TextUnformatted($"最後成功下載：{onlineSnapshot.DownloadedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
            if (onlineCheckedAt is { } checkedAt)
                ImGui.TextUnformatted($"上次檢查：{checkedAt:yyyy-MM-dd HH:mm:ss}");

            var sources = XaiverPublicListCenter.Sources;
            if (ImGui.BeginCombo("公開資料", sources[onlineKind].Label))
            {
                try
                {
                    for (var i = 0; i < sources.Count; i++)
                        if (ImGui.Selectable(sources[i].Label, i == onlineKind) && i != onlineKind)
                        {
                            onlineKind = i;
                            onlinePage = 0;
                            onlineRows = null;
                        }
                }
                finally { ImGui.EndCombo(); }
            }
            var source = sources[onlineKind];
            ImGui.TextUnformatted($"{source.FileName} · {source.Revision[..8]}");
            if (ImGui.SmallButton("複製資料來源網址"))
            {
                try { ImGui.SetClipboardText(source.Link); }
                catch { onlineMessage = "無法複製來源網址。"; }
            }
            if (ImGui.InputTextWithHint("##OnlineFind", "遊戲名稱、編號或特效路徑", ref onlineFilter, 96))
            {
                onlineRows = null;
                onlinePage = 0;
            }
            if (onlineSnapshot is not { } currentSnapshot)
            {
                ImGui.TextWrapped("尚未取得名單。按「立即刷新」才會連線。");
                return;
            }
            var entries = currentSnapshot.Lists[onlineKind];
            var rows = onlineRows ??= entries.Select(e => e.Id is { } id
                    ? Lookup(onlineKind < 2 ? Kind.Tankbuster : Kind.Invulnerable, id)
                    : new Entry(0, e.Display))
                .Where(row => XaiverEncounterLists.Matches(onlineFilter, row.Id, row.Name)).ToList();
            ImGui.TextUnformatted($"符合 {rows.Count} / 共 {entries.Count} 筆");
            Pages(rows.Count, ref onlinePage);
            foreach (var row in rows.Skip(onlinePage * PageSize).Take(PageSize))
                ImGui.TextUnformatted(row.Id is > 0 ? $"{row.Name} ({row.Id})" : row.Name);
        }
        finally { ImGui.EndTabItem(); }
    }

    private void Tab(string label, int start)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try
        {
            var lane = start / 4;
            var statuses = start == 0;
            if (ImGui.InputTextWithHint("##WatchFilter", statuses ? "狀態名稱或 SID" : "敵方技能名稱或 AID", ref filters[lane], 96))
                for (var i = start; i < start + 4; ++i) { columns[i].Saved = null; columns[i].Page = 0; }
            DrawReference(lane, start, statuses);
            ReadActive(statuses);
            if (!ImGui.BeginTable("##WatchGrid", 4, ImGuiTableFlags.BordersInner | ImGuiTableFlags.Resizable |
                ImGuiTableFlags.ScrollX | ImGuiTableFlags.SizingFixedFit, new Vector2(0, 0))) return;
            try
            {
                var width = Math.Max(ImGui.GetFontSize() * 12, (ImGui.GetContentRegionAvail().X - 48) / 4);
                for (var i = start; i < start + 4; ++i)
                    ImGui.TableSetupColumn(Categories[i], ImGuiTableColumnFlags.WidthFixed, width);
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableHeadersRow();
                ImGui.TableNextRow();
                for (var i = start; i < start + 4; ++i)
                {
                    if (!ImGui.TableNextColumn()) continue;
                    ImGui.PushID(i);
                    try { DrawColumn(i, filters[lane]); }
                    finally { ImGui.PopID(); }
                }
            }
            finally { ImGui.EndTable(); }
        }
        finally { ImGui.EndTabItem(); }
    }

    private void ReadActive(bool statuses)
    {
        current.Clear();
        targetStatuses.Clear();
        if (Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.Transitioning &&
            !Plugin.ViewingCutscene && Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 } player)
        {
            if (statuses)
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

    }

    private void DrawColumn(int index, string filter)
    {
        var state = columns[index];
        var kind = (Kind)index;
        var ids = configuration.EncounterWatchLists?.GetValueOrDefault(kind.ToString())
            ?? XaiverEncounterLists.Defaults(kind);
        ImGui.TextWrapped(Help[index]);
        if (ImGui.Button("新增"))
        {
            picker = filter;
            state.Offers = null;
            state.AddPage = 0;
            ImGui.OpenPopup("查表新增");
        }
        ImGui.SameLine();
        if (ImGui.Button("複製本類"))
        {
            try { ImGui.SetClipboardText(JsonSerializer.Serialize(ids)); state.Message = "已複製 ID 陣列。"; }
            catch { state.Message = "無法複製清單。"; }
        }
        if (ImGui.Button("貼上合併"))
        {
            try { Merge(kind, ids, ImGui.GetClipboardText()); }
            catch { state.Message = "無法讀取清單。"; }
            return;
        }
        ImGui.SameLine();
        if (ImGui.Button("重設本類")) { state.Confirm = true; state.UseReference = false; }
        Tooltip("確認後只還原這一欄的 Xaiver 範例。");
        if (state.Reference is { } seed)
        {
            ImGui.TextUnformatted($"{state.ReferenceName} 預設 {seed.Length} 筆");
            if (ImGui.SmallButton("合併"))
            {
                var union = ids.Union(seed).Order().ToArray();
                if (union.Length <= XaiverEncounterLists.Limit) Save(kind, union);
                else state.Message = "超過 4096 筆，未合併。";
                return;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("還原")) { state.Confirm = state.UseReference = true; }
        }
        if (state.Confirm)
        {
            ImGui.TextWrapped($"將以{(state.UseReference ? $" {state.ReferenceName} 預設" : " Xaiver 範例")}取代本欄。");
            if (ImGui.SmallButton("確認還原")) { Save(kind, state.UseReference ? state.Reference : null); return; }
            ImGui.SameLine();
            if (ImGui.SmallButton("取消")) state.Confirm = false;
        }
        if (state.Message.Length > 0) ImGui.TextWrapped(state.Message);
        if (ImGui.BeginPopup("查表新增"))
        {
            try { DrawOffers(kind, ids, state); }
            finally { ImGui.EndPopup(); }
            return;
        }
        var saved = state.Saved ??= ids.Take(XaiverEncounterLists.Limit).Distinct().Order()
            .Select(id => Lookup(kind, id)).Where(item => XaiverEncounterLists.Matches(filter, item.Id, item.Name)).ToList();
        ImGui.TextUnformatted($"符合 {saved.Count} / {ids.Length}");
        Pages(saved.Count, ref state.Page);
        for (var n = state.Page * PageSize; n < Math.Min(saved.Count, (state.Page + 1) * PageSize); ++n)
        {
            var item = saved[n];
            var tag = current.Contains(item.Id) ? (index < 4 ? "〔本人〕" : "〔目標讀條〕") : "";
            if (targetStatuses.Contains(item.Id)) tag += "〔目標〕";
            DrawEntry(item, tag, false);
            var remove = ImGui.IsItemHovered() && ImGui.IsKeyPressed(ImGuiKey.Delete, false);
            if (ImGui.BeginPopupContextItem($"remove{item.Id}"))
            {
                try
                {
                    ImGui.TextWrapped($"{item.Name} ({item.Id})");
                    if (ImGui.SmallButton("移除")) { remove = true; ImGui.CloseCurrentPopup(); }
                }
                finally { ImGui.EndPopup(); }
            }
            if (remove)
            {
                Save(kind, ids.Where(id => id != item.Id).ToArray());
                return;
            }
        }
    }

    private void DrawReference(int lane, int start, bool statuses)
    {
        if (ImGui.SmallButton("複製預設來源"))
        {
            try { ImGui.SetClipboardText(XaiverListSource.Url(statuses)); messages[lane] = "已複製來源網址。"; }
            catch { messages[lane] = "無法寫入剪貼簿。"; }
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("讀取四欄預設"))
        {
            try
            {
                var seed = XaiverListSource.Parse(statuses, ImGui.GetClipboardText());
                if (seed == null) messages[lane] = "來源不符，未變更。請複製這個分頁的完整來源內容。";
                else
                {
                    for (var i = 0; i < 4; ++i) StageReference(columns[start + i], seed[i], "RSR");
                    messages[lane] = "已驗證本次使用的四欄預設。選擇各欄「合併」或「還原」才會儲存。";
                }
            }
            catch { messages[lane] = "無法讀取剪貼簿。"; }
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("讀取 AE 本機預設"))
        {
            var selected = statuses ? new[] { 0, 3 } : new[] { 4, 5 };
            var ready = new List<string>(2);
            foreach (var i in selected)
            {
                var ids = readAeCache is null ? XaiverAeListSource.ReadLocal((Kind)i) : readAeCache((Kind)i);
                if (ids is { Length: > 0 })
                {
                    StageReference(columns[i], ids, "AE");
                    ready.Add($"{Categories[i]} {ids.Length} 筆");
                }
                else if (columns[i].ReferenceName == "AE") StageReference(columns[i], null, "");
            }
            messages[lane] = ready.Count == 0 ? "沒有找到或驗證任何 AE 預設；未改動已儲存清單。"
                : $"已驗證 {ready.Count}/2 欄：{string.Join("、", ready)}。只預覽，選欄合併後才儲存。";
        }
        ImGui.TextWrapped("可直接貼上單欄 JSON。或複製來源網址 → 瀏覽器全選複製原文 → 讀取四欄預設（RSR 7.5.8.22）。");
        if (messages[lane].Length > 0) ImGui.TextWrapped(messages[lane]);
    }

    private static void StageReference(Column column, uint[]? ids, string name)
    {
        column.Reference = ids;
        column.ReferenceName = name;
        column.Confirm = column.UseReference = false;
    }

    private static Entry Lookup(Kind kind, uint id)
    {
        if (XaiverEncounterLists.IsStatus(kind))
        {
            if (Plugin.DataManager.GetExcelSheet<RowStatus>().TryGetRow(id, out var s))
                return new(id, s.Name.IsEmpty ? "未命名狀態" : s.Name.ToString(), s.Icon);
        }
        else if (Plugin.DataManager.GetExcelSheet<RowAction>().TryGetRow(id, out var a) && !a.Name.IsEmpty)
            return new(id, a.Name.ToString());
        return new(id, "本機資料表未收錄");
    }

    private static void Pages(int count, ref int page)
    {
        page = Math.Clamp(page, 0, Math.Max(0, (count - 1) / PageSize));
        if (count <= PageSize) return;
        if (ImGui.SmallButton("上頁") && page > 0) --page;
        ImGui.SameLine();
        ImGui.TextUnformatted($"{page + 1}/{(count + PageSize - 1) / PageSize}");
        ImGui.SameLine();
        if (ImGui.SmallButton("下頁") && (page + 1) * PageSize < count) ++page;
    }

    private static void Tooltip(string text)
    {
        if (!ImGui.IsItemHovered()) return;
        ImGui.BeginTooltip();
        try { ImGui.TextUnformatted(text); }
        finally { ImGui.EndTooltip(); }
    }

    private static bool DrawEntry(Entry item, string tag, bool add)
    {
        ImGui.BeginGroup();
        try { return DrawContent(item, tag, add); }
        finally { ImGui.EndGroup(); }
    }

    private static bool DrawContent(Entry item, string tag, bool add)
    {
        var iconPressed = false;
        if (item.Icon is > 0 and not 215049)
        {
            try
            {
                var image = Plugin.Textures.GetFromGameIcon(new GameIconLookup(item.Icon)).GetWrapOrDefault();
                if (image != null)
                {
                    ImGui.Image(image.Handle, new Vector2(1.05f, 1.4f) * ImGui.GetFontSize());
                    iconPressed = add && ImGui.IsItemClicked();
                    Tooltip($"{item.Name} ({item.Id})");
                    ImGui.SameLine();
                }
            }
            catch (Exception) { /* Text remains usable when the client has no matching texture. */ }
        }
        var label = $"{tag}{item.Name} ({item.Id})";
        var pressed = ImGui.Selectable($"{label}##{item.Id}", false);
        Tooltip(add ? $"加入 {label}" : $"{label}　右鍵或 Delete 移除");
        return pressed || iconPressed;
    }

    private void DrawOffers(Kind kind, uint[] ids, Column state)
    {
        ImGui.SetNextItemWidth(18 * ImGui.GetFontSize());
        if (ImGui.InputTextWithHint("##picker", "名稱或 ID", ref picker, 96))
        {
            state.AddPage = 0;
            state.Offers = null;
        }
        if (!XaiverEncounterLists.IsStatus(kind) && string.IsNullOrWhiteSpace(picker))
        {
            ImGui.TextUnformatted("請輸入敵方技能名稱或 ID。");
            return;
        }
        var offers = state.Offers ??= Search(kind, ids, picker.Trim());
        if (offers.Count == 0) ImGui.TextUnformatted("沒有符合的可新增項目。");
        Pages(offers.Count, ref state.AddPage);
        for (var n = state.AddPage * PageSize; n < Math.Min(offers.Count, (state.AddPage + 1) * PageSize); ++n)
        {
            var item = offers[n];
            if (!DrawEntry(item, "", true)) continue;
            Merge(kind, ids, $"[{item.Id}]");
            ImGui.CloseCurrentPopup();
            return;
        }
    }

    private static List<Entry> Search(Kind kind, uint[] ids, string query)
    {
        var saved = ids.ToHashSet();
        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var matches = new List<Entry>();
        void Offer(uint id, string name, uint icon = 0)
        {
            if (id == 0 || saved.Contains(id)) return;
            foreach (var token in tokens)
                if (!XaiverEncounterLists.Matches(token, id, name)) return;
            matches.Add(new(id, name, icon));
        }
        if (XaiverEncounterLists.IsStatus(kind))
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<RowStatus>())
                if (Eligible(kind, row) && row.Icon is > 0 and not 215049)
                    Offer(row.RowId, row.Name.ToString(), row.Icon);
        }
        else
        {
            foreach (var row in Plugin.DataManager.GetExcelSheet<RowAction>())
                if (Eligible(row)) Offer(row.RowId, row.Name.ToString());
        }
        uint.TryParse(query, out var exact);
        return matches.OrderByDescending(x => x.Id == exact)
            .ThenByDescending(x => x.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x.Id).ToList();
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
        if (merged == null) { columns[(int)kind].Message = "未變更。請確認 ID 陣列、分類、版本與筆數（最多 4096 筆）。"; return; }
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
            columns[(int)kind].Message = "清單儲存失敗。";
            return;
        }
        registry.Invalidate();
        var state = columns[(int)kind];
        state.Confirm = false;
        state.Saved = state.Offers = null;
        columns[(int)kind].Message = "已儲存本類清單。";
    }
}
