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
    internal interface IPlayerCharacter : IBattleChara { }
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
                return this.Any(x => x is Row r && r.RowId == id);
            }
        }
        internal static class DataManager
        {
            internal static Table<Row> Rows = [];
            internal static Table<T> GetExcelSheet<T>() => (Table<T>)(object)Rows;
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
            if (label != "狀態總覽") return false;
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
        internal static bool Selectable(string label, bool selected) => Choice == label;
        internal static bool InputTextWithHint(string id, string hint, ref string text, int len)
        {
            if (Filter == null) return false;
            text = Filter;
            Filter = null;
            return true;
        }
        internal static bool SmallButton(string label) => Click == label;
        internal static bool Button(string label) => Click == label;
        internal static void SameLine() { }
        internal static void TextUnformatted(string text) => Output.Add(text);
        internal static void SetClipboardText(string text) => Clipboard = text;
        internal static string GetClipboardText() => Clipboard;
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

        public static void Run()
        {
            var config = new Configuration { EncounterWatchLists = new() { ["Priority"] = [777], ["Area"] = [999] } };
            var panel = new XaiverEncounterListsPanel(config);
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
