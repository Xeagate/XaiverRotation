using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class SettingsWindow : Window
{
    private static readonly (uint Rgb, string Label)[] AccentChoices =
    [
        (0, "主題原色"),
        (0xBEA6F4, "薰衣草紫"),
        (0xEFB6C4, "玫瑰粉"),
        (0x9FD5A9, "薄荷綠"),
        (0xA3CBFA, "天際藍"),
    ];
    private readonly Configuration configuration;
    private readonly CombatAutoRotation autoRotation;
    private readonly XaiverAppearance appearance;
    private string optionSearch = "";
    private string? requestedTab;
    private static readonly (string Tab, string Keywords)[] OptionSearch =
    [
        ("通用", "手動 技能 巨集 排隊 佇列 macro /ac"),
        ("系統", "副本 完成 復活 死亡 倒下 團滅 起手 重試 退戰 延時 關閉 伺服器 資訊列 DTR 模式 通知 過場 區域"),
        ("自動與目標", "控制 啟停 單體 群怪 AoE 判定 不出招 診斷 自動 選敵 目標 更新 頻率 毫秒 練習 真北 PvE"),
        ("顯示", "主題 液態玻璃 外觀 色系 配色 透明 懸浮窗外觀 診斷 文字 字型 縮放 間距 緊湊 排版 內距"),
        ("視窗與提示", "視窗開關 小型控制 懸浮窗 戰技懸浮窗 技能 HUD 滑鼠 穿透 鎖定 冷卻 GCD 高度 戰鬥 視窗 下一招 預計目標 時間軸 紀錄 oGCD 能力"),
        ("快捷指令", "快捷鍵 巨集 時間軸 toggle /xaiver jobs"),
    ];

    public SettingsWindow(Configuration configuration, XaiverAppearance appearance, CombatAutoRotation autoRotation)
        : base("XaiverRotation 設定###XaiverSettings")
    {
        this.configuration = configuration;
        this.autoRotation = autoRotation;
        this.appearance = appearance;
        Flags |= ImGuiWindowFlags.NoBackground;
        SelectedLook = ResolveLook();
        Size = new Vector2(470, 440);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(410, 400), MaximumSize = new Vector2(1050, 850) };
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    internal Action? OpenShortcuts { get; set; }
    internal Action? OpenTimeline { get; set; }
    internal Action? OpenJobs { get; set; }
    internal Action<bool>? SetFloating { get; set; }
    internal Func<bool>? FloatingVisible { get; set; }
    internal Action<bool>? ChangeJobCombatOptionsVisible { get; set; }
    internal Func<bool>? JobCombatOptionsVisible { get; set; }
    internal Action<bool>? ChangeHudVisible { get; set; }
    internal Func<bool>? HudVisible { get; set; }
    internal Action<bool>? ChangeControlVisible { get; set; }
    internal Func<bool>? ControlVisible { get; set; }
    internal Action<bool>? ChangeTrainingMode { get; set; }
    internal Action<bool>? ChangeManualMacroQueue { get; set; }
    internal bool ManualMacroQueueUnavailable { get; set; }
    internal XaiverLook SelectedLook { get; private set; }

    internal void OpenAppearance()
    {
        optionSearch = "";
        requestedTab = "顯示";
        IsOpen = true;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        DrawOptionSearch();
        if (!ImGui.BeginTabBar("XaiverSettingsTabs", ImGuiTabBarFlags.FittingPolicyScroll)) return;
        try
        {
            DrawTab("通用", DrawGeneral);
            DrawTab("系統", DrawSystem);
            DrawTab("自動與目標", DrawCombatOptions);
            DrawTab("顯示", DrawDisplay);
            DrawTab("視窗與提示", DrawQuickPanelSettings);
            DrawTab("快捷指令", DrawShortcuts);
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawOptionSearch()
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##PluginOptionSearch", "搜尋插件設定（例：團滅、冷卻、HUD）", ref optionSearch, 80);
        if (string.IsNullOrWhiteSpace(optionSearch)) return;
        var found = false;
        foreach (var (tab, keywords) in OptionSearch)
        {
            if (!XaiverSystemOptions.Matches(optionSearch, tab, keywords)) continue;
            found = true;
            if (ImGui.Selectable($"前往：{tab}"))
            {
                requestedTab = tab;
                optionSearch = "";
                break;
            }
        }
        if (!found) ImGui.TextDisabled("找不到相符的設定分頁。");
        ImGui.Separator();
    }

    private void DrawSystem()
    {
        ImGui.TextUnformatted("戰鬥停止與恢復");
        Toggle("副本完成時停止循環", configuration.StopRotationOnDutyCompleted, v => configuration.StopRotationOnDutyCompleted = v);
        Toggle("倒下後停止，復活時需手動啟動", configuration.StopRotationOnDeath, v => configuration.StopRotationOnDeath = v);
        Toggle("團滅後重新預備已啟用的起手", configuration.RetryOpenerAfterWipe, v => configuration.RetryOpenerAfterWipe = v);
        ImGui.TextWrapped("不勾選倒下停止時，只有確認仍是同一場戰鬥才會續接。團滅重試不會載入新時間軸，也不會重啟沒有授權起手的一般循環。切換區域、職業或進入過場仍會停止。");
        Toggle("退戰後延時關閉循環", configuration.StopAfterCombat, v => configuration.StopAfterCombat = v);
        if (configuration.StopAfterCombat)
        {
            var delay = XaiverPostCombatStop.DelaySeconds(configuration.PostCombatStopDelaySeconds);
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##PostCombatStopSeconds", ref delay,
                XaiverPostCombatStop.MinDelaySeconds, XaiverPostCombatStop.MaxDelaySeconds, "退戰後等待 %d 秒"))
                configuration.PostCombatStopDelaySeconds = delay;
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        }
        ImGui.TextWrapped("只有進入戰鬥後離戰才會開始計時；重新進入戰鬥會取消這一次的倒數。不勾選時保留待命。");
        ImGui.Separator();
        Toggle("在伺服器資訊列顯示 Xaiver 狀態", configuration.ShowStatusOnServerBar, v => configuration.ShowStatusOnServerBar = v);
        ImGui.TextWrapped("在資訊列左鍵點 Xaiver 狀態可啟動或停止循環，等同 /xaiver toggle。PvP 區域不能切換。");
        if (configuration.ShowStatusOnServerBar)
            Toggle("伺服器資訊列使用簡短名稱", configuration.CompactServerBarStatus, v => configuration.CompactServerBarStatus = v);
        Toggle("顯示模式切換提示", configuration.ModeChangeNotifications, v => configuration.ModeChangeNotifications = v);
        ImGui.TextWrapped("只在模式變更時提示一次；不會在每次進退戰時重複提醒。");
    }

    private void Toggle(string label, bool current, Action<bool> saveValue)
    {
        if (!ImGui.Checkbox(label, ref current)) return;
        saveValue(current);
        configuration.Save();
    }

    internal static void DrawBardSongSettings(Configuration configuration)
    {
        ImGui.TextUnformatted("吟遊詩人：各首歌曲預計持續時間");
        ImGui.TextWrapped("設定每首歌唱了幾秒才換下一首，不是歌曲剩餘秒數。只有下一首歌已解鎖、開啟且可插技時才會換歌。");
        var plan = configuration.BardSongDurations;
        var minuet = plan.WanderersMinuet;
        var ballad = plan.MagesBallad;
        var paeon = plan.ArmysPaeon;
        var changed = ImGui.SliderInt("放浪神的小步舞曲（秒）", ref minuet,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        changed |= ImGui.SliderInt("賢者的敘事謠（秒）", ref ballad,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        changed |= ImGui.SliderInt("軍神的讚美歌（秒）", ref paeon,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        if (ImGui.Button("還原預設歌軸"))
        {
            minuet = XaiverBardSongDurations.DefaultMinuet;
            ballad = XaiverBardSongDurations.DefaultBallad;
            paeon = XaiverBardSongDurations.DefaultPaeon;
            changed = true;
        }
        if (changed)
        {
            var normalized = new XaiverBardSongDurations(minuet, ballad, paeon).Normalize();
            configuration.BardMinuetSeconds = normalized.WanderersMinuet;
            configuration.BardBalladSeconds = normalized.MagesBallad;
            configuration.BardPaeonSeconds = normalized.ArmysPaeon;
            configuration.Save();
        }
        ImGui.TextWrapped("預設依序為 43、43、34 秒（共 120 秒）。前兩次換歌稍晚時，預設會在小步舞曲已就緒後略早結束讚美歌。自訂歌軸依設定，不自動縮短。");
    }

    private void DrawGeneral()
    {
        ImGui.TextUnformatted("預設循環提供者");
        ImGui.Separator();
        ImGui.TextUnformatted("Xaiver 內建循環");
        ImGui.TextWrapped("預設使用 XaiverRotation 自行實作的內建循環，不含第三方 ACR 原始碼或程式。");
        ImGui.Separator();
        var macroQueue = configuration.ManualMacroQueue;
        if (ImGui.Checkbox("手動技能巨集排隊（試驗性）", ref macroQueue))
            ChangeManualMacroQueue?.Invoke(macroQueue);
        ImGui.TextWrapped("讓手動按下的 /ac 技能巨集使用遊戲原本的排隊窗口。只支援 PvE 的一般技能，不改冷卻、動畫鎖或優先順序。建議每個巨集只放一行 /ac，並關閉其他插件的巨集排隊。");
        if (ManualMacroQueueUnavailable) ImGui.TextWrapped("目前無法啟用巨集排隊，已保留遊戲原本的操作。");
        if (ImGui.Button("開啟職業選項")) OpenJobs?.Invoke();
    }

    private void DrawCombatOptions()
    {
        if (!ImGui.BeginTabBar("XaiverAutoTabs")) return;
        try
        {
            DrawCombatSubtab("控制", DrawTargetControls);
            DrawCombatSubtab("判定", () => XaiverDecisionPanel.Draw(autoRotation));
            DrawCombatSubtab("選敵設定", DrawTargetSettings);
        }
        finally { ImGui.EndTabBar(); }
    }

    private static void DrawCombatSubtab(string label, Action draw)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try { draw(); }
        finally { ImGui.EndTabItem(); }
    }

    private void DrawTargetControls()
    {
        ImGui.TextUnformatted("目標與啟停");
        ControlWidgets.Header(autoRotation);
        ControlWidgets.DrawMode(autoRotation, configuration);
        ImGui.Spacing();
        ImGui.BulletText("手動模式跟隨你選擇的敵方目標；須進入戰鬥才會執行循環。");
        ImGui.BulletText("變更角色、職業或區域會停止循環。");
        ImGui.BulletText("切換群體模式，不會更改選敵方式。");
        ImGui.BulletText("技能 HUD 單獨開啟不會啟動循環。");
        ImGui.TextWrapped("快捷列巨集：/xaiver manual、/xaiver auto、/xaiver stop。");
    }

    private void DrawTargetSettings()
    {
        ImGui.TextUnformatted("自動選敵預設優先順序");
        XaiverTargetPriority? priority = configuration.TargetPriorityFor(0);
        if (XaiverSettingsChoices.TargetPriority("##DefaultTargetPriority", ref priority, allowInherit: false) && priority is { } value)
        {
            configuration.AutomaticTargetPriority = value;
            configuration.Save();
        }
        ImGui.TextWrapped("自動只選已交戰的 PvE 敵人；手動跟隨你選擇的目標。各職業可覆寫自動選敵優先順序。");
        var refresh = XaiverSystemOptions.TargetRefresh(configuration.AutoTargetRefreshMilliseconds);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt("##TargetRefresh", ref refresh, XaiverSystemOptions.MinTargetRefresh,
            XaiverSystemOptions.MaxTargetRefresh, "自動重新評估目標：%d 毫秒"))
            configuration.AutoTargetRefreshMilliseconds = refresh;
        if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        ImGui.TextWrapped("只調整自動選敵重新評估的間隔，不變更技能送出速度或動畫鎖。");
        if (ImGui.SmallButton("還原選敵間隔"))
        {
            configuration.AutoTargetRefreshMilliseconds = XaiverSystemOptions.DefaultTargetRefresh;
            configuration.Save();
        }
        ImGui.Separator();
        var training = configuration.TrainingMode;
        if (ImGui.Checkbox("練習模式：只提示、不代打", ref training)) ChangeTrainingMode?.Invoke(training);
        ImGui.TextWrapped("在戰鬥中由技能 HUD 顯示當下可用建議，不會送出技能。切換此設定會先停止循環；請重新選擇自動或手動選敵。");
        var trueNorth = configuration.UseTrueNorthForPositionals;
        if (ImGui.Checkbox("近戰預設：身位不符時使用真北", ref trueNorth))
        {
            configuration.UseTrueNorthForPositionals = trueNorth;
            configuration.Save();
        }
        if (ImGui.Button("開啟職業選項")) OpenJobs?.Invoke();
    }

    private void DrawShortcuts()
    {
        ImGui.BulletText("/xaiver manual：手動模式，跟隨你選取的目標");
        ImGui.BulletText("/xaiver auto：自動模式，依目前職業偏好選敵");
        ImGui.BulletText("/xaiver stop：停止循環");
        ImGui.BulletText("/xaiver toggle：快速啟停循環（舊巨集仍可用）");
        ImGui.BulletText("/xaiver jobs：職業與循環設定");
        ImGui.BulletText("/xaiver settings：插件設定");
        ImGui.BulletText("/xaiver control：小型控制");
        ImGui.BulletText("/xaiver float：切換懸浮窗");
        ImGui.BulletText("/xaiver hud：切換技能 HUD");
        ImGui.BulletText("/xaiver timeline：時間軸");
        if (ImGui.Button("查看快捷列巨集")) OpenShortcuts?.Invoke();
        ImGui.SameLine();
        if (ImGui.Button("開啟戰鬥時間軸")) OpenTimeline?.Invoke();
    }

    private void DrawDisplay()
    {
        ImGui.TextUnformatted("介面尺寸");
        DrawScale("文字大小", () => configuration.UiTextScale, v => configuration.UiTextScale = v, applyOnRelease: true);
        DrawScale("控制項內距", () => configuration.UiControlScale, v => configuration.UiControlScale = v);
        DrawScale("視窗與項目間距", () => configuration.UiSpacingScale, v => configuration.UiSpacingScale = v);
        Toggle("緊湊排版", configuration.UiCompactLayout, v => configuration.UiCompactLayout = v);
        ImGui.TextWrapped("只影響 Xaiver 介面。文字大小在放開滑桿後套用；懸浮窗仍可獨立拖曳縮放。");
        if (ImGui.SmallButton("還原介面尺寸"))
        {
            configuration.UiTextScale = XaiverPresentationOptions.DefaultScale;
            configuration.UiControlScale = XaiverPresentationOptions.DefaultScale;
            configuration.UiSpacingScale = XaiverPresentationOptions.DefaultScale;
            configuration.UiCompactLayout = false;
            scaleDrafts.Clear();
            configuration.Save();
        }
        ImGui.Separator();
        var native = configuration.UseNativeGlass;
        if (ImGui.Checkbox("液態玻璃風格（半透明）", ref native))
        {
            configuration.UseNativeGlass = native;
            ApplyTheme();
        }
        ImGui.TextWrapped("Xaiver 自繪半透明面板與柔光邊框。不擷取畫面；遇到太亮的場景可提高底色濃度。");
        if (native || configuration.UseGlassBackground || configuration.FloatingControlVisible)
        {
            var density = Math.Clamp(configuration.AppearanceDensity, 0, 100);
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##AppearanceDensity", ref density, 0, 100, "底色濃度：%d%%"))
                configuration.AppearanceDensity = density;
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
            DrawSurfacePreview();
        }
        ImGui.Separator();
        ImGui.TextUnformatted("懸浮窗外觀");
        var followTheme = configuration.FloatingFollowTheme;
        if (ImGui.Checkbox("懸浮窗跟隨介面主題", ref followTheme))
        {
            configuration.FloatingFollowTheme = followTheme;
            configuration.Save();
        }
        ImGui.TextWrapped("取消跟隨會保留原本的黑金紫晶。拖曳標題可移動；拖曳右下角可縮放。");
        ImGui.Separator();
        ImGui.TextUnformatted("主題外觀");
        if (ImGui.BeginTable("XaiverThemeModes", 3, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawMode("原版", AppearanceCatalog.Original);
                DrawMode("日間", AppearanceCatalog.Day);
                DrawMode("夜間", AppearanceCatalog.Night);
            }
            finally { ImGui.EndTable(); }
        }

        ImGui.Spacing();
        ImGui.TextUnformatted("整體配色");
        for (var i = 0; i < AccentChoices.Length; i++)
        {
            if (i > 0) ImGui.SameLine();
            DrawAccent(AccentChoices[i].Rgb, AccentChoices[i].Label);
        }
        ImGui.Spacing();

        DrawThemeSelector();

        var useGlass = configuration.UseGlassBackground;
        if (!native && ImGui.Checkbox("使用半透明背景", ref useGlass))
        {
            configuration.UseGlassBackground = useGlass;
            configuration.Save();
        }
        if (ImGui.Button("恢復預設外觀"))
        {
            configuration.Appearance = "Neutral";
            configuration.AppearanceVariant = AppearanceCatalog.Original;
            configuration.AppearanceAccent = 0;
            configuration.UseGlassBackground = false;
            configuration.UseNativeGlass = false;
            configuration.AppearanceDensity = XaiverSurfaceStyle.DefaultDensityPercent;
            ApplyTheme();
        }
        ImGui.Separator();

        var showDiagnostics = configuration.ShowAdvancedDiagnostics;
        if (ImGui.Checkbox("顯示進階診斷", ref showDiagnostics))
        {
            configuration.ShowAdvancedDiagnostics = showDiagnostics;
            configuration.Save();
        }

    }

    private void DrawSurfacePreview()
    {
        var opacity = XaiverSurfaceStyle.PanelOpacity(
            XaiverSurfaceStyle.Density(configuration.AppearanceDensity), SelectedLook.IsLight);
        if (!ImGui.BeginTable("##XaiverSurfacePreview", 2, ImGuiTableFlags.SizingStretchSame)) return;
        try
        {
            ImGui.TableNextColumn();
            Paint("亮背景", XaiverColor.White);
            ImGui.TableNextColumn();
            Paint("暗背景", XaiverColor.Black);
        }
        finally { ImGui.EndTable(); }

        void Paint(string label, XaiverColor background)
        {
            var width = ImGui.GetContentRegionAvail().X;
            if (!float.IsFinite(width) || width < 16) return;
            var bounds = new Vector2(width, ImGui.GetFrameHeight() + 8);
            var p = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(p, p + bounds, background.ToAbgr(), 5);
            var fill = XaiverSurfaceStyle.Composite(SelectedLook.Background, background, opacity);
            draw.AddRectFilled(p + new Vector2(3), p + bounds - new Vector2(3), fill.ToAbgr(), 5);
            draw.AddText(p + new Vector2(9, 5), SelectedLook.Label.ToAbgr(), label);
            ImGui.Dummy(bounds);
        }
    }

    private void DrawThemeSelector()
    {
        var group = AppearanceCatalog.GroupFor(configuration.Appearance);
        if (ImGui.BeginCombo("主題群組", group.Label))
        {
            try
            {
                foreach (var option in AppearanceCatalog.Groups)
                    if (ImGui.Selectable(option.Label, option == group) && option != group)
                    {
                        configuration.Appearance = AppearanceCatalog.SelectFamily(option.Presets[0], configuration.Appearance,
                            configuration.AppearanceVariant);
                        ApplyTheme();
                        group = option;
                    }
            }
            finally { ImGui.EndCombo(); }
        }

        if (group.Presets.Count > 1)
        {
            var selected = AppearanceCatalog.FamilyOf(SelectedLook.Name);
            if (ImGui.BeginCombo("組內樣式", UiZhTw.LookFamilyName(selected)))
            {
                try
                {
                    foreach (var preset in group.Presets)
                        if (ImGui.Selectable(UiZhTw.LookFamilyName(preset), preset == selected) && preset != selected)
                        {
                            configuration.Appearance = AppearanceCatalog.SelectFamily(preset, configuration.Appearance,
                                configuration.AppearanceVariant);
                            ApplyTheme();
                        }
                }
                finally { ImGui.EndCombo(); }
            }
        }
        ImGui.TextDisabled($"目前外觀：{UiZhTw.LookName(SelectedLook.Name)}");
    }

    private void DrawMode(string title, int mode)
    {
        ImGui.TableNextColumn();
        var selected = configuration.AppearanceVariant == mode ||
            (mode == AppearanceCatalog.Original && configuration.AppearanceVariant is not (AppearanceCatalog.Day or AppearanceCatalog.Night));
        if (selected)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, SelectedLook.Accent.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Text, SelectedLook.OnAccent.ToAbgr());
        }
        var clicked = ImGui.Button(title, new Vector2(-1, 30));
        if (selected) ImGui.PopStyleColor(2);
        if (clicked && !selected)
        {
            configuration.AppearanceVariant = mode;
            ApplyTheme();
        }
    }

    private void DrawAccent(uint rgb, string label)
    {
        ImGui.PushID(label);
        if (ImGui.InvisibleButton("##Accent", new Vector2(37, 37)) && configuration.AppearanceAccent != rgb)
        {
            configuration.AppearanceAccent = rgb;
            ApplyTheme();
        }
        var center = ImGui.GetItemRectMin() + new Vector2(18.5f);
        var draw = ImGui.GetWindowDrawList();
        var fill = rgb == 0 ? AppearanceCatalog.ResolveDisplay(configuration.Appearance, configuration.AppearanceVariant, 0).Accent : XaiverColor.FromHex(rgb);
        draw.AddCircleFilled(center, 11, fill.ToAbgr());
        if (configuration.AppearanceAccent == rgb)
        {
            draw.AddCircle(center, 15, SelectedLook.Label.ToAbgr(), 24, 2);
            var ink = XaiverColor.ContrastRatio(XaiverColor.White, fill) >= XaiverColor.ContrastRatio(XaiverColor.Black, fill)
                ? XaiverColor.White : XaiverColor.Black;
            draw.AddLine(center + new Vector2(-4, 0), center + new Vector2(-1, 3), ink.ToAbgr(), 2);
            draw.AddLine(center + new Vector2(-1, 3), center + new Vector2(5, -4), ink.ToAbgr(), 2);
        }
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(label);
            ImGui.EndTooltip();
        }
        ImGui.PopID();
    }

    private XaiverLook ResolveLook() =>
        AppearanceCatalog.ResolveDisplay(configuration.Appearance, configuration.AppearanceVariant, configuration.AppearanceAccent);

    private void ApplyTheme()
    {
        SelectedLook = ResolveLook();
        configuration.Save();
    }

    private readonly System.Collections.Generic.Dictionary<string, int> scaleDrafts = new();

    private void DrawScale(string label, Func<int> get, Action<int> set, bool applyOnRelease = false)
    {
        var value = scaleDrafts.TryGetValue(label, out var draft) ? draft : XaiverPresentationOptions.ScalePercent(get());
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt($"##XaiverScale{label}", ref value, XaiverPresentationOptions.MinScale,
            XaiverPresentationOptions.MaxScale, $"{label}：%d%%"))
        {
            if (applyOnRelease) scaleDrafts[label] = value;
            else set(value);
        }
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (scaleDrafts.Remove(label, out var committed)) set(committed);
            configuration.Save();
        }
    }

    private void DrawQuickPanelSettings()
    {
        ImGui.TextUnformatted("視窗開關");
        var showControl = ControlVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示小型控制", ref showControl)) ChangeControlVisible?.Invoke(showControl);
        var showFloating = FloatingVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示懸浮窗", ref showFloating)) SetFloating?.Invoke(showFloating);
        var showJobCombatOptions = JobCombatOptionsVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示戰技懸浮窗", ref showJobCombatOptions))
            ChangeJobCombatOptionsVisible?.Invoke(showJobCombatOptions);
        var showHud = HudVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示技能 HUD", ref showHud)) ChangeHudVisible?.Invoke(showHud);
        ImGui.Separator();
        ImGui.TextUnformatted("視窗與技能提示");
        Toggle("技能 HUD 顯示下一招與預計目標", configuration.HudShowNextAction, v => configuration.HudShowNextAction = v);
        Toggle("技能 HUD 僅在戰鬥中顯示", configuration.HudCombatOnly, v => configuration.HudCombatOnly = v);
        Toggle("鎖定技能 HUD 位置與尺寸", configuration.HudLocked, v => configuration.HudLocked = v);
        Toggle("技能 HUD 滑鼠穿透", configuration.HudClickThrough, v => configuration.HudClickThrough = v);
        Toggle("鎖定小型控制位置與尺寸", configuration.ControlLocked, v => configuration.ControlLocked = v);
        ImGui.TextWrapped("滑鼠穿透時，可從這裡或用 /xaiver hud 關閉視窗。小型控制鎖定後仍可點按按鈕。");
        var barHeight = XaiverSystemOptions.GcdBarHeight(configuration.GcdBarHeight);
        var customBar = barHeight != 0;
        if (ImGui.Checkbox("自訂公共冷卻列高度", ref customBar))
        {
            configuration.GcdBarHeight = customBar ? 16 : 0;
            configuration.Save();
            barHeight = configuration.GcdBarHeight;
        }
        if (customBar)
        {
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##GcdBarHeight", ref barHeight, XaiverSystemOptions.MinBarHeight,
                XaiverSystemOptions.MaxBarHeight, "公共冷卻列高度：%d"))
                configuration.GcdBarHeight = barHeight;
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        }
        ImGui.Separator();
        ImGui.TextUnformatted("時間軸顯示");
        Toggle("鎖定時間軸視窗位置與尺寸", configuration.TimelineLocked, v => configuration.TimelineLocked = v);
        Toggle("戰鬥紀錄只在戰鬥中顯示", configuration.TimelineRecordCombatOnly, v => configuration.TimelineRecordCombatOnly = v);
        Toggle("戰鬥紀錄只在循環啟用時顯示", configuration.TimelineRecordActiveOnly, v => configuration.TimelineRecordActiveOnly = v);
        Toggle("戰鬥紀錄顯示能力（oGCD）", configuration.TimelineRecordShowAbilities, v => configuration.TimelineRecordShowAbilities = v);
        DrawScale("戰鬥紀錄列高", () => configuration.TimelineRecordRowScale, v => configuration.TimelineRecordRowScale = v);
        ImGui.TextWrapped("只調整戰鬥紀錄的顯示，不改變紀錄資料、已載入的時間軸或起手。");
        ImGui.Separator();
        ImGui.TextUnformatted("小型控制內容");
        var cooldown = configuration.QuickShowCooldown;
        var trace = configuration.QuickShowTrace;
        if (ImGui.Checkbox("顯示公共冷卻", ref cooldown))
        {
            configuration.QuickShowCooldown = cooldown;
            configuration.Save();
        }
        if (ImGui.Checkbox("顯示最近送出的技能", ref trace))
        {
            configuration.QuickShowTrace = trace;
            configuration.Save();
        }
        var pressFeedback = configuration.ShowSkillPressFeedback;
        if (ImGui.Checkbox("顯示技能按下動畫", ref pressFeedback))
        {
            configuration.ShowSkillPressFeedback = pressFeedback;
            configuration.Save();
        }
        ImGui.TextWrapped("只調整顯示，不會代按滑鼠、鍵盤或更動技能施放。");
    }

    private void DrawTab(string title, Action draw)
    {
        var selectedBySearch = requestedTab == title;
        if (!ImGui.BeginTabItem(title, selectedBySearch ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) return;
        if (selectedBySearch) requestedTab = null;
        try
        {
            if (!Plugin.UsesNativeGlass) { draw(); return; }
            var visible = XaiverWindowSurface.BeginRegion($"##SettingsBody{title}", new Vector2(0, 0), true, 0.38f);
            try { if (visible) draw(); }
            finally { ImGui.EndChild(); }
        }
        finally { ImGui.EndTabItem(); }
    }
}
