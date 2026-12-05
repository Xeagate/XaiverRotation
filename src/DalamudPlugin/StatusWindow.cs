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

internal sealed class StatusWindow : Window
{
    private readonly Configuration configuration;
    private readonly CombatAutoRotation autoRotation;
    private readonly XaiverAppearance appearance;
    private readonly XaiverGameStatusPanel gameStatus;
    private readonly XaiverJobDefaultsPanel jobDefaults = new();
    private readonly XaiverSkillPanel skillPanel = new();
    private readonly XaiverPvpPanel pvpPanel = new();
    private readonly XaiverPvpPracticePanel pvpPractice = new();
    private const int JobWorkspacePage = 1;
    private const int RotationSolverPage = 8;
    private const int PluginOptionsPage = 9;
    private enum SolverSection { Pve, PvpPractice, PvpReference }
    private SolverSection solverSection;
    private readonly RangedLivePreview rangedPreview = new();
    private uint labJob = 21;
    private bool roleCombat = true, roleTarget = true, roleArea, roleBurst = true;
    private bool roleGcd = true, roleWeave = true, roleReady = true, roleNeedsHealing = true;
    private int roleResource = -1;

    internal System.Action? ToggleControl { get; set; }
    internal System.Action? OpenSettings { get; set; }
    internal System.Action? ToggleSettings { get; set; }
    internal System.Action? OpenAppearanceSettings { get; set; }
    internal System.Action? OpenJobCombatOptions { get; set; }
    internal System.Action? ToggleJobCombatOptions { get; set; }
    internal System.Func<bool>? JobCombatOptionsVisible { get; set; }
    internal System.Action? ToggleHud { get; set; }
    internal System.Action? ToggleFloating { get; set; }
    private int page;
    private string filter = "";
    private static readonly (string Name, string Keywords)[] Pages =
    [
        ("總覽", "主頁 戰鬥 目前職業 公共冷卻 gcd 版本"),
        ("職業與循環", "技能循環 職業實驗室 預設 配置 近戰 遠敏 法系 坦克 治療 機工士 熱量 電量 野火 過熱 模擬"),
        ("技能", "最近技能 記錄 公共冷卻 gcd HUD"),
        ("自動與目標", "目標 啟停 單體 群怪 判定 佇列 aoe 小型控制 巨集 toggle"),
        ("主題外觀", "介面 字型 配色 顯示 液態玻璃"),
        ("診斷", "進階資料 連線 回歸 ACR"),
        ("快捷列巨集", "熱鍵 快捷鍵 指令 複製 toggle"),
        ("遊戲狀態", "角色 區域 卡片 小隊 目標 血量"),
        ("職業循環求解器", "PvE PvP 競技 職業參考 技能 唯讀 情境 演練 離線 模擬 PVE_AI"),
        ("插件選項", "設定 系統 停止 恢復 團滅 伺服器資訊列 通用 自動選敵 真北 佇列 巨集 外觀 視窗 HUD 提示"),
    ];
    private bool copiedShortcut;
    private readonly IXaiverSemanticRotation rotation = new XaiverMachinistSemanticRotation();
    private int diagnosticFeathers = 2;
    private bool diagnosticDancing;
    private int diagnosticResource = 50;
    private int diagnosticHealth = 75;
    private int diagnosticMp = 3000;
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

