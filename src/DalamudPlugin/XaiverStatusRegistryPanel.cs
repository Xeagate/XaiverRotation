using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using RowStatus = Lumina.Excel.Sheets.Status;
using Registry = XaiverRotation.Engine.XaiverStatusRegistry;
using Kind = XaiverRotation.Engine.XaiverEncounterLists.Category;

namespace Xaiver.Dalamud;

// Open-tab, read-only inspection. Reuse the game's sheet rather than a frozen translation.
internal sealed class XaiverStatusRegistryPanel(Configuration configuration, Func<Kind, uint[]?>? readAeCache = null)
{
    private static readonly string[] Views =
        ["目前狀態", "遊戲全表", "Xaiver 清單", "BMR 七絕", "RSR 四類", "提示規則", "既有驅散候選", "來源整合"];
    private const int PageSize = 8;
    private Registry? index;
    private Registry.View view;
    private string filter = "", notice = "";
    private uint[]? aeInvulnerable, aeNoCasting;
    private string aeNotice = "";
    private int page;
    private bool dirty = true;
    private readonly List<uint> matches = [];
    private readonly HashSet<ulong> subjects = [];
    private readonly Dictionary<(ulong Actor, uint Id, uint Source), (Registry.Seen Seen, int N)> observed = [];
    private readonly List<(Registry.Seen Seen, int N)> live = [];
    private readonly HashSet<uint> personal = [];
    private readonly HashSet<uint> ambiguous = [];

    internal void Invalidate()
    {
        index = null;
        dirty = true;
        page = 0;
    }

    private static IEnumerable<Registry.Row> Catalog()
    {
        var rows = new List<Registry.Row>(6000);
        foreach (var r in Plugin.DataManager.GetExcelSheet<RowStatus>())
            if (r.RowId != 0)
                rows.Add(new(r.RowId, r.Name.ToString(), r.CanDispel, r.IsPermanent, r.IsFcBuff, r.Icon, r.LockActions));
        return rows;
    }

    internal void Draw()
    {
        if (!ImGui.BeginTabItem("狀態總覽")) return;
        try
        {
            if (ImGui.BeginCombo("檢視", Views[(int)view]))
            {
                try
                {
                    for (var i = 0; i < Views.Length; ++i)
                        if (ImGui.Selectable(Views[i], (int)view == i))
                        {
                            view = (Registry.View)i;
                            dirty = true;
                            page = 0;
                        }
                }
                finally { ImGui.EndCombo(); }
            }
            if (ImGui.InputTextWithHint("##RegistryFilter", "狀態名稱或 ID", ref filter, 96))
            {
                dirty = true;
                page = 0;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("更新資料表")) Invalidate();
            if (view is Registry.View.Reference or Registry.View.Sources) DrawReference();
            if (view == Registry.View.Sources) DrawAeReference();

            try
            {
                index ??= new Registry(Catalog(), configuration.EncounterWatchLists, configuration.StatusReferenceIds, aeInvulnerable, aeNoCasting);
                if (index.Count == 0) { ImGui.TextDisabled("遊戲狀態表尚未就緒，請更新資料表。"); return; }
                if (view == Registry.View.Reference && configuration.StatusReferenceIds != null && index.ReferenceCount == 0)
                    ImGui.TextDisabled("儲存的 RSR ID 未通過驗證，未套用標籤。");
                if (view == Registry.View.Sources)
                    ImGui.TextWrapped($"AE 已驗 {index.AeCount} 個 SID｜RSR 已驗 {index.ReferenceCount} 個 SID。各來源獨立保留，查表不代表處理機制。");
                if (view == Registry.View.Current) DrawCurrent(index);
                else DrawCatalog(index);
            }
            catch
            {
                Invalidate();
                ImGui.TextDisabled("無法讀取狀態，未沿用上次資料。");
            }
            finally
            {
                personal.Clear();
                ambiguous.Clear();
                subjects.Clear();
                observed.Clear();
                live.Clear();
            }
        }
        finally { ImGui.EndTabItem(); }
    }

