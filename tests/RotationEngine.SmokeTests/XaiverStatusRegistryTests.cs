using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using Registry = XaiverRotation.Engine.XaiverStatusRegistry;
using Row = Lumina.Excel.Sheets.Status;

namespace Dalamud.Game.ClientState.Objects.Types
{
    internal interface IBattleChara
    {
        ulong GameObjectId { get; }
        uint CurrentHp { get; }
        ReplayStatus[] StatusList { get; }
    }
}

namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    internal interface IPlayerCharacter : IBattleChara
    {
        nint Address => (nint)GameObjectId;
        System.Numerics.Vector3 Position => System.Numerics.Vector3.Zero;
    }
}

namespace Lumina.Excel.Sheets
{
    internal record struct Text(string Value)
    {
        public bool IsEmpty => string.IsNullOrEmpty(Value);
        public override string ToString() => Value;
    }
    internal record struct Status(uint RowId, Text Name, bool CanDispel = false, bool IsPermanent = false,
        bool IsFcBuff = false, uint Icon = 0, bool LockActions = false, int StatusCategory = 2);
    internal record struct BNpcBase(uint RowId, bool IsOmnidirectional);
    internal record struct Action(uint RowId, Text Name, bool IsPvP, bool IsPlayerAction, int Cast100ms);
}

namespace Xaiver.Dalamud
{
    internal sealed class Configuration
    {
        internal uint[]? StatusReferenceIds { get; set; }
        internal Dictionary<string, uint[]> EncounterWatchLists { get; set; } = [];
        internal bool Fail;
        internal void Save() { if (Fail) throw new IOException("test"); }
    }

    internal static partial class Plugin
    {
        internal sealed record Member(object GameObject);
        internal static Member?[] PartyList { get; set; } = [];
        internal sealed class Table<T> : List<T>
        {
            public bool TryGetRow(uint id, out T item)
            {
                item = this.FirstOrDefault(x => x is Row r && r.RowId == id)!;
                if (typeof(T) == typeof(Lumina.Excel.Sheets.Action))
                {
                    item = this.FirstOrDefault(x => x is Lumina.Excel.Sheets.Action a && a.RowId == id)!;
                    return this.Any(x => x is Lumina.Excel.Sheets.Action a && a.RowId == id);
                }
                if (typeof(T) == typeof(Lumina.Excel.Sheets.BNpcBase))
                {
                    item = this.FirstOrDefault(x => x is Lumina.Excel.Sheets.BNpcBase n && n.RowId == id)!;
                    return this.Any(x => x is Lumina.Excel.Sheets.BNpcBase n && n.RowId == id);
                }
                return this.Any(x => x is Row r && r.RowId == id);
            }
        }
        internal static class DataManager
        {
            internal static Table<Row> Rows = [];
            internal static Table<Lumina.Excel.Sheets.Action> Actions = [];
            internal static Table<Lumina.Excel.Sheets.BNpcBase> Npcs = [];
            internal static Table<T> GetExcelSheet<T>() => typeof(T) == typeof(Row)
                ? (Table<T>)(object)Rows : typeof(T) == typeof(Lumina.Excel.Sheets.BNpcBase)
                    ? (Table<T>)(object)Npcs : (Table<T>)(object)Actions;
        }
    }
}

namespace Dalamud.Bindings.ImGui
{
    internal static partial class ImGui
    {
        internal static string? Choice, Click, Filter;
        internal static string Clipboard = "";
        internal static int TabDepth;
        internal static bool BeginTabItem(string label)
        {
            if (label != Tab) return false;
            ++TabDepth;
            return true;
        }
        internal static void EndTabItem() => --TabDepth;
        internal static void Separator() { }
        internal static bool CollapsingHeader(string label) => label == "狀態與敵方技能清單";
        internal static bool BeginTabBar(string id) => true;
        internal static void EndTabBar() { }
        internal static bool BeginCombo(string label, string preview) => Choice != null;
        internal static void EndCombo() => Choice = null;
        internal static bool Selectable(string label, bool selected)
        {
            Hover = label == HoverLabel;
            if (Tab == "狀態總覽") return Choice == label;
            Output.Add(label);
            return Click == label && Column == Edit;
        }
        internal static bool InputTextWithHint(string id, string hint, ref string text, int len)
        {
            if (Filter == null) return false;
            text = Filter;
            Filter = null;
            return true;
        }
        internal static bool SmallButton(string label) => Click == label && (Tab == "狀態總覽" || Column == Edit);
        internal static bool Button(string label) => Click == label && (Tab == "狀態總覽" || Column == Edit);
        internal static void SameLine() { }
        internal static void TextUnformatted(string text) => Output.Add(text);
        internal static void SetClipboardText(string text) => Clipboard = text;
        internal static int Reads;
        internal static string GetClipboardText() { Reads++; return Clipboard; }
    }
}