    public StatusWindow(Configuration configuration, CombatAutoRotation autoRotation, XaiverAppearance appearance) : base("XaiverRotation###XaiverRotation — Read-only Preview")
    {
        this.configuration = configuration;
        this.autoRotation = autoRotation;
        this.appearance = appearance;
        gameStatus = new XaiverGameStatusPanel(appearance);
        Flags |= ImGuiWindowFlags.NoBackground;
        Size = new Vector2(850, 560);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(610, 390), MaximumSize = new Vector2(1800, 1200) };
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(9, 7) *
            XaiverPresentationOptions.Spacing(configuration.UiSpacingScale, configuration.UiCompactLayout));
        try
        {
            var navWidth = MathF.Max(148, ImGui.CalcTextSize(Pages[JobWorkspacePage].Name).X + 64f);
            var showNavigation = XaiverWindowSurface.BeginRegion("XaiverNavigation", new Vector2(navWidth, 0), false,
                0.55f, appearance.Look.SecondaryBackground.WithAlpha(1f).ToAbgr());
            if (showNavigation)
            {
                DrawBrandCard();
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputTextWithHint("##XaiverSettingSearch", "搜尋設定", ref filter, 72) &&
                    !string.IsNullOrWhiteSpace(filter))
                {
                    for (var i = 0; i < Pages.Length; i++)
                        if (Matches(i)) { page = i; break; }
                }
                ImGui.Separator();
                for (var i = 0; i < Pages.Length; i++)
                    if (Matches(i)) Nav(i, Pages[i].Name);
                if (!string.IsNullOrWhiteSpace(filter) && !Enumerable.Range(0, Pages.Length).Any(Matches))
                    ImGui.TextDisabled("找不到相符分頁。");
                ImGui.Separator();
                if (ImGui.Button("小型控制", new Vector2(-1, 0))) ToggleControl?.Invoke();
                if (ImGui.Button("懸浮窗", new Vector2(-1, 0))) ToggleFloating?.Invoke();
                if (ImGui.Button("戰技懸浮窗###XaiverSidebarJobCombatOptions", new Vector2(-1, 0)))
                    ToggleJobCombatOptions?.Invoke();
                if (ImGui.IsItemHovered())
                {
                    ImGui.BeginTooltip();
                    ImGui.TextUnformatted(JobCombatOptionsVisible?.Invoke() == true ? "點擊關閉" : "點擊開啟");
                    ImGui.EndTooltip();
                }
                if (ImGui.Button("技能 HUD", new Vector2(-1, 0))) ToggleHud?.Invoke();
                if (ImGui.Button("插件設定", new Vector2(-1, 0))) ToggleSettings?.Invoke();
                DrawSidebarFooter();
            }
            ImGui.EndChild();
            ImGui.SameLine();
            if (XaiverWindowSurface.BeginRegion("XaiverPage", new Vector2(0, 0), false, 0.34f))
            {
                ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(appearance.Look.Accent.ToAbgr()), Pages[page].Name);
                ImGui.Separator();
                switch (page)
                {
                    case JobWorkspacePage: DrawJobWorkspace(); break;
                    case 2: DrawActions(); break;
                    case 3: DrawTargetRules(); break;
                    case 4: DrawAppearance(); break;
                    case 5: DrawDiagnostics(); break;
                    case 6: DrawShortcuts(); break;
                    case 7: gameStatus.Draw(); break;
                    case RotationSolverPage: DrawRotationSolver(); break;
                    case PluginOptionsPage: DrawPluginOptions(); break;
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
            if (Plugin.Textures.GetFromManifestResource(typeof(Plugin).Assembly, Plugin.BrandArtworkResource).TryGetWrap(out var icon, out _))
                ImGui.Image(icon.Handle, new Vector2(artSize));
            else
                ImGui.Dummy(new Vector2(artSize));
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
        page = 6;
        filter = "";
        copiedShortcut = false;
        IsOpen = true;
    }

    private void DrawShortcuts()
    {
        ImGui.TextUnformatted("直接控制循環");
        ControlWidgets.Header(autoRotation);
        if (ImGui.BeginTable("##DirectMacroControls", 2, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                ImGui.TableNextColumn();
                ImGui.BeginDisabled(autoRotation.IsEnabled);
                if (XaiverWindowSurface.ControlButton("啟動循環##DirectStart", primary: true))
                    autoRotation.Start(configuration.AreaFor(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0));
                ImGui.EndDisabled();
                ImGui.TableNextColumn();
                ImGui.BeginDisabled(!autoRotation.IsEnabled);
                if (XaiverWindowSurface.ControlButton("停止循環##DirectStop"))
                    autoRotation.Stop();
                ImGui.EndDisabled();
            }
            finally { ImGui.EndTable(); }
        }
        var reason = CombatAutoRotation.StartBlockedReason();
        ImGui.TextWrapped(autoRotation.IsEnabled ? autoRotation.Status :
            reason ?? "環境條件已通過，等待手動啟動。");
        if (!autoRotation.IsEnabled && autoRotation.Status != "關閉" && autoRotation.Status != reason)
            ImGui.TextWrapped($"上次執行結果：{autoRotation.Status}");
        ImGui.Separator();
        ImGui.TextUnformatted("複製巨集");
        ImGui.TextWrapped("下方按鈕只複製指令。貼到遊戲的使用者巨集後，就能拖到快捷列。");
        if (ImGui.BeginTable("XaiverCommands", 3, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawShortcut("複製啟停指令", "/xaiver toggle");
                DrawShortcut("複製啟動指令", "/xaiver start");
                DrawShortcut("複製停止指令", "/xaiver stop");
                DrawShortcut("小型控制", "/xaiver control");
                DrawShortcut("技能 HUD", "/xaiver hud");
                DrawShortcut("設定視窗", "/xaiver settings");
            }
            finally { ImGui.EndTable(); }
        }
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

    private bool Matches(int index)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        var term = filter.Trim();
        return Pages[index].Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               Pages[index].Keywords.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private void Nav(int index, string label)
    {
        var height = MathF.Max(26f, ImGui.GetTextLineHeight() + 6f);
        if (ImGui.Selectable(label, page == index, ImGuiSelectableFlags.None, new Vector2(0, height)))
            page = index;
        if (index == JobWorkspacePage)
            DrawCurrentJobBadge();
    }

    private void DrawCurrentJobBadge()
    {
        var row = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (row == 0) return;
        var job = XaiverRoleLab.Find(row);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        const float iconSize = 22f;
        var endX = max.X - 5;
        var top = (min.Y + max.Y - iconSize) / 2;
        var iconMin = new Vector2(endX - iconSize, top);
        var draw = ImGui.GetWindowDrawList();
        // Draw separately so the entire row, including the icon, stays clickable.
        if (Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(62100 + row), out var texture) &&
            texture.TryGetWrap(out var icon, out _))
            draw.AddImage(icon.Handle, iconMin, iconMin + new Vector2(iconSize), Vector2.Zero, Vector2.One, 0xFFFFFFFFu);
        else if (job.Code is not null)
        {
            var textSize = ImGui.CalcTextSize(job.Code);
            draw.AddText(new Vector2(endX - textSize.X, (min.Y + max.Y - textSize.Y) / 2),
                appearance.Look.SecondaryLabel.ToAbgr(), job.Code);
        }
        var mouse = ImGui.GetMousePos();
        if (ImGui.IsItemHovered() && mouse.X >= iconMin.X && mouse.X <= endX)
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(job.Code is null ? "目前職業" : UiZhTw.Label(job.Code));
            ImGui.EndTooltip();
        }
    }

    private void DrawOverview()
    {
        if (XaiverWindowSurface.BeginRegion("XaiverHint", new Vector2(0, 46), true,
            0.48f, appearance.Look.SecondaryBackground.WithAlpha(1f).ToAbgr()))
        {
            ImGui.TextWrapped("用左側搜尋跳到設定。切換職業後，在總覽選好敵方目標再啟動。");
        }
        ImGui.EndChild();

        if (ImGui.CollapsingHeader("戰鬥狀態與啟停", ImGuiTreeNodeFlags.DefaultOpen))
        {
        ControlWidgets.Header(autoRotation);
        ControlWidgets.GcdBar();
        ImGui.Spacing();

        if (ImGui.BeginTable("XaiverDashboard", 2, ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingStretchSame))
        {
            ImGui.TableNextColumn();
            ImGui.TextUnformatted("循環控制");
            ControlWidgets.DrawMode(autoRotation, configuration);
            ImGui.TextWrapped(autoRotation.Status);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted("技能紀錄");
            ControlWidgets.DrawTrace(compact: false);
            ImGui.EndTable();
        }
        }
        if (ImGui.CollapsingHeader("職業狀態與量譜"))
            DrawCombat();
        if (ImGui.Button("查看快捷列巨集")) OpenShortcuts();
        if (ImGui.CollapsingHeader("版本與相容性"))
            ImGui.TextWrapped("Dalamud API 15・預覽版。GitHub 建置通過不等於遊戲內驗收。");
    }

    private void DrawActions()
    {
        ControlWidgets.GcdBar();
        if (ImGui.Button("顯示／隱藏技能 HUD")) ToggleHud?.Invoke();
        ImGui.Separator();
        skillPanel.Draw(configuration, autoRotation);
        if (ImGui.CollapsingHeader("最近送出的技能")) ControlWidgets.DrawTrace(compact: false);
    }

    private void DrawAppearance()
    {
        ImGui.TextUnformatted("Xaiver 液態玻璃主題");
        ImGui.TextWrapped("主視窗、小型控制和技能 HUD 共用相同配色。");
        if (ImGui.Button("開啟主題外觀設定")) OpenAppearanceSettings?.Invoke();
        if (ImGui.Button("切換技能 HUD")) ToggleHud?.Invoke();
    }

    private void DrawTargetRules()
    {
        if (!ImGui.BeginTabBar("XaiverAutoTabs")) return;
        try
        {
            if (ImGui.BeginTabItem("控制"))
            {
                try { DrawTargetControls(); }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("判定"))
            {
                try { XaiverDecisionPanel.Draw(autoRotation); }
                finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawTargetControls()
    {
        ImGui.TextUnformatted("目標與啟停");
        ControlWidgets.Header(autoRotation);
        ControlWidgets.DrawMode(autoRotation, configuration);
        ImGui.Spacing();
        ImGui.BulletText("先選好敵方目標，再手動啟動。");
        ImGui.BulletText("職業、目標、區域或戰鬥狀態改變時停止。");
        ImGui.BulletText("群體模式由你手動選擇，不會自動換目標。");
        ImGui.BulletText("技能 HUD 單獨開啟不會啟動或維持循環。");
        ImGui.TextWrapped("快捷列巨集：/xaiver start、/xaiver stop、/xaiver toggle。");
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
            if (ImGui.Checkbox("群體技能建議（AoE）", ref rangedPreviewArea))
                autoRotation.TrySetAreaPreference(configuration, liveJob.Row, rangedPreviewArea);
            ImGui.EndDisabled();
            var liveArea = autoRotation.IsEnabled && autoRotation.ActiveJob == liveJob.Row;
            if (liveArea && autoRotation.PendingAreaMode is not null)
                ImGui.TextDisabled("群體設定待套用；預覽仍依目前生效模式。");
            rangedPreview.Refresh(liveArea ? autoRotation.AreaMode : configuration.AreaFor(liveJob.Row));
            ImGui.TextWrapped(rangedPreview.Gauge);
            ImGui.BulletText($"公共冷卻（GCD）：{rangedPreview.Gcd}");
            ImGui.BulletText($"插技（oGCD）：{rangedPreview.OffGcd}");
            ImGui.TextWrapped("建議預覽不會施放技能；可從下方手動啟動循環。");
            ImGui.Separator();
        }

        ImGui.TextUnformatted($"{UiZhTw.Label(liveJob.Code)}自動循環");
        if (liveJob.Role == "Tank")
            ImGui.TextWrapped("坦克輸出循環預覽；不代為挑釁、開減傷或移動。");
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

    internal void OpenJobs()
    {
        filter = "";
        page = JobWorkspacePage;
        IsOpen = true;
    }

    private void DrawPluginOptions()
    {
        ImGui.TextWrapped("插件設定是所有職業的預設；可到職業選項覆寫自動選敵與近戰身位設定。");
        if (ImGui.Button("開啟插件設定")) OpenSettings?.Invoke();
        if (ImGui.Button("開啟職業選項")) OpenJobs();
        ImGui.Separator();
        ImGui.BulletText("通用：手動技能巨集排隊");
        ImGui.BulletText("系統：副本停止、團滅重試、伺服器資訊列");
        ImGui.BulletText("自動與目標：預設選敵、練習模式、真北");
        ImGui.BulletText("顯示：主題外觀與懸浮窗");
        ImGui.BulletText("視窗與提示：小型控制的冷卻、技能紀錄與按下動畫");
        ImGui.BulletText("快捷指令：快速開啟視窗與啟停方式");
    }

    private void DrawJobWorkspace()
    {
        jobDefaults.EnsureSelection();
        jobDefaults.DrawPicker(configuration);
        var job = jobDefaults.SelectedJob;
        if (labJob != job)
        {
            labJob = job;
            roleResource = -1;
        }
        var entry = XaiverRoleLab.Find(job);
        ImGui.TextUnformatted($"{UiZhTw.Label(entry.Code)}（{entry.Code}）");
        ImGui.Separator();
        if (!ImGui.BeginTabBar("XaiverJobWorkspace")) return;
        try
        {
            DrawJobTab("職業配置", () => jobDefaults.DrawPreset(configuration, autoRotation, OpenJobCombatOptions));
            DrawJobTab("技能開關", () => skillPanel.Draw(configuration, autoRotation, job));
            DrawJobTab("職業狀態", () => DrawSelectedJobStatus(job));
            DrawJobTab("離線模擬", () => DrawJobLab(pickJob: false));
        }
        finally { ImGui.EndTabBar(); }
    }

    private static void DrawJobTab(string label, System.Action draw)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try { draw(); }
        finally { ImGui.EndTabItem(); }
    }

    private void DrawSelectedJobStatus(uint job)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job)
        {
            ImGui.TextWrapped("切換至所選職業後，這裡才會顯示其即時資料。可使用「離線模擬」先檢視。");
            return;
        }
        ControlWidgets.Header(autoRotation);
        DrawCombat();
    }

    private void DrawRotationSolver()
    {
        ImGui.TextWrapped("PvE 與 PvP 使用各自的離線規則；技能參考只讀取資料，不向遊戲送出操作。");
        if (ImGui.RadioButton("PvE 循環", solverSection == SolverSection.Pve))
            solverSection = SolverSection.Pve;
        ImGui.SameLine();
        if (ImGui.RadioButton("PvP 情境演練", solverSection == SolverSection.PvpPractice))
        {
            if (solverSection == SolverSection.Pve) pvpPractice.SelectJob(labJob);
            solverSection = SolverSection.PvpPractice;
        }
        ImGui.SameLine();
        if (ImGui.RadioButton("PvP 職業參考", solverSection == SolverSection.PvpReference))
            solverSection = SolverSection.PvpReference;
        ImGui.Separator();
        switch (solverSection)
        {
            case SolverSection.PvpPractice: pvpPractice.Draw(); break;
            case SolverSection.PvpReference: pvpPanel.Draw(); break;
            default: DrawJobLab(showPracticeLink: false); break;
        }
    }

    private void DrawJobLab(bool showPracticeLink = true, bool pickJob = true)
    {
        if (pickJob && ImGui.BeginCombo("職業", XaiverRoleLab.Find(labJob).Code))
        {
            foreach (var entry in XaiverRoleLab.Jobs)
            {
                var mode = entry.Capability switch
                {
                    XaiverJobCapability.ManualStart => "可手動啟動",
                    XaiverJobCapability.ReadOnly => "即時唯讀",
                    _ => "僅限離線",
                };
                if (ImGui.Selectable($"{UiZhTw.Label(entry.Code)}（{entry.Code}）・ {UiZhTw.Label(entry.Role)} · {mode}", entry.Row == labJob) && entry.Row != labJob)
                {
                    labJob = entry.Row;
                    roleResource = -1;
                }
            }
            ImGui.EndCombo();
        }

        var job = XaiverRoleLab.Find(labJob);
        if (showPracticeLink && ImGui.Button("開啟職業循環求解器"))
        {
            pvpPractice.SelectJob(labJob);
            solverSection = SolverSection.Pve;
            page = RotationSolverPage;
            return;
        }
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

        ImGui.TextWrapped("以下量譜、技能狀態與隊伍血量均為離線模擬，不會向遊戲送出任何操作。");
        ImGui.Checkbox("戰鬥中", ref roleCombat);
        ImGui.SameLine();
        ImGui.Checkbox("敵方目標", ref roleTarget);
        ImGui.SameLine();
        ImGui.Checkbox("群體（AoE）", ref roleArea);
        ImGui.Checkbox("爆發窗口", ref roleBurst);
        ImGui.SameLine();
        ImGui.Checkbox("公共冷卻已就緒", ref roleGcd);
        ImGui.SameLine();
        ImGui.Checkbox("可插技", ref roleWeave);
        ImGui.Checkbox("使用範例技能就緒狀態", ref roleReady);
        if (job.Role == "Healer")
            ImGui.Checkbox("有一名隊員需要治療", ref roleNeedsHealing);
        ImGui.InputInt("資源值（-1 為預設）", ref roleResource);
        try
        {
            var plan = XaiverPracticeRouting.EvaluatePve(labJob, XaiverPracticeRules.Pve,
                new(roleCombat, roleTarget, roleArea, roleBurst, roleGcd, roleWeave, roleReady,
                    roleNeedsHealing, roleResource));
            ImGui.TextWrapped(plan.Scenario);
            ImGui.BulletText($"公共冷卻（GCD）：{UiZhTw.Label(plan.Gcd)}");
            ImGui.BulletText($"插技（oGCD）：{UiZhTw.Label(plan.OffGcd)}");
        }
        catch (System.ArgumentOutOfRangeException)
        {
            ImGui.TextWrapped("資源值超出此職業情境的範圍，請輸入有效值或使用 -1。");
        }
    }

    private void DrawDiagnostics()
    {
        ImGui.BulletText($"引擎資料介面： {typeof(CombatSnapshot).FullName}");
        ImGui.BulletText($"預設循環提供者： Xaiver 內建循環");

        if (configuration.ShowAdvancedDiagnostics)
        {
            ImGui.BulletText("已連上遊戲狀態；完整戰鬥快照尚未接入");
            ImGui.BulletText($"XaiverRotation 職業目錄： {acrRegistry.Jobs.Count} 個職業");
            ImGui.BulletText($"已註冊決策器： {acrRegistry.RegisteredRotationCount}");
            ImGui.BulletText($"原型設定檔： {acrRegistry.Jobs.Count(job => job.Status == XaiverImplementationStatus.Prototype)}");
            ImGui.BulletText($"可正式使用的設定檔： {acrRegistry.Jobs.Count(job => job.Status == XaiverImplementationStatus.Available)} / {acrRegistry.Jobs.Count}");
            ImGui.BulletText("離線診斷涵蓋 21 職業；各職業即時支援程度請見職業實驗室。");
            ImGui.BulletText("未啟用 ACR 主程式註冊");
            ImGui.BulletText($"循環： {(autoRotation.IsRunning ? "執行中" : autoRotation.IsEnabled ? "等待戰鬥或目標" : "關閉")}");
            ImGui.BulletText("移動指令：已停用");
        }
        else
        {
            ImGui.TextWrapped("進階診斷目前隱藏，可在 XaiverRotation 設定中開啟。");
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("職能診斷（模擬範例）");
        ImGui.SliderInt("範例資源（%）", ref diagnosticResource, 0, 100);
        ImGui.SliderInt("範例血量（%）", ref diagnosticHealth, 0, 100);
        ImGui.SliderInt("範例 MP", ref diagnosticMp, 0, 10000);
        var tank = XaiverTankDiagnostics.Inspect("DRK", diagnosticResource, 100, diagnosticHealth, 0, diagnosticMp, 3000);
        foreach (var note in tank) ImGui.TextWrapped($"坦克： {UiZhTw.Label(note)}");
        var healer = XaiverHealerDiagnostics.Inspect("WHM", new double[] { diagnosticHealth }, 60, diagnosticResource, 100, diagnosticMp, 3000);
        ImGui.TextWrapped($"治療：低血量隊員＝{healer.MembersBelowThreshold}、倒地＝{healer.FallenMembers}、資源已滿＝{UiZhTw.YesNo(healer.ResourceCapped)}");
        var melee = XaiverMeleeDiagnostics.Inspect("SAM", diagnosticResource, 100, 10, 10, 3, 3);
        ImGui.TextWrapped($"近戰：資源已滿＝{UiZhTw.YesNo(melee.ResourceCapped)}");
        var caster = XaiverCasterDiagnostics.Inspect("BLM", diagnosticResource, 100, diagnosticMp, 3000, false, 0, 10);
        ImGui.TextWrapped($"法系：資源已滿＝{UiZhTw.YesNo(caster.ResourceCapped)}、MP 低於保留值＝{UiZhTw.YesNo(caster.MpBelowReserve)}");
        foreach (var note in XaiverRangedDiagnostics.InspectBard(diagnosticResource, 20, 30))
            ImGui.TextWrapped($"吟遊詩人：{UiZhTw.Label(note)}");
        ImGui.SliderInt("舞者範例羽毛數", ref diagnosticFeathers, 0, 4);
        ImGui.Checkbox("範例舞步進行中", ref diagnosticDancing);
        var dancer = XaiverRangedDiagnostics.InspectDancer(diagnosticResource, diagnosticFeathers, diagnosticDancing);
        ImGui.TextWrapped($"舞者：{dancer.Count} 則觀察");
        foreach (var note in dancer)
            ImGui.TextWrapped($"舞者：{UiZhTw.Label(note)}");
        ImGui.TextWrapped("僅為標準化範例，不代表實際職業量譜上限。");
    }

    private void DrawMachinistSimulation()
    {
        ImGui.TextUnformatted("機工士模擬");
        ImGui.TextWrapped("僅使用模擬輸入。不在清單中的技能預設未就緒，連擊、超荷及后型自走人偶除外。不會代為施放技能。");
        ImGui.SliderInt("目標數", ref targets, 1, 20);
        ImGui.SliderInt("熱量", ref heat, 0, 100);
        ImGui.SliderInt("電量", ref battery, 0, 100);
        ImGui.SliderInt("可插技數", ref slots, 0, 2);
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
                ImGui.TextWrapped($"{UiZhTw.Label(decision.Lane.ToString())}：{UiZhTw.Label(decision.Intent.ToString())}｜{UiZhTw.Label(decision.Reason)}");
        }

        ImGui.Spacing();
    }
}