    private void DrawCurrent(Registry registry)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
            ImGui.TextDisabled("等待可讀取的非對戰角色。");
            return;
        }

        uint zone = Plugin.ClientState.TerritoryType;
        var duty = Plugin.DutyState.ContentFinderCondition.RowId;
        Read(player, Registry.Subject.Self, "本人", zone, duty);
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); ++i)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId != player.GameObjectId)
                Read(ally, Registry.Subject.Party, $"隊員 {i + 1}", zone, duty);
        if (Plugin.TargetManager.Target is IBattleChara target) Read(target, Registry.Subject.Target, "目前目標", zone, duty);
        foreach (var item in observed.Values)
            if (XaiverEncounterLists.Matches(filter, item.Seen.Id, registry.Lookup(item.Seen.Id).Name ?? ""))
                live.Add(item);
        ImGui.TextWrapped("遊戲即時取樣：本人、小隊、目前目標。重複角色只列一次；狀態不見不代表已解除。");
        Range(live.Count, registry.Count, out var start, out var end);
        for (var i = start; i < end; ++i)
        {
            var (seen, n) = live[i];
            ImGui.TextWrapped(registry.Describe(seen.Id, seen, n, ambiguous.Contains(seen.Id)));
        }
    }

    private void Read(IBattleChara actor, Registry.Subject subject, string label, uint zone, uint duty)
    {
        var key = actor.GameObjectId;
        if (key is 0 or 0xE0000000 || actor.CurrentHp == 0 || !subjects.Add(key)) return;
        foreach (var status in actor.StatusList)
        {
            if (status.StatusId == 0) continue;
            if (subject == Registry.Subject.Self && !personal.Add(status.StatusId)) ambiguous.Add(status.StatusId);
            var identity = (key, status.StatusId, status.SourceId);
            observed.TryGetValue(identity, out var old);
            observed[identity] = (new(subject, label, status.StatusId, status.SourceId, status.Param,
                status.RemainingTime, zone, duty), old.N + 1);
        }
    }

    private void DrawCatalog(Registry registry)
    {
        if (dirty)
        {
            matches.Clear();
            if (view == Registry.View.Sources)
            {
                foreach (var id in registry.SourceIds)
                    if (XaiverEncounterLists.Matches(filter, id, (registry.Lookup(id).Name ?? "") + registry.SourceTags(id)))
                        matches.Add(id);
            }
            else
            {
                foreach (var row in registry.Catalog)
                    if (registry.Includes(view, row) && XaiverEncounterLists.Matches(filter, row.Id, row.Name))
                        matches.Add(row.Id);
            }
            matches.Sort();
            dirty = false;
        }
        ImGui.TextWrapped("分類表示資料來源，不表示正在生效。提示限對應機制；驅散仍需本人或隊友狀態、職業設定與技能可用。");
        Range(matches.Count, registry.Count, out var start, out var end);
        for (var i = start; i < end; ++i)
            ImGui.TextWrapped(registry.Describe(matches[i]));
    }

    private void Range(int count, int total, out int start, out int end)
    {
        var pages = Math.Max(1, (count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        if (page > 0 && ImGui.SmallButton("上一頁")) --page;
        if (page + 1 < pages && ImGui.SmallButton("下一頁")) ++page;
        ImGui.TextUnformatted($"遊戲表 {total} 筆　符合 {count} 筆　{page + 1}/{pages} 頁");
        start = page * PageSize;
        end = Math.Min(start + PageSize, count);
    }

    private void DrawAeReference()
    {
        if (ImGui.SmallButton("讀取 AE 狀態來源"))
        {
            uint[]? Get(Kind kind) => readAeCache is null ? XaiverAeListSource.ReadLocal(kind) : readAeCache(kind);
            aeInvulnerable = Get(Kind.Invulnerable);
            aeNoCasting = Get(Kind.NoCasting);
            aeNotice = $"AE 無敵 {aeInvulnerable?.Length ?? 0} 筆、禁詠唱 {aeNoCasting?.Length ?? 0} 筆；0 表示快取未取得或未通過驗證。";
            Invalidate();
        }
        if (aeNotice.Length != 0) ImGui.TextWrapped(aeNotice);
    }

    private void DrawReference()
    {
        ImGui.TextWrapped("僅比對 RSR 7.5.8.22 預設標籤，不套用設定。用瀏覽器開啟來源網址，複製整頁原文，再貼入。只保留驗證過的 ID。");
        if (ImGui.SmallButton("複製來源網址"))
        {
            try { ImGui.SetClipboardText(Registry.Source); notice = "已複製固定版本的原始資料網址。"; }
            catch { notice = "無法寫入剪貼簿。"; }
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("貼入四類對照"))
        {
            try
            {
                if (Registry.TryReference(ImGui.GetClipboardText()) is { } ids) Save(ids);
                else notice = "不是指定版本完整資料，未變更。";
            }
            catch { notice = "無法讀取剪貼簿。"; }
        }
        if (configuration.StatusReferenceIds != null && ImGui.SmallButton("清除 RSR 對照")) Save(null);
        if (notice.Length != 0) ImGui.TextWrapped(notice);
    }

    private void Save(uint[]? ids)
    {
        var old = configuration.StatusReferenceIds;
        configuration.StatusReferenceIds = ids;
        try { configuration.Save(); }
        catch
        {
            configuration.StatusReferenceIds = old;
            notice = "儲存失敗，已保留原對照。";
            return;
        }
        Invalidate();
        notice = ids == null ? "已清除，未變更自訂清單。" : "已儲存四類共 96 個 ID。";
    }
}