namespace XaiverRotation.SmokeTests
{
    internal static class XaiverStatusRegistryTests
    {
        private static void Check(bool pass, string name)
        {
            if (!pass) throw new InvalidOperationException("Status registry: " + name);
        }

        private static void OnlineCenterChecks()
        {
            var count = 0;
            var snapshot = new XaiverPublicListSnapshot(DateTimeOffset.Now,
                XaiverPublicListCenter.Sources.Select(_ =>
                    (IReadOnlyList<XaiverPublicListEntry>)[new(9021, "9021"), new(9022, "9022")]).ToArray());
            var config = new Configuration();
            var panel = new XaiverEncounterListsPanel(config, readOnlineCache: () => null,
                refreshOnline: () => Interlocked.Increment(ref count) == 1 ? Task.FromResult(snapshot) :
                    Task.FromException<XaiverPublicListSnapshot>(new IOException("simulated network failure")));
            string Draw(string tab, string? click = null, string? filter = null)
            {
                ImGui.Tab = tab;
                ImGui.Edit = ImGui.Column;
                ImGui.Click = click;
                ImGui.Filter = filter;
                ImGui.Output.Clear();
                panel.Draw();
                Check(ImGui.TabDepth == 0, "online center tab stack balances");
                return string.Join("\n", ImGui.Output);
            }
            try
            {
                Check(XaiverPublicListCenter.Sources.Count == 8 &&
                      XaiverPublicListCenter.Sources.Take(4).All(l => !l.UsesVfxPaths) &&
                      XaiverPublicListCenter.Sources.Skip(4).All(l => l.UsesVfxPaths), "separate all eight fixed sources");
                Check(Draw("在線資料中心").Contains("尚未取得名單") && count == 0, "no fetch when opening panel");
                Draw("在線資料中心", "立即刷新");
                Check(SpinWait.SpinUntil(() => Draw("在線資料中心").Contains("共 2 筆"), 2500), "manual refresh updates the actual panel");
                Check(Draw("在線資料中心", filter: "9022").Contains("符合 1 / 共 2 筆"), "filters actual panel");
                Draw("在線資料中心", "立即刷新");
                Check(SpinWait.SpinUntil(() => Draw("在線資料中心").Contains("刷新失敗"), 2500)
                      && Draw("在線資料中心").Contains("符合 1 / 共 2 筆"), "failed refresh retains last verified preview");
                Check(config.EncounterWatchLists.Count == 0 && count == 2, "online preview never commits watch-list settings");
            }
            finally
            {
                ImGui.Tab = ""; ImGui.Choice = ImGui.Click = ImGui.Filter = null;
            }

            static XaiverPublicListSource Fixture(string raw, bool vfx, int count)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(raw);
                var header = System.Text.Encoding.ASCII.GetBytes($"blob {bytes.Length}\0");
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(header.Concat(bytes).ToArray()));
                return new("fixture", "fixture/source", "00000000", "fixture.json", vfx, count, hash);
            }
            static bool Rejected(string raw, bool vfx, int count)
            {
                try { _ = XaiverPublicListCenter.Parse(Fixture(raw, vfx, count), System.Text.Encoding.UTF8.GetBytes(raw)); }
                catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { return true; }
                return false;
            }
            var parsed = XaiverPublicListCenter.Parse(Fixture("[17,19]", false, 2), "[17,19]"u8.ToArray());
            Check(parsed.Select(i => i.Id).SequenceEqual(new uint?[] { 17, 19 }), "parses typed IDs");
            Check(Rejected("[17,17]", false, 2) && Rejected("[17,0]", false, 2) &&
                Rejected("[17]", false, 2) && Rejected("[\"17\"]", false, 1) &&
                Rejected("[\"vfx/../outside\"]", true, 1), "invalid, duplicate, zero, excess or traversal rejected");
            try
            {
                _ = XaiverPublicListCenter.Parse(Fixture("[17,19]", false, 2), "[17,18]"u8.ToArray());
                throw new InvalidOperationException("Modified source with matching counts was not rejected.");
            }
            catch (InvalidDataException) { }
        }

        private static void ListChecks()
        {
            var config = new Configuration();
            var aeReads = new List<XaiverEncounterLists.Category>();
            var panel = new XaiverEncounterListsPanel(config, kind =>
            {
                aeReads.Add(kind);
                return kind == XaiverEncounterLists.Category.Invulnerable ? [7001u] : null;
            });
            string Show(int index, string? click = null, string? query = null)
            {
                ImGui.Tab = index < 4 ? "狀態" : "敵方技能";
                ImGui.Filter = query;
                ImGui.Click = click;
                ImGui.Edit = index;
                ImGui.Output.Clear();
                panel.Draw();
                Check(ImGui.TabDepth == 0 && ImGui.Depth == 0, "closed UI");
                return string.Join("\n", ImGui.Output);
            }
            try
            {
                Plugin.DataManager.Rows.Add(new(501, new("幻惑"), true, Icon: 51));
                Plugin.DataManager.Actions.AddRange([new(501, new("黑暗衝擊"), false, false, 12),
                    new(502, new("黑暗瞬發"), false, false, 0)]);
                Check(Show(0).Contains("無敵") && Show(0).Contains("禁詠唱關注"), "four status columns");
                Check(Show(4).Contains("死刑") && Show(4).Contains("範圍攻擊"), "four action columns");
                Check(Show(2, "新增", "幻惑").Contains("幻惑 (501)"), "lookup via native SID sheet");
                Show(2, "幻惑 (501)##501");
                Check(config.EncounterWatchLists["Dispellable"].Contains(501u), "add SID");
                foreach (var id in XaiverEncounterLists.Defaults(XaiverEncounterLists.Category.Tankbuster))
                    Plugin.DataManager.Actions.Add(new(id, new("預設讀條"), false, false, 10));
                var choices = Show(4, "新增", "黑暗");
                Check(choices.Contains("黑暗衝擊") && !choices.Contains("黑暗瞬發"), "AID picker");
                Show(4, "黑暗衝擊 (501)##501");
                Check(config.EncounterWatchLists["Tankbuster"].Contains(501u), "same ID distinct AID");
                Show(4, "複製本類");
                Show(5, "貼上合併");
                Check(config.EncounterWatchLists["Area"].Contains(501u), "user clipboard action merge");
                ImGui.Clipboard = "[502]";
                Show(5, "貼上合併");
                Check(!config.EncounterWatchLists["Area"].Contains(502u), "reject invalid action");
                Show(5, "重設本類");
                Check(config.EncounterWatchLists.ContainsKey("Area"), "requires confirmation");
                config.Fail = true;
                Show(5, "確認還原");
                Check(config.EncounterWatchLists.ContainsKey("Area"), "rollback");
                config.Fail = false;
                Show(5, "確認還原");
                Check(!config.EncounterWatchLists.ContainsKey("Area"), "reset single lane");
                ImGui.HoverLabel = "幻惑 (501)##501";
                Show(2);
                Check(!config.EncounterWatchLists["Dispellable"].Contains(501u) &&
                    config.EncounterWatchLists["Tankbuster"].Contains(501u), "Delete only hovered SID");
                ImGui.HoverLabel = null;
                ImGui.Clipboard = "do not read";
                var reads = ImGui.Reads;
                Show(2);
                Check(ImGui.Reads == reads, "no unsolicited clipboard reads");
                Show(-1, "複製預設來源");
                Check(ImGui.Clipboard == XaiverStatusRegistry.Source, "status reference URL");
                Check(Show(-1, "讀取四欄預設").Contains("來源不符") && ImGui.Reads == reads + 1,
                    "reject partial source from actual UI");
                Check(XaiverListSource.Parse(false, "[1,2]") == null &&
                    XaiverListSource.Parse(true, "[1,2]") == null, "reject fake defaults");
                Check(aeReads.Count == 0, "no unsolicited AE reads");
                Check(Show(-1, "讀取 AE 本機預設").Contains("1/2 欄") &&
                    aeReads.SequenceEqual(new[] { XaiverEncounterLists.Category.Invulnerable, XaiverEncounterLists.Category.NoCasting }),
                    "only read two matching local caches");
                Check(!config.EncounterWatchLists.ContainsKey("Invulnerable"), "AE preview does not save");
                Check(Show(0).Contains("AE 預設 1 筆"), "AE source label");
                Show(0, "合併");
                Check(config.EncounterWatchLists["Invulnerable"].Contains(7001u) && config.EncounterWatchLists["Invulnerable"].Contains(325u),
                    "user-requested AE merge retains Xaiver IDs");
                Check(!config.EncounterWatchLists.ContainsKey("NoCasting"), "missing cache does not save or clear other lanes");
                var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes("17,19")));
                const string cache = """{"formatVersion":1,"revision":1,"payload":{"data":[19,17],"downloadedAtUtc":"ignored"}}""";
                Check(XaiverAeListSource.ParseVerified(cache, 2, digest)?.SequenceEqual(new uint[] {17,19}) == true, "normalizes only cache IDs");
                Check(XaiverAeListSource.ParseVerified(cache.Replace("[19,17]", "[19,19]"), 2, digest) == null &&
                    XaiverAeListSource.ParseVerified(cache.Replace("[19,17]", "[19,18]"), 2, digest) == null &&
                    XaiverAeListSource.ParseVerified(cache.Replace("\"revision\":1", "\"revision\":2"), 2, digest) == null &&
                    XaiverAeListSource.ParseVerified(cache.Replace("\"data\":", "\"data\":[19,17],\"data\":"), 2, digest) == null,
                    "reject duplicates, unknown revision, modified and ambiguous AE data");
            }
            finally
            {
                ImGui.Tab = "狀態總覽";
                ImGui.HoverLabel = null;
                Plugin.DataManager.Actions.Clear();
            }
        }

        public static void Run()
        {
            var config = new Configuration { EncounterWatchLists = new() { ["Priority"] = [777], ["Area"] = [999] } };
            var sourceReads = new List<XaiverEncounterLists.Category>();
            var panel = new XaiverEncounterListsPanel(config, kind =>
            {
                sourceReads.Add(kind);
                return kind == XaiverEncounterLists.Category.Invulnerable ? [1382u, 987654u] : [1382u];
            });
            string Render(string? view = null, string? query = null, string? click = null)
            {
                ImGui.Choice = view;
                ImGui.Filter = query;
                ImGui.Click = click;
                ImGui.Output.Clear();
                panel.Draw();
                Check(ImGui.TabDepth == 0, "tab balanced");
                return string.Join("\n", ImGui.Output);
            }
            try
            {
                var world = Plugin.ObjectTable;
                var rows = Plugin.DataManager.Rows;
                rows.AddRange([new(0, new("skip")), new(2056, new("")), new(5546, new("炸彈")),
                    new(1384, new("炸彈")), new(910, new("Doom"), true), new(777, new("自訂")),
                    new(999, new("未標記")), new(1001, new("持續"), false, true), new(1002, new("部隊"), false, false, true)]);
                for (uint i = 6000; i < 10100; ++i) rows.Add(new(i, new("項目")));
                Plugin.ClientState.IsLoggedIn = true;
                Plugin.ClientState.TerritoryType = 1363;
                Plugin.DutyState.RowId = 1094;
                var self = new Plugin.ReplayActor(100, 50)
                {
                    StatusList = [new(5546, 0, 6), new(999, 1122, 3, 81), new(999, 1121, 2, 82),
                        new(99999, 0, -1), new(1001, 1, 5), new(1002, 2, 7)]
                };
                world.LocalPlayer = self;
                var ally = new Plugin.ReplayActor(10, 51) { StatusList = [new(910, 2, 4, 9)] };
                Plugin.PartyList = [new(self), null, new(ally), new(ally)];
                Plugin.TargetManager.Target = ally;
                var first = Render();
                Check(first.Contains("遊戲表 4108 筆　符合 7 筆") && first.Contains("隊員 3") &&
                    first.Contains("參數 1121") && first.Contains("參數 1122") && !first.Contains("〔目前目標〕") &&
                    first.Contains("99999　未收錄｜僅觀察") && first.Contains("持續生效") &&
                    first.Contains("部隊效果生效") && first.Contains("既有驅散候選") && first.Contains("絕妖星本人炸彈倒數"),
                    "live sample, anonymous, permanent, unknown, distinct sources, no duplicate subjects");
                Plugin.ClientState.TerritoryType = 698;
                Plugin.DutyState.RowId = 259;
                Check(!Render().Contains("絕妖星本人炸彈倒數"), "other duty");
                self.StatusList = [new(1384, 0, 4)];
                Check(Render().Contains("O4S 本人炸彈倒數"), "O4S local status");
                // Load all eight extra references after the original catalog-size check.
                uint[] extra = [1380, 1381, 1382, 454, 587, 452, 1023, 1385];
                foreach (var id in extra) rows.Add(new(id, new($"原文{id}")));
                foreach (var id in extra)
                {
                    self.StatusList = [new(id, 0, 8)];
                    var detail = Render(click: "更新資料表");
                    var scope = id switch
                    {
                        587 => "本人取得",
                        452 or 1385 => "本人取得（Omega）",
                        1023 => "目標記錄；本人提示分 Delta／Omega",
                        _ => "本人取得／解除"
                    };
                    Check(detail.Contains($"原文{id}｜僅觀察") && detail.Contains("cactbot O4S 對照：" + scope)
                        && !detail.Contains("提示規則："), $"O4S reference without action {id}");
                }
                Plugin.DutyState.RowId = 1094;
                Check(!Render().Contains("cactbot O4S"), "not this duty");
                Plugin.DutyState.RowId = 259;
                self.StatusList = [];
                ally.StatusList = [new(1382, 0, 5)];
                Check(!Render().Contains("cactbot O4S"), "not self");
                Check(Render("遊戲全表", "1382").Contains("cactbot O4S 對照：本人取得／解除")
                    && Render().Contains("BMR：絕妖星"), "coexisting catalog references");
                Render("目前狀態", "");
                self.StatusList = [new(1384, 0, float.NaN), new(2056, 1121, 10)];
                Check(!Render().Contains("O4S 本人炸彈倒數") && !Render().Contains("提示規則：絕妖星"),
                    "invalid TTL, cross-duty marker");
                ally.StatusList = [new(910, 0, 1.25f)];
                Check(!Render().Contains("既有驅散候選"), "short timer without changing the job rule");
                ally.StatusList = [new(910, 2, 4, 9)];
                self.StatusList = [new(1384, 0, 4), new(1384, 0, 4, 8)];
                Check(!Render().Contains("O4S 本人炸彈倒數"), "multiple local bombs are ambiguous");
                self.StatusList = [new(999, 1, 4, 81), new(999, 2, 6, 81)];
                Check(Render().Contains("同來源 2 筆") && !Render().Contains("5546"), "no fabricated instance or stale sample");
                self.StatusList = [];
                Plugin.PartyList = [];
                Check(Render().Contains("〔目前目標〕") && !Render().Contains("既有驅散候選"), "target");
                Plugin.ClientState.IsPvP = true;
                Check(!Render().Contains("Doom"), "PvP");
                Plugin.ClientState.IsPvP = false;
                Plugin.Transitioning = true;
                Check(!Render().Contains("Doom"), "transition");
                Plugin.Transitioning = false;
                world.LocalPlayer = null;
                Check(!Render().Contains("Doom"), "no local actor");
                Check(Render("遊戲全表", "10099").Contains("10099　項目"), "not truncated to watch-list size");
                Check(Render(null, "項目").Contains("1/513 頁") && Render(click: "下一頁").Contains("6008　項目"), "pagination");
                var watch = Render("Xaiver 清單", "");
                Check(watch.Contains("777　自訂") && !watch.Contains("999　未標記"), "no action ID overlap");
                Check(Render("BMR 七絕").Contains("2056　無名稱") && !Render().Contains("1384"), "duty index");
                Check(Render("提示規則").Contains("符合 3 筆") && Render("既有驅散候選").Contains("符合 1 筆"), "capabilities");
                var all = new Registry(Enumerable.Range(1, 6000).Select(i => new Registry.Row((uint)i, "")), null, new uint[96]);
                Check(all.Catalog.Count(r => all.Includes(Registry.View.Ultimate, r)) == 188 && all.ReferenceCount == 0, "reference sets");
                Check(Registry.Classify(new(0, "unknown", true)) == Registry.Capability.Observe &&
                    Registry.Classify(new(1384, "Bomb", true)) == Registry.Capability.Hint, "metadata cannot escalate");
                Check(Render("RSR 四類", click: "複製來源網址").Contains("已複製") && ImGui.Clipboard == Registry.Source, "source");
                ImGui.Clipboard = "1234, 5546;";
                Check(Render(click: "貼入四類對照").Contains("未變更") && config.StatusReferenceIds == null, "reject partial source");
                config.StatusReferenceIds = [1, 2, 3];
                config.Fail = true;
                Check(Render(click: "清除 RSR 對照").Contains("儲存失敗") && config.StatusReferenceIds?.Length == 3, "rollback");
                config.Fail = false;
                Check(Render(click: "清除 RSR 對照").Contains("已清除") && config.StatusReferenceIds == null, "clear only reference");
                Check(sourceReads.Count == 0, "unified status page must not read AE without a button press");
                var unified = Render("來源整合", "1382", "讀取 AE 狀態來源");
                Check(sourceReads.SequenceEqual(new[] { XaiverEncounterLists.Category.Invulnerable, XaiverEncounterLists.Category.NoCasting }) &&
                    unified.Contains("AE：無敵／禁詠唱") && unified.Contains("BMR：絕妖星") &&
                    unified.Contains("僅觀察") && !unified.Contains("提示規則："), "same SID keeps labels and does not grant action");
                Check(Render(null, "987654").Contains("987654　未收錄") &&
                    Render(null, "AE：無敵").Contains("AE：無敵"), "missing client rows and source search");
                Check(sourceReads.Count == 2 && !config.EncounterWatchLists.ContainsKey("Invulnerable") &&
                    config.StatusReferenceIds == null, "source preview never serializes AE or changes saved rules");
                ListChecks();
            OnlineCenterChecks();
                Console.WriteLine("PASS: native status catalog, live subjects, provenance and capability routing through encounter lists.");
            }
            finally
            {
                Plugin.ObjectTable.LocalPlayer = null;
                Plugin.TargetManager.Target = null;
                Plugin.DataManager.Rows.Clear();
                Plugin.ClientState.TerritoryType = Plugin.DutyState.RowId = 0;
                Plugin.PartyList = [];
                Plugin.ClientState.IsLoggedIn = Plugin.ClientState.IsPvP = Plugin.Transitioning = false;
                ImGui.Output.Clear();
                ImGui.Choice = ImGui.Filter = ImGui.Click = null;
                ImGui.Clipboard = "";
            }
        }
    }
}

