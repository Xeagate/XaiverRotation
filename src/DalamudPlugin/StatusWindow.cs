using Dalamud.Game;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using System;
using System.Numerics;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class StatusWindow : Window
{
    private readonly Configuration configuration;
    private readonly CombatAutoRotation autoRotation;
    private readonly XaiverAppearance appearance;
    private readonly XaiverGameStatusPanel gameStatus;
    private readonly XaiverJobOpenerWorkspace jobOpeners;
    private readonly XaiverJobDefaultsPanel jobDefaults = new();
    private readonly XaiverSkillPanel skillPanel = new();
    private readonly XaiverPvpPanel pvpPanel = new();
    private readonly XaiverPvpPracticePanel pvpPractice = new();
    private const int OverviewPage = 0;
    private const int JobWorkspacePage = 1;
    private const int ActionsPage = 2;
    private const int AppearancePage = 3;
    private const int DiagnosticsPage = 4;
    private const int ShortcutsPage = 5;
    private const int GameStatusPage = 6;
    private const int QueuePage = 7;
    private const int PluginOptionsPage = 8;
    private static readonly int[] SidebarOrder =
    [
        OverviewPage, JobWorkspacePage, ActionsPage, QueuePage,
        GameStatusPage, ShortcutsPage, DiagnosticsPage, AppearancePage, PluginOptionsPage,
    ];
    private const string SolverTab = "職業循環求解器";
    private const string AbilityWeaveLabel = "能力技（插技／oGCD）";
    private enum SolverSection { Pve, PvpPractice, PvpReference }
    private SolverSection solverSection;
    private bool focusSolverTab;
    private bool focusBurstMedicineTab;
    private bool burstMedicineTabVisible;
    private readonly RangedLivePreview rangedPreview = new();
    private uint labJob;
    private bool roleCombat = true, roleTarget = true, roleArea, roleBurst = true;
    private bool roleGcd = true, roleWeave = true, roleReady = true, roleNeedsHealing = true;
    private int roleResource = -1;

    internal System.Action? DrawPluginOptions { get; set; }
    internal System.Action? ToggleTimeline { get; set; }
    internal System.Action? ToggleBossModAi { get; set; }
    internal System.Action? OpenUpdateNotes { get; set; }
    internal System.Action? DrawAppearanceSettings { get; set; }
    internal System.Action? DrawBurstMedicineSettings { get; set; }
    internal System.Action? DrawGcdQueueSettings { get; set; }
    internal System.Action? FollowCurrentBurstMedicineJob { get; set; }
    internal System.Action? ToggleJobCombatOptions { get; set; }
    internal System.Action? ToggleHud { get; set; }
    internal Action? DrawManualMacroQueue { get; set; }
    private int page;
    private string filter = "";
    private static readonly (string Name, string Keywords)[] Pages =
    [
        ("總覽", "主頁 戰鬥 目前職業 公共冷卻 gcd 版本"),
        ("職業與循環", "主動攻擊 主動開怪 自動 手動 技能循環 職業實驗室 預設 配置 近戰 遠敏 法系 坦克 治療 機工士 熱量 電量 野火 過熱 離線模擬 職業循環求解器 求解器 PvE 循環 PvP 職業參考 PvP 情境演練 競技 唯讀 PVE_AI 教學模式 GCD 提前送技 技能銜接 熱鍵列 高亮 顏色 爆發藥 藥品 力量 靈巧 智力 意力 濃縮藥"),
        ("職業技能", "最近技能 記錄 公共冷卻 gcd HUD"),
        ("主題外觀", "介面 字型 配色 顯示 液態玻璃 透明 色系 懸浮窗 診斷 縮放 間距 緊湊 排版 內距"),
        ("職能診斷", "求解器狀態 診斷 判定鏈 Always GCD oGCD 教學 離線"),
        ("快捷指令", "熱鍵 快捷鍵 快捷列巨集 巨集 複製 手動 自動 manual auto toggle 職業 時間軸 懸浮窗 120爆發 burst"),
        ("遊戲狀態", "角色 區域 卡片 小隊 目標 血量"),
        ("技能佇列", "隊列 排隊 插技 判定鏈 執行窗口 巨集 GCD 動畫鎖"),
        ("插件設定", "常用 系統 自動與目標 視窗與面板 宏巨集 復活 團滅 冷卻 DTR HUD auto options settings"),
    ];
    private bool copiedShortcut;
    private readonly XaiverCombatRecordPanel combatRecord;
    private readonly IXaiverSemanticRotation rotation = new XaiverMachinistSemanticRotation();
    private int targets = 1;
    private int heat = 50;
    private int battery = 50;
    private int slots = 1;
    private bool overheat;
    private bool burst = true;
    private bool drill = true;
    private bool wildfire = true;
    private bool reassemble = true;
    private XaiverSemanticRotationEvaluation? preview;
    private readonly XaiverAcrRegistry acrRegistry = new();

    public StatusWindow(Configuration configuration, CombatAutoRotation autoRotation, XaiverAppearance appearance, XaiverJobOpenerWorkspace jobOpeners, XaiverCombatRecordPanel combatRecord) : base("XaiverRotation###XaiverRotation — Read-only Preview")
    {
        this.configuration = configuration;
        this.jobOpeners = jobOpeners;
        this.combatRecord = combatRecord;
        this.autoRotation = autoRotation;
        this.appearance = appearance;
        gameStatus = new XaiverGameStatusPanel(appearance);
        Flags |= ImGuiWindowFlags.NoBackground;
        Size = new Vector2(850, 560);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(610, 390), MaximumSize = new Vector2(1800, 1200) };
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnOpen() => jobDefaults.FollowOnNextView();

    public override void Draw()
    {
        burstMedicineTabVisible = false;
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(9, 7) *
            XaiverPresentationOptions.Spacing(configuration.UiSpacingScale, configuration.UiCompactLayout));
        try
        {
            var (jobName, jobCode) = CurrentOverviewJob();
            string PageLabel(int index) => index == OverviewPage ? jobName : Pages[index].Name;
            string NavLabel(int index) => index == OverviewPage && !string.IsNullOrWhiteSpace(jobCode)
                ? $"{jobName} {jobCode}" : PageLabel(index);
            bool MatchesPage(int index) => Matches(index, PageLabel(index), index == OverviewPage ? jobCode : null);
            var maxLabelWidth = SidebarOrder.Max(i => ImGui.CalcTextSize(NavLabel(i)).X);
            var style = ImGui.GetStyle();
            var navWidth = MathF.Max(148, maxLabelWidth + SidebarTextInset() + SidebarIconGap() +
                2 * style.WindowPadding.X + style.ScrollbarSize);
            var showNavigation = XaiverWindowSurface.BeginRegion("XaiverNavigation", new Vector2(navWidth, 0), false,
                0.55f, appearance.Look.SecondaryBackground.WithAlpha(1f).ToAbgr());
            if (showNavigation)
            {
                DrawBrandCard();
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputTextWithHint("##XaiverSettingSearch", "搜尋設定", ref filter, 72) &&
                    !string.IsNullOrWhiteSpace(filter))
                {
                    foreach (var i in SidebarOrder)
                        if (MatchesPage(i)) { Navigate(i); break; }
                }
                ImGui.Separator();
                // Restore the original full menu; search only filters labels.
                foreach (var i in SidebarOrder)
                    if (MatchesPage(i))
                        Nav(i, NavLabel(i));
                if (!string.IsNullOrWhiteSpace(filter) && !SidebarOrder.Any(MatchesPage))
                    ImGui.TextDisabled("找不到相符分頁。");
                ImGui.Separator();
                if (ImGui.Button("時間軸編輯器##Xaiver時間軸", new Vector2(-1, 0))) ToggleTimeline?.Invoke();
                if (ImGui.Button("小夜 BMR##XaiverBossModLauncher", new Vector2(-1, 0))) ToggleBossModAi?.Invoke();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("開啟 BossMod Reborn 繁中控制窗，可調整雷達、提示、移動與身位。");
                if (ImGui.Button("更新資訊##XaiverUpdateNotes", new Vector2(-1, 0))) OpenUpdateNotes?.Invoke();
                DrawSidebarFooter();
            }
            ImGui.EndChild();
            ImGui.SameLine();
            if (XaiverWindowSurface.BeginRegion("XaiverPage", new Vector2(0, 0), false, 0.34f))
            {
                var pageInk = appearance.Look.IsMetallic ? appearance.Look.Label : appearance.Look.Accent;
                ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(pageInk.ToAbgr()), PageLabel(page));
                ImGui.Separator();
                switch (page)
                {
                    case JobWorkspacePage: DrawJobWorkspace(); break;
                    case ActionsPage: DrawActions(); break;
                    case AppearancePage: DrawAppearanceSettings?.Invoke(); break;
                    case PluginOptionsPage: DrawPluginOptions?.Invoke(); break;
                    case DiagnosticsPage: DrawDiagnostics(); break;
                    case ShortcutsPage: DrawShortcuts(); break;
                    case GameStatusPage: gameStatus.Draw(); break;
                    case QueuePage: DrawQueue(); break;
                    default: DrawOverview(); break;
                }
            }
            ImGui.EndChild();
        }
        finally { ImGui.PopStyleVar(); }
    }

    private void DrawBrandCard()
    {
        // The square source fills the square card without stretching. Keep a
        // slim inset so the edge remains inside the card's rounded frame.
        var width = MathF.Max(1, ImGui.GetContentRegionAvail().X);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(5));
        var visible = XaiverWindowSurface.BeginRegion("XaiverBrand", new Vector2(0, width), true, 0.48f,
            appearance.Look.SecondaryBackground.ToAbgr());
        try
        {
            if (!visible) return;
            var available = ImGui.GetContentRegionAvail();
            var artSize = MathF.Floor(MathF.Min(available.X, available.Y));
            if (artSize <= 0) return;
            var origin = ImGui.GetCursorPos();
            ImGui.SetCursorPos(origin + (available - new Vector2(artSize)) * .5f);
            var artMin = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton("##XaiverBrandHome", new Vector2(artSize)))
            {
                filter = "";
                Navigate(OverviewPage);
            }
            var artMax = artMin + new Vector2(artSize);
            if (Plugin.Textures.GetFromManifestResource(typeof(Plugin).Assembly, Plugin.BrandArtworkResource).TryGetWrap(out var icon, out _))
                ImGui.GetWindowDrawList().AddImage(icon.Handle, artMin, artMax, Vector2.Zero, Vector2.One, 0xFFFFFFFFu);
            else
                ImGui.GetWindowDrawList().AddText(artMin + new Vector2(5), 0xFFFFFFFFu, "Xaiver");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("回到主頁");
        }
        finally
        {
            ImGui.EndChild();
            ImGui.PopStyleVar();
        }
    }

    private static void DrawSidebarFooter()
    {
        // Use the empty space at the bottom when it fits. In a short window the
        // footer follows the buttons and scrolls rather than covering them.
        var footerHeight = 2 * ImGui.GetTextLineHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y + 2f;
        var gap = MathF.Max(0, ImGui.GetContentRegionAvail().Y - footerHeight);
        if (gap > 0) ImGui.SetCursorPosY(ImGui.GetCursorPosY() + gap);
        ImGui.Separator();
        var version = typeof(Plugin).Assembly.GetName().Version;
        ImGui.TextDisabled($"v{version?.ToString(3) ?? "?"}");
        ImGui.TextDisabled("API 15");
    }

    internal void OpenShortcuts()
    {
        page = ShortcutsPage;
        filter = "";
        copiedShortcut = false;
        IsOpen = true;
    }

    private void DrawDirectCycleControls()
    {
        ImGui.TextUnformatted("主動攻擊與循環");
        ControlWidgets.Header(autoRotation);
        var job = jobDefaults.SelectedJob;
        var current = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var reason = CombatAutoRotation.StartBlockedReason();
        ImGui.TextWrapped("自動／手動只啟動循環，預設等你先開怪。進戰後，自動會選敵，手動由你選敵。");
        if (job != current) ImGui.TextDisabled("請切換到這個職業再啟動。");
        if (ImGui.BeginTable("##DirectMacroControls", 3, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawMode("自動", XaiverFloatingMode.Auto);
                DrawMode("手動", XaiverFloatingMode.Manual);
                DrawMode("關閉", XaiverFloatingMode.Off);
            }
            finally { ImGui.EndTable(); }
        }
        void DrawMode(string label, XaiverFloatingMode mode)
        {
            ImGui.TableNextColumn();
            ImGui.BeginDisabled(mode == XaiverFloatingMode.Off ? !autoRotation.IsEnabled :
                job != current || current == 0 || reason is not null);
            try
            {
                if (XaiverWindowSurface.ControlButton(label + "##JobAttack", primary: autoRotation.SelectedMode == mode))
                    autoRotation.SelectJobAttack(job, mode, configuration.AreaFor(job));
            }
            finally { ImGui.EndDisabled(); }
        }
        var activePull = configuration.SelectedPullFor(job);
        ImGui.BeginDisabled(job == 0 || (job != current && !activePull));
        try
        {
            if (ImGui.Checkbox("主動開怪", ref activePull))
                configuration.SetSelectedPullFor(job, activePull);
        }
        finally { ImGui.EndDisabled(); }
        ImGui.TextWrapped("依職業記住設定。勾選且循環啟動時，每場只對你已選的敵人開怪，倒數時等待。取消勾選不會關閉循環。");
        if (Plugin.IsTraining) ImGui.TextDisabled("練習模式只提示，不會出手。");
        ImGui.TextWrapped(autoRotation.IsEnabled ? autoRotation.Status :
            reason ?? "環境條件已通過，請選擇自動或手動。");
        if (!autoRotation.IsEnabled && autoRotation.Status != "關閉" && autoRotation.Status != reason)
            ImGui.TextWrapped($"上次執行結果：{autoRotation.Status}");
        ImGui.Separator();
    }

    private void DrawShortcuts()
    {
        ImGui.TextUnformatted("快捷列巨集");
        ImGui.TextWrapped("每項功能只列一次。點名稱複製下方顯示的指令，貼到遊戲的使用者巨集，再拖到快捷列。");
        var columns = Math.Clamp((int)(ImGui.GetContentRegionAvail().X / (ImGui.GetFontSize() * 13)), 1, 3);
        if (ImGui.BeginTable("XaiverCommands", columns, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawShortcut("手動模式", "/xaiver manual");
                DrawShortcut("自動模式", "/xaiver auto");
                DrawShortcut("停止循環", "/xaiver stop");
                DrawShortcut("快速啟停", "/xaiver toggle");
                DrawShortcut("主視窗", "/xaiver");
                DrawShortcut("小型控制", "/xaiver control");
                DrawShortcut("技能 HUD", "/xaiver hud");
                DrawShortcut("插件設定", "/xaiver settings");
                DrawShortcut("職業與循環", "/xaiver jobs");
                DrawShortcut("懸浮窗", "/xaiver float");
                DrawShortcut("Xaiver時間軸", "/xaiver timeline");
                DrawShortcut("快捷指令", "/xaiver hotkeys");
                DrawShortcut("啟用120爆發", "/xaiver burst on");
                DrawShortcut("關閉120爆發", "/xaiver burst off");
                DrawShortcut("切換120爆發", "/xaiver burst toggle");
                DrawShortcut("占星焦點發卡", "/xaiver card");
            }
            finally { ImGui.EndTable(); }
        }
        ImGui.TextWrapped("快速啟停會停止目前循環，或從關閉切到手動。舊巨集 start、options 仍可使用，分別等同 manual、settings。");
        ImGui.TextWrapped("120爆發指令只修改當前職業，不必指定職業。把「切換120爆發」放在快捷列，同一顆鍵就能開或關。");
        if (copiedShortcut) ImGui.TextDisabled("已複製指令，可貼到遊戲的使用者巨集。");
    }

    private void DrawShortcut(string title, string command)
    {
        ImGui.TableNextColumn();
        ImGui.PushID(command);
        if (ImGui.Button(title, new Vector2(-1, 28)))
        {
            ImGui.SetClipboardText(command);
            copiedShortcut = true;
        }
        ImGui.TextUnformatted(command);
        ImGui.PopID();
    }

    private static (string Name, string? Code) CurrentOverviewJob()
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ObjectTable.LocalPlayer is not { } player ||
            player.ClassJob.RowId == 0 || !player.ClassJob.IsValid)
            return (Pages[OverviewPage].Name, null);

        var classJob = player.ClassJob;
        var job = XaiverRoleLab.Find(classJob.RowId);
        var code = job.Code;
        if (code is null && Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>(ClientLanguage.English)
                .TryGetRow(classJob.RowId, out var englishJob))
            code = englishJob.Abbreviation.ToString();
        var name = job.Code is not null ? UiZhTw.Label(job.Code) : classJob.Value.Name.ToString();
        return (string.IsNullOrWhiteSpace(name) ? Pages[OverviewPage].Name : name, code);
    }

    private bool Matches(int index, string label, string? jobCode)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        var term = filter.Trim();
        return label.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               Pages[index].Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               Pages[index].Keywords.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               jobCode?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static float SidebarIconSize() => ImGui.GetFontSize() * 1.12f;
    private static float SidebarInset() => ImGui.GetFontSize() * .55f;
    private static float SidebarIconGap() => MathF.Max(4f, ImGui.GetTextLineHeight() * .3f);
    private static float SidebarTextInset() => SidebarInset() + SidebarIconSize() + SidebarIconGap();

    private void Nav(int index, string label)
    {
        var height = MathF.Max(26f, MathF.Max(ImGui.GetTextLineHeight(), SidebarIconSize()) + 6f);
        if (ImGui.Selectable($"###XaiverNav{index}", page == index, ImGuiSelectableFlags.None, new Vector2(0, height)))
            Navigate(index);

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var spacing = ImGui.GetStyle().ItemSpacing * .5f;
        var left = min.X + spacing.X;
        var middleY = (min.Y + max.Y) * .5f;
        var iconSize = SidebarIconSize();
        var iconCenter = new Vector2(left + SidebarInset() + iconSize * .5f, middleY);
        var active = page == index;
        var draw = ImGui.GetWindowDrawList();
        const uint activeIcon = 0xFFFFC8D5; // Bright lavender, ABGR.
        const uint idleIcon = 0xFFD6B4B9;
        var iconInk = active ? activeIcon : idleIcon;
        if (active)
            draw.AddRectFilled(new Vector2(left, min.Y + spacing.Y),
                new Vector2(left + 2f, max.Y - spacing.Y), activeIcon, 1f);

        if (index == OverviewPage)
            DrawJobProfileIcon(draw, iconCenter, iconSize, iconInk);
        else
            DrawSectionNavIcon(draw, index, iconCenter, iconSize, iconInk);
        var textAt = new Vector2(left + SidebarTextInset(), middleY - ImGui.CalcTextSize(label).Y * .5f);
        // Both Chinese and English use the same current UI font and size as every section.
        draw.AddText(textAt, ImGui.GetColorU32(ImGuiCol.Text), label);
    }

    private void DrawQueue()
    {
        DrawManualMacroQueue?.Invoke();
        ImGui.Separator();
        XaiverQueuePanel.Draw(autoRotation, appearance);
    }

    private static void DrawSectionNavIcon(ImDrawListPtr draw, int index, Vector2 center, float size, uint ink)
    {
        var unit = size / 20f;
        var stroke = Math.Max(1f, 2f * unit);
        Vector2 P(float x, float y) => center + new Vector2(x, y) * unit;
        void Line(float x1, float y1, float x2, float y2) =>
            draw.AddLine(P(x1, y1), P(x2, y2), ink, stroke);
        void Dot(float x, float y, float radius) => draw.AddCircleFilled(P(x, y), radius * unit, ink);

        switch (index)
        {
            case JobWorkspacePage: // Two arrows form the rotation.
                draw.PathArcTo(center, 7.5f * unit, MathF.PI, 1.79f * MathF.PI, 14);
                draw.PathStroke(ink, ImDrawFlags.None, stroke);
                draw.PathArcTo(center, 7.5f * unit, 0f, .79f * MathF.PI, 14);
                draw.PathStroke(ink, ImDrawFlags.None, stroke);
                draw.AddTriangleFilled(P(4,-4), P(9,-4), P(7,-8), ink);
                draw.AddTriangleFilled(P(-4,4), P(-9,4), P(-7,8), ink);
                break;
            case ActionsPage: // Lightning bolt.
                draw.AddQuadFilled(P(2,-10), P(-7,1), P(2,1), P(4,-10), ink);
                draw.AddQuadFilled(P(7,-2), P(0,-2), P(-3,10), P(-1,10), ink);
                break;
            case AppearancePage: // Theme sliders.
                for (var i = 0; i < 3; i++)
                {
                    var y = 6 * (i - 1);
                    Line(-8, y, 8, y);
                    Dot(i == 1 ? 4 : -3 + i, y, 2.35f);
                }
                break;
            case PluginOptionsPage: // Gear; draw at the same scale and ink as the other sidebar icons.
                draw.AddCircle(center, 6.2f * unit, ink, 20, stroke);
                draw.AddCircle(center, 2.3f * unit, ink, 14, stroke);
                for (var i = 0; i < 8; ++i)
                {
                    var angle = i * MathF.Tau / 8;
                    var x = MathF.Cos(angle);
                    var y = MathF.Sin(angle);
                    Line(x * 6.1f, y * 6.1f, x * 9, y * 9);
                }
                break;
            case DiagnosticsPage: // Inspection list.
                for (var y = -6; y <= 6; y += 6)
                {
                    Dot(-7, y, 1.35f);
                    Line(-3, y, 8, y);
                }
                break;
            case ShortcutsPage: // Command prompt.
                Line(-7, -5, -2, 0);
                Line(-2, 0, -7, 5);
                Line(1, 6, 8, 6);
                break;
            case QueuePage: // Queue rows.
                for (var y = -6; y <= 6; y += 6) Line(-8, y, 8, y);
                break;
            case GameStatusPage: // Monitor.
                draw.AddRect(P(-8,-7), P(8,4), ink, unit, ImDrawFlags.None, stroke);
                Line(0, 4, 0, 8);
                Line(-5, 8, 5, 8);
                break;
        }
    }

    private void Navigate(int index)
    {
        if (index == JobWorkspacePage && page != index) jobDefaults.FollowOnNextView();
        page = index;
        if (index != JobWorkspacePage || string.IsNullOrWhiteSpace(filter)) return;
        bool Has(string term) => filter.Contains(term, StringComparison.OrdinalIgnoreCase);
        if (Has("爆發藥") || Has("藥品") || Has("濃縮藥"))
        {
            focusSolverTab = false;
            focusBurstMedicineTab = true;
            return;
        }

        if (Has("演練") || Has("情境") || Has("PVE_AI"))
            solverSection = SolverSection.PvpPractice;
        else if (Has("PvP") || Has("職業參考") || Has("競技") || Has("唯讀"))
            solverSection = SolverSection.PvpReference;
        else if (Has("求解") || Has("離線") || Has("模擬") || Has("PvE"))
            solverSection = SolverSection.Pve;
        else
            return;

        focusBurstMedicineTab = false;
        focusSolverTab = true;
    }

    private static void DrawJobProfileIcon(ImDrawListPtr draw, Vector2 center, float size, uint ink)
    {
        var unit = size / 20f;
        Vector2 P(float x, float y) => center + new Vector2(x, y) * unit;
        draw.AddCircleFilled(P(-3, -5), 3.6f * unit, ink);
        draw.PathArcTo(P(-3, 6), 6.5f * unit, MathF.PI, 1.58f * MathF.PI, 12);
        draw.PathLineTo(P(1, 0));
        draw.PathLineTo(P(1, 8));
        draw.PathLineTo(P(-6, 8));
        draw.PathFillConvex(ink);

        // A separate shield silhouette keeps the mark legible at sidebar size.
        draw.AddQuadFilled(P(2.5f, 0), P(6, -1.5f), P(9.5f, 0), P(8.8f, 5.5f), ink);
        draw.AddQuadFilled(P(2.5f, 0), P(8.8f, 5.5f), P(6, 8), P(3.2f, 5.5f), ink);
        draw.AddLine(P(6, .1f), P(6, 5.7f), 0x66000000u, Math.Max(1f, unit));
    }

    private void DrawOverview()
    {
        if (XaiverWindowSurface.BeginRegion("XaiverHint", new Vector2(0, 46), true,
            0.48f, appearance.Look.SecondaryBackground.WithAlpha(1f).ToAbgr()))
        {
            ImGui.TextWrapped("用左側搜尋跳到設定。循環啟停與單體／群體設定請使用控制懸浮窗，或插件設定的「自動與目標」。");
        }
        ImGui.EndChild();

        if (ImGui.CollapsingHeader("戰鬥狀態與技能紀錄", ImGuiTreeNodeFlags.DefaultOpen))
        {
            ControlWidgets.Header(autoRotation);
            ControlWidgets.GcdBar();
            ImGui.Spacing();
            ImGui.TextUnformatted("技能紀錄");
            ControlWidgets.DrawTrace(compact: false);
        }
        if (ImGui.CollapsingHeader("職業狀態與量譜"))
            DrawCombat();
        if (ImGui.Button("查看快捷指令")) OpenShortcuts();
        if (ImGui.CollapsingHeader("版本與相容性"))
            ImGui.TextWrapped("Dalamud API 15・預覽版。GitHub 建置通過不等於遊戲內驗收。");
    }

    private void DrawActions()
    {
        ControlWidgets.GcdBar();
        if (ImGui.Button("顯示／隱藏技能 HUD")) ToggleHud?.Invoke();
        ImGui.Separator();
        skillPanel.Draw(configuration, quickToggle: true);
        if (ImGui.CollapsingHeader("最近送出的技能")) ControlWidgets.DrawTrace(compact: false);
    }

    private void DrawCombat()
    {
        if (Plugin.ClientState.IsPvP)
        {
            ImGui.TextUnformatted("PvP 中不啟用即時戰鬥功能。");
            return;
        }
        var liveJob = XaiverRoleLab.Find(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);
        if (liveJob.Capability is XaiverJobCapability.Offline)
        {
            ImGui.TextUnformatted($"{UiZhTw.Label(liveJob.Code)}・僅限離線預覽");
            ImGui.TextWrapped("此職業尚無即時建議，也不會代為施放技能。可到職業實驗室試跑範例。");
            return;
        }
        if (liveJob.Capability is XaiverJobCapability.Unsupported)
        {
            ImGui.TextUnformatted("目前未選擇支援即時功能的職業。");
            ImGui.TextWrapped("仍可在「職業與循環」使用離線模擬。");
            return;
        }
        if (!Plugin.ClientState.IsPvP && Plugin.ClientState.IsLoggedIn &&
            Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId is 23 or 38)
        {
            ImGui.TextUnformatted("吟遊詩人／舞者・自動循環預覽與建議");
            var rangedPreviewArea = autoRotation.AreaPreferenceFor(configuration, liveJob.Row);
            ImGui.BeginDisabled(!configuration.RotationEnabledFor(liveJob.Row));
            if (ImGui.Checkbox("群體功能（全職業）", ref rangedPreviewArea))
                autoRotation.TrySetAreaPreference(configuration, liveJob.Row, rangedPreviewArea);
            ImGui.EndDisabled();
            var liveArea = autoRotation.IsEnabled && autoRotation.ActiveJob == liveJob.Row;
            if (liveArea && autoRotation.PendingAreaMode is not null)
                ImGui.TextDisabled("群體功能待套用；預覽仍依目前生效設定。");
            rangedPreview.Refresh(liveArea ? autoRotation.AreaMode : configuration.AreaFor(liveJob.Row));
            ImGui.TextWrapped(rangedPreview.Gauge);
            ImGui.BulletText($"公共冷卻（GCD）：{rangedPreview.Gcd}");
            ImGui.BulletText($"插技（oGCD）：{rangedPreview.OffGcd}");
            ImGui.TextWrapped("建議預覽不會施放技能；可從下方手動啟動循環。");
            ImGui.Separator();
        }

        ImGui.TextUnformatted($"{UiZhTw.Label(liveJob.Code)}自動循環");
        if (liveJob.Role == "Tank")
        {
            var autoDefense = configuration.AutoTankDefenseJobs?.Contains(liveJob.Row) == true;
            ImGui.TextWrapped(autoDefense
                ? "本人自動減傷：已開啟。循環運作且現有安全條件成立時，嘗試本人死刑、日常承傷與團傷減傷。"
                : "本人自動減傷：關閉。可在本職戰技懸浮窗啟用。");
            var autoReprisal = configuration.AutoReprisalFor(liveJob.Row);
            ImGui.TextWrapped(autoReprisal
                ? "自動雪仇：已開啟。已確認範圍團傷讀條且施放者在範圍內時才嘗試。"
                : "自動雪仇：關閉。");
            if ((autoDefense || autoReprisal) && !autoRotation.IsEnabled)
                ImGui.TextDisabled("攻擊循環目前關閉；自動減傷與自動雪仇等待循環啟動。");
            ImGui.TextWrapped("不代替隊友施放單體減傷；不自動挑釁。移動由 BossMod Reborn 獨立控制。");
        }
        if (liveJob.Row is 23 or 38)
            ImGui.TextWrapped("遠敏輸出循環預覽；不指定舞伴、不移動、不切換目標。");
        if (liveJob.Role == "Melee")
            ImGui.TextWrapped("近戰輸出循環預覽；不走位、不放位移技能、不自動換目標。");
        if (liveJob.Role == "Caster")
            ImGui.TextWrapped("法系輸出循環預覽；移動時不強行讀條，不會用位移技能。");
        if (liveJob.Role == "Healer")
            ImGui.TextWrapped("治療循環預覽；優先照顧範圍內的低血量隊員，不自動復活、選卡或拉人。群體設定只影響輸出。");
        ImGui.TextDisabled("國際服實戰與時序仍待驗收。");
        ImGui.Separator();
        var client = Plugin.ClientState;
        ImGui.TextUnformatted($"遊戲連線： {(client.IsLoggedIn ? "已連線" : "未登入")}");
        if (client.IsLoggedIn)
        {
            ImGui.BulletText($"區域： {client.TerritoryType}");
            ImGui.BulletText($"PvP：{UiZhTw.YesNo(client.IsPvP)}");
            var player = Plugin.ObjectTable.LocalPlayer;
            if (player is not null)
            {
                ImGui.BulletText($"職業代碼： {player.ClassJob.RowId}");
                ImGui.BulletText($"等級： {player.Level}");
                ImGui.BulletText($"戰鬥中： {UiZhTw.YesNo(Plugin.Condition[ConditionFlag.InCombat])}");
                ImGui.BulletText($"已選取目標： {UiZhTw.YesNo(Plugin.TargetManager.Target is not null)}");
                if (!client.IsPvP && player.ClassJob.RowId == 31)
                {
                    var gauge = Plugin.JobGauges.Get<MCHGauge>();
                    var liveHeat = gauge.Heat;
                    var liveBattery = gauge.Battery;
                    var overheatMs = gauge.OverheatTimeRemaining;
                    var summonMs = gauge.SummonTimeRemaining;
                    if (liveHeat > 100 || liveBattery > 100)
                    {
                        ImGui.TextUnformatted("機工士量譜讀值超出預期範圍。");
                    }
                    else
                    {
                        XaiverWindowSurface.ResourceBar(liveHeat / 100f, $"熱量 {liveHeat} / 100");
                        XaiverWindowSurface.ResourceBar(liveBattery / 100f, $"電量 {liveBattery} / 100");
                        ImGui.BulletText($"過熱中： {UiZhTw.YesNo(gauge.IsOverheated)}");
                        ImGui.BulletText($"過熱剩餘： {System.Math.Max(0, (int)overheatMs) / 1000.0:F1}s");
                        ImGui.BulletText($"砲塔／女王已部署： {UiZhTw.YesNo(gauge.IsRobotActive)}");
                        ImGui.BulletText($"召喚剩餘： {System.Math.Max(0, (int)summonMs) / 1000.0:F1}s");
                        ImGui.TextUnformatted("即時機工士資源建議");
                        if (liveHeat == 100)
                            ImGui.TextWrapped("熱量已滿，繼續累積可能溢出。");
                        if (liveBattery == 100)
                            ImGui.TextWrapped("電量已滿，繼續累積可能溢出。");
                        if (Plugin.Condition[ConditionFlag.InCombat] &&
                            Plugin.TargetManager.Target is IBattleNpc { IsTargetable: true, CurrentHp: > 0 })
                        {
                            var heatAdvice = XaiverMachinistGaugeAdvice.ForHeat(player.Level, liveHeat, gauge.IsOverheated);
                            var batteryAdvice = XaiverMachinistGaugeAdvice.ForBattery(player.Level, liveBattery, gauge.IsRobotActive);
                            if (heatAdvice is not null) ImGui.TextWrapped(UiZhTw.Label(heatAdvice));
                            if (batteryAdvice is not null) ImGui.TextWrapped(UiZhTw.Label(batteryAdvice));
                            if (heatAdvice is null && batteryAdvice is null)
                                ImGui.TextUnformatted("目前沒有資源建議。");
                            ImGui.TextWrapped("建議只根據量譜。施放前請確認目標、距離及快捷列技能狀態。");
                        }
                        else
                        {
                            ImGui.TextWrapped("進入 PvE 戰鬥並選取存活且可鎖定的目標，才會顯示量譜建議。");
                        }
                        if (ImGui.Button("把目前量譜複製到離線模擬"))
                        {
                            heat = liveHeat;
                            battery = liveBattery;
                            overheat = gauge.IsOverheated;
                            preview = null;
                        }
                        ImGui.TextWrapped("只複製量譜，不會複製技能冷卻狀態或執行技能。");
                    }
                }
            }
            else
            {
                ImGui.TextUnformatted("目前無法取得玩家角色。");
            }
        }

    }

    internal void OpenPluginOptions()
    {
        filter = "";
        Navigate(PluginOptionsPage);
        IsOpen = true;
        BringToFront();
    }

    internal void OpenQueue()
    {
        filter = "";
        Navigate(QueuePage);
        IsOpen = true;
    }

    internal void OpenJobs()
    {
        filter = "";
        jobDefaults.FollowOnNextView();
        page = JobWorkspacePage;
        IsOpen = true;
    }

    internal void OpenBurstMedicineSettings()
    {
        // The same right-click closes this settings pane; it never changes
        // the per-job medicine enablement or closes a different active page.
        if (IsOpen && page == JobWorkspacePage && (burstMedicineTabVisible || focusBurstMedicineTab))
        {
            focusBurstMedicineTab = false;
            burstMedicineTabVisible = false;
            IsOpen = false;
            return;
        }
        OpenJobs();
        FollowCurrentBurstMedicineJob?.Invoke();
        focusSolverTab = false;
        focusBurstMedicineTab = true;
        BringToFront();
    }

    private void DrawJobWorkspace()
    {
        jobDefaults.FollowCurrentJob();
        jobDefaults.DrawPicker(configuration);
        if (jobDefaults.IsLimitedJobPreview)
        {
            jobDefaults.DrawLimitedJobPreview();
            // The medicine page is shared; this never enables a limited job's runtime options.
            if (ImGui.BeginTabBar("XaiverJobWorkspace", ImGuiTabBarFlags.FittingPolicyScroll))
            {
                try
                {
                    DrawJobTab("職業配置", () => ImGui.TextDisabled("限定職業只提供預覽。"));
                    DrawBurstMedicineTab();
                }
                finally { ImGui.EndTabBar(); }
            }
            return;
        }
        var job = jobDefaults.SelectedJob;
        if (labJob != job)
        {
            labJob = job;
            roleResource = -1;
        }
        var entry = XaiverRoleLab.Find(job);
        ImGui.TextUnformatted($"{UiZhTw.Label(entry.Code)}（{entry.Code}）");
        ImGui.Separator();
        if (!ImGui.BeginTabBar("XaiverJobWorkspace", ImGuiTabBarFlags.FittingPolicyScroll)) return;
        try
        {
            DrawJobTab("職業配置", () => jobDefaults.DrawPreset(configuration, autoRotation, ToggleJobCombatOptions, DrawDirectCycleControls));
            DrawBurstMedicineTab();
            DrawJobTab("起手", () => jobOpeners.Draw(job));
            DrawJobTab("教學模式", DrawTeachingSettings);
            DrawJobTab("GCD 提前送技", () => DrawGcdQueueSettings?.Invoke());
            DrawJobTab("技能開關", () => skillPanel.Draw(configuration, job, quickToggle: true));
            DrawJobTab("職業狀態", () => DrawSelectedJobStatus(job));
            DrawJobTab("戰鬥紀錄", combatRecord.Draw);
            if (DrawJobTab(SolverTab, () => DrawRotationSolver(job), focusSolverTab))
                focusSolverTab = false;
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawBurstMedicineTab()
    {
        burstMedicineTabVisible = DrawJobTab("爆發藥", () => DrawBurstMedicineSettings?.Invoke(), focusBurstMedicineTab);
        if (burstMedicineTabVisible)
            focusBurstMedicineTab = false;
    }

    private static readonly string[] TeachingEffectLabels = ["玻璃光邊", "霓虹描邊", "柔和呼吸", "流光幻彩", "琥珀金邊"];

    private void DrawTeachingSettings()
    {
        var enabled = configuration.TeachingHotbarEnabled;
        if (ImGui.Checkbox("教學模式：提示下一招", ref enabled))
        {
            configuration.TeachingHotbarEnabled = enabled;
            Plugin.TeachingSuggestion.Clear();
            Plugin.TeachingPending.Clear();
            configuration.Save();
        }
        ImGui.TextWrapped("在 PvE 選取敵人後，可以提示下一招。下方兩個開關只決定怎麼顯示，不影響循環是否代按。");

        var companion=configuration.VisualCompanionEnabled;
        if(ImGui.Checkbox("戰鬥提示特效（獨立原版相容元件）",ref companion))
        {configuration.VisualCompanionEnabled=companion;configuration.Save();}
        if(companion)
        {
            var debuffs=configuration.VisualCompanionDebuffs;
            var timeline=configuration.VisualCompanionTimeline;
            var countdown=configuration.VisualCompanionCountdown;
            var changed=ImGui.Checkbox("真實負面狀態",ref debuffs);
            changed|=ImGui.Checkbox("時間軸提示（非真實狀態）",ref timeline);
            changed|=ImGui.Checkbox("原生開戰倒數特效",ref countdown);
            if(changed){configuration.VisualCompanionDebuffs=debuffs;configuration.VisualCompanionTimeline=timeline;
                configuration.VisualCompanionCountdown=countdown;configuration.Save();}
            ImGui.TextWrapped("需選裝獨立 AGPL 相容元件。若啟用原色帶，請避免重複顯示；不影響循環或送技。");
        }
        var outline = configuration.TeachingOutlineEnabled;
        if (ImGui.Checkbox("基本高亮框##XaiverTeachingOutline", ref outline))
        {
            configuration.TeachingOutlineEnabled = outline;
            configuration.Save();
        }
        ImGui.SameLine();
        var effects = configuration.TeachingEffectsEnabled;
        if (ImGui.Checkbox($"高亮特效：{(effects ? "開" : "關")}###XaiverTeachingEffects", ref effects))
        {
            configuration.TeachingEffectsEnabled = effects;
            configuration.Save();
        }
        var effect = (int)XaiverHotbarTeachingPolicy.NormalizeEffect(configuration.TeachingEffect);
        if (ImGui.Combo("特效模式##XaiverTeaching", ref effect, TeachingEffectLabels, TeachingEffectLabels.Length))
        {
            configuration.TeachingEffect = XaiverHotbarTeachingPolicy.NormalizeEffect((XaiverTeachingEffect)effect);
            configuration.Save();
        }
        XaiverTeachingHotbars.DrawEffectPreview(configuration.TeachingHighlightColor,
            configuration.TeachingHighlightThickness, outline, effects, (XaiverTeachingEffect)effect);
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextUnformatted("即時預覽｜不需進戰或選敵");
        ImGui.TextWrapped(effects ? $"正在預覽：{TeachingEffectLabels[effect]}\n玻璃為固定光邊；其餘為角框追光、呼吸光暈、彩色流光或金屬反射。" :
            "高亮特效目前關閉；請開啟「高亮特效」才會顯示所選模式。基本高亮框可獨立開關。");
        ImGui.EndGroup();

        var color = ImGui.ColorConvertU32ToFloat4(XaiverHotbarTeachingPolicy.SafeColor(configuration.TeachingHighlightColor));
        if (ImGui.ColorEdit4("高亮顏色##XaiverTeaching", ref color, ImGuiColorEditFlags.AlphaBar))
        {
            configuration.TeachingHighlightColor = XaiverHotbarTeachingPolicy.SafeColor(ImGui.ColorConvertFloat4ToU32(color));
            configuration.Save();
        }
        var thickness = XaiverHotbarTeachingPolicy.NormalizeBorderMultiplier(configuration.TeachingHighlightThickness);
        if (ImGui.SliderFloat("高亮厚度##XaiverTeaching", ref thickness,
                XaiverHotbarTeachingPolicy.MinimumBorderMultiplier, XaiverHotbarTeachingPolicy.MaximumBorderMultiplier, "%.1f 倍"))
            configuration.TeachingHighlightThickness = thickness;
        if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();

        if (ImGui.SmallButton("還原高亮顏色"))
        {
            configuration.TeachingHighlightColor = XaiverHotbarTeachingPolicy.DefaultColor;
            configuration.Save();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("還原高亮厚度"))
        {
            configuration.TeachingHighlightThickness = XaiverHotbarTeachingPolicy.DefaultBorderMultiplier;
            configuration.Save();
        }
    }

    private static bool DrawJobTab(string label, System.Action draw, bool focus = false)
    {
        if (!ImGui.BeginTabItem(label, focus ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            return false;
        try { draw(); }
        finally { ImGui.EndTabItem(); }
        return true;
    }

    private void DrawSelectedJobStatus(uint job)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job)
        {
            ImGui.TextWrapped("切換至所選職業後，這裡才會顯示其即時資料。可在「職業循環求解器」先檢視離線模擬。");
            return;
        }
        ControlWidgets.Header(autoRotation);
        DrawCombat();
    }

    private void DrawRotationSolver(uint job)
    {
        ImGui.TextWrapped("使用上方選取的職業。PvE 與 PvP 使用各自的離線規則；技能參考只讀取資料，不向遊戲送出操作。");
        if (ImGui.RadioButton("PvE 循環", solverSection == SolverSection.Pve))
            solverSection = SolverSection.Pve;
        ImGui.SameLine();
        if (ImGui.RadioButton("PvP 情境演練", solverSection == SolverSection.PvpPractice))
            solverSection = SolverSection.PvpPractice;
        ImGui.SameLine();
        if (ImGui.RadioButton("PvP 職業參考", solverSection == SolverSection.PvpReference))
            solverSection = SolverSection.PvpReference;
        ImGui.Separator();
        switch (solverSection)
        {
            case SolverSection.PvpPractice: pvpPractice.Draw(job); break;
            case SolverSection.PvpReference: pvpPanel.Draw(job); break;
            default: DrawJobLab(job); break;
        }
    }

    private void DrawJobLab(uint selectedJob)
    {
        var job = XaiverRoleLab.Find(selectedJob);
        var backend = XaiverPracticeRouting.Resolve(job.Row, XaiverPracticeRules.Pve);
        if (backend == XaiverPracticeBackend.PveMachinistFixture)
        {
            DrawMachinistSimulation();
            return;
        }
        if (backend != XaiverPracticeBackend.PveRoleFixture)
        {
            ImGui.TextWrapped("切換至該職業後，在「總覽」或「小型控制」手動啟動循環。");
            return;
        }

        ImGui.TextWrapped("以下量譜、技能狀態與隊伍血量均為離線模擬，不會向遊戲送出任何操作。能力技的建議列在插技（oGCD），不佔公共冷卻。");
        ImGui.Checkbox("戰鬥中", ref roleCombat);
        ImGui.SameLine();
        ImGui.Checkbox("敵方目標", ref roleTarget);
        ImGui.SameLine();
        ImGui.Checkbox("群體（AoE）", ref roleArea);
        ImGui.Checkbox("爆發窗口", ref roleBurst);
        ImGui.SameLine();
        ImGui.Checkbox("公共冷卻已就緒", ref roleGcd);
        ImGui.SameLine();
        ImGui.Checkbox("可插技（能力技）", ref roleWeave);
        ImGui.Checkbox("使用範例技能就緒狀態", ref roleReady);
        if (job.Role == "Healer")
            ImGui.Checkbox("有一名隊員需要治療", ref roleNeedsHealing);
        ImGui.InputInt("資源值（-1 為預設）", ref roleResource);
        try
        {
            var plan = XaiverPracticeRouting.EvaluatePve(selectedJob, XaiverPracticeRules.Pve,
                new(roleCombat, roleTarget, roleArea, roleBurst, roleGcd, roleWeave, roleReady,
                    roleNeedsHealing, roleResource));
            ImGui.TextWrapped(plan.Scenario);
            ImGui.BulletText($"公共冷卻（GCD）：{UiZhTw.Label(plan.Gcd)}");
            ImGui.BulletText($"{AbilityWeaveLabel}：{UiZhTw.Label(plan.OffGcd)}");
        }
        catch (System.ArgumentOutOfRangeException)
        {
            ImGui.TextWrapped("資源值超出此職業情境的範圍，請輸入有效值或使用 -1。");
        }
    }

    internal Func<string>? TeachingTiming { get; set; }

    private void DrawMachinistSimulation()
    {
        ImGui.TextUnformatted("機工士模擬");
        ImGui.TextWrapped("僅使用模擬輸入。不在清單中的技能預設未就緒，連擊、超荷及后型自走人偶除外。不會代為施放技能。");
        ImGui.SliderInt("目標數", ref targets, 1, 20);
        ImGui.SliderInt("熱量", ref heat, 0, 100);
        ImGui.SliderInt("電量", ref battery, 0, 100);
        ImGui.SliderInt("可插技數（能力技）", ref slots, 0, 2);
        ImGui.Checkbox("已過熱", ref overheat);
        ImGui.Checkbox("爆發窗口", ref burst);
        ImGui.Checkbox("鑽頭已就緒", ref drill);
        ImGui.Checkbox("野火已就緒", ref wildfire);
        ImGui.Checkbox("整備已就緒", ref reassemble);
        if (ImGui.Button("執行離線模擬"))
        {
            preview = rotation.Evaluate(new XaiverMachinistState(
                InCombat: true, HasTarget: true, TargetCount: targets,
                GcdReady: true, Heat: heat, Battery: battery,
                OverheatActive: overheat, SingleTargetOverheatActionReady: overheat,
                AreaOverheatActionReady: overheat, WildfireReady: wildfire,
                BurstWindowActive: burst, HyperchargeReady: !overheat,
                AutomatonQueenReady: true, ReassembleReady: reassemble,
                DrillReady: drill, AirAnchorReady: false, ChainsawReady: false,
                ExcavatorReady: false, FullMetalFieldReady: false, ComboAvailable: true,
                SingleTargetChargeActionReady: false, AreaChargeActionReady: false,
                BarrelStabilizerReady: false, AvailableOgcdSlots: slots));
        }
        if (preview is not null)
        {
            ImGui.TextWrapped($"上次評估： {(preview.UseAoE ? "群體（AoE）" : "單體")}");
            ImGui.TextWrapped($"循環： {preview.Rotation} ({preview.Job})");
            ImGui.TextWrapped($"整備目標： {UiZhTw.Label(preview.PreparedTool.ToString())}");
            foreach (var decision in preview.Decisions)
            {
                var lane = decision.Lane.ToString();
                ImGui.TextWrapped($"{(lane == "OffGcd" ? AbilityWeaveLabel : UiZhTw.Label(lane))}：{UiZhTw.Label(decision.Intent.ToString())}｜{UiZhTw.Label(decision.Reason)}");
            }
        }

        ImGui.Spacing();
    }
}