namespace Dalamud.Interface.Textures
{
    internal record struct GameIconLookup(uint Id);
}
namespace Xaiver.Dalamud
{
    internal static partial class Plugin
    {
        internal static class Textures
        {
            internal sealed class Icon
            {
                internal int Handle => 1;
                internal Icon? GetWrapOrDefault() => null;
            }
            internal static Icon GetFromGameIcon(global::Dalamud.Interface.Textures.GameIconLookup lookup) => new();
        }
    }
}
namespace Dalamud.Bindings.ImGui
{
    internal enum ImGuiKey { Delete }
    internal enum ImGuiTableColumnFlags { WidthFixed }
    internal enum ImGuiTableFlags { BordersInner, Resizable, ScrollX, SizingFixedFit }
    internal static partial class ImGui
    {
        internal static int Column = -1, Edit = -1, Depth, Popup = -1;
        internal static string Tab = "狀態總覽";
        internal static string? HoverLabel;
        internal static bool Hover;
        internal static void PushID(int n) { Column = n; Depth++; }
        internal static void PopID() { Column = -1; Depth--; }
        internal static bool BeginTable(string name, int count, ImGuiTableFlags flags, System.Numerics.Vector2 size)
            { ++Depth; return count == 4; }
        internal static void EndTable() => --Depth;
        internal static void TableSetupColumn(string name, ImGuiTableColumnFlags flags, float width) => Output.Add(name);
        internal static void TableSetupScrollFreeze(int x, int y) { }
        internal static void TableHeadersRow() { }
        internal static void TableNextRow() { }
        internal static bool TableNextColumn() => true;
        internal static System.Numerics.Vector2 GetContentRegionAvail() => new(1000, 900);
        internal static float GetFontSize() => 16;
        internal static void SetNextItemWidth(float width) { }
        internal static bool IsItemHovered() => Hover;
        internal static bool IsKeyPressed(ImGuiKey key, bool repeat) => Hover;
        internal static void OpenPopup(string title) => Popup = Column;
        internal static bool BeginPopup(string title) => Popup == Column;
        internal static bool BeginPopupContextItem(string title) => false;
        internal static void CloseCurrentPopup() => Popup = -1;
        internal static void EndPopup() { }
        internal static void BeginTooltip() { }
        internal static void BeginGroup() => Depth++;
        internal static void EndGroup() => Depth--;
        internal static bool IsItemClicked() => false;
        internal static void EndTooltip() { }
        internal static void Image(int handle, System.Numerics.Vector2 size) { }
    }
}
