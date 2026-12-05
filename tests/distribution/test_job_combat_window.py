import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class JobCombatWindow(unittest.TestCase):
    def test_independent_floating_window_with_shared_job_settings(self):
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("windowSystem.AddWindow(jobCombatOptionsWindow);", plugin)
        self.assertIn("windowSystem.AddWindow(floatingControl);", plugin)
        self.assertIn("settingsWindow.SetFloating = SetFloating;", plugin)
        self.assertIn("statusWindow.OpenJobCombatOptions = () => jobCombatOptionsWindow.IsOpen = true;", plugin)
        self.assertIn("!floatingControl.IsOpen && !jobCombatOptionsWindow.IsOpen", plugin)
        framework_update = plugin.split("private void OnFrameworkUpdate", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        self.assertNotIn("jobCombatOptionsWindow", framework_update)
        self.assertIn("Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId", window)
        self.assertIn("configuration.CombatOptionsFor(row)", window)
        self.assertIn("configuration.SetCombatOptionsFor(row, options);", window)
        self.assertIn("enabledForJob && !pvp", window)
        self.assertIn('lit ? "開啟" : "關閉"', window)
        self.assertIn("lit ? .44f : .05f", window)
        for operation in ("UseAction", "ActionManager", "StartRotation", "FloatingControlVisible"):
            self.assertNotIn(operation, window)

    def test_window_switches_are_grouped_in_settings_and_track_actual_visibility(self):
        settings = (ROOT / "SettingsWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('DrawTab("視窗與提示", DrawQuickPanelSettings);', settings)
        switches = settings.split('ImGui.TextUnformatted("視窗開關");', 1)[1].split("ImGui.Separator();", 1)[0]
        for label, state, handler, window in (
            ("小型控制", "ControlVisible", "ChangeControlVisible", "controlWindow"),
            ("懸浮窗", "FloatingVisible", "SetFloating", "floatingControl"),
            ("戰技懸浮窗", "JobCombatOptionsVisible", "ChangeJobCombatOptionsVisible", "jobCombatOptionsWindow"),
            ("技能 HUD", "HudVisible", "ChangeHudVisible", "actionHud"),
        ):
            self.assertIn(f'ImGui.Checkbox("顯示{label}", ref ', switches)
            self.assertIn(f'{state}?.Invoke() == true;', switches)
            self.assertIn(f'{handler}?.Invoke(', switches)
            self.assertIn(f'settingsWindow.{state} = () => {window}.IsOpen;', plugin)
            if handler == "SetFloating":
                self.assertIn("settingsWindow.SetFloating = SetFloating;", plugin)
            else:
                self.assertIn(f'settingsWindow.{handler} = visible => {window}.IsOpen = visible;', plugin)

        display = settings.split("void DrawDisplay()", 1)[1].split("void DrawQuickPanelSettings()", 1)[0]
        self.assertNotIn('ImGui.Checkbox("顯示懸浮窗"', display)
        self.assertIn("懸浮窗跟隨介面主題", display)

    def test_sidebar_positions_job_badge_and_footer_without_moving_controls(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        card = menu.split("void DrawBrandCard()", 1)[1].split("void DrawSidebarFooter()", 1)[0]
        footer = menu.split("void DrawSidebarFooter()", 1)[1].split("void OpenShortcuts()", 1)[0]
        row = menu.split("void Nav(int index, string label, uint jobRow, string jobName)", 1)[1].split("void DrawOverview()", 1)[0]
        self.assertIn("BrandArtworkResource", card)
        self.assertNotIn('TextUnformatted("XaiverRotation")', card)
        self.assertIn("MathF.Min(available.X, available.Y)", card)
        self.assertIn("new Vector2(artSize)", card)
        self.assertNotIn('API 15', card)
        self.assertNotIn("GetFromGameIcon", card)
        self.assertIn('version?.ToString(3)', footer)
        self.assertIn('TextDisabled("API 15")', footer)
        self.assertIn("MathF.Max(0, ImGui.GetContentRegionAvail().Y - footerHeight)", footer)
        self.assertIn("var isJobRow = index == OverviewPage && jobRow != 0;", row)
        self.assertIn("DrawCurrentJobBadge(label, jobName)", row)
        self.assertNotIn("JobWorkspacePage", row.split("private static float SectionNavIconSize", 1)[0])
        self.assertIn('ImGui.Selectable($"{visibleLabel}###XaiverNav{index}"', row)
        self.assertIn("var (jobRow, jobName, jobCode) = CurrentOverviewJob()", menu)
        self.assertIn("index == OverviewPage ? jobName : Pages[index].Name", menu)
        self.assertIn("appearance.Look.Accent.ToAbgr()), PageLabel(page)", menu)
        self.assertIn("UiZhTw.Label(job.Code)", menu)
        self.assertIn("return (0, Pages[OverviewPage].Name, null)", menu)
        self.assertIn("var iconCenter = new Vector2(startX + SectionNavInset()", row)
        self.assertIn("Pages[index].Name.Contains(term, StringComparison.OrdinalIgnoreCase)", menu)
        self.assertIn("DrawJobProfileIcon(draw, iconCenter", row)
        setting = menu.index('ImGui.Button("插件設定", new Vector2(-1, 0))')
        self.assertGreater(menu.index("DrawSidebarFooter();", setting), setting)

    def test_sidebar_keeps_only_settings_entry_not_the_old_options_page_or_window_buttons(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        nav = menu.split("var showNavigation", 1)[1].split("DrawSidebarFooter();", 1)[0]
        for moved in ("小型控制", "懸浮窗", "戰技懸浮窗", "技能 HUD"):
            self.assertNotIn(f'ImGui.Button("{moved}', nav)
        self.assertEqual(nav.count('ImGui.Button("插件設定"'), 1)
        self.assertNotIn("插件選項", menu)
        self.assertNotIn("PluginOptionsPage", menu)
        self.assertNotIn("DrawPluginOptions", menu)

    def test_sidebar_settings_button_toggles_existing_window(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.Button("插件設定", new Vector2(-1, 0))) ToggleSettings?.Invoke();', menu)
        self.assertIn('statusWindow.ToggleSettings = ToggleSettingsUi;', plugin)
        self.assertIn('private void ToggleSettingsUi() => settingsWindow.Toggle();', plugin)
        self.assertIn('statusWindow.OpenAppearanceSettings = settingsWindow.OpenAppearance;', plugin)


    def test_sidebar_uses_distinct_profession_skill_and_diagnostic_labels(self):
        source = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        pages = source.split("[] Pages =", 1)[1].split("private bool copiedShortcut", 1)[0]
        self.assertIn('("職業技能",', pages)
        self.assertIn('("職能診斷",', pages)
        self.assertNotIn('("技能",', pages)
        self.assertNotIn('("診斷",', pages)
        self.assertIn("case ActionsPage: DrawActions();", source)
        self.assertIn("case DiagnosticsPage: DrawDiagnostics();", source)


    def test_overview_shows_profile_icon_then_larger_chinese_name_and_english_abbreviation(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        badge = menu.split("private void DrawCurrentJobBadge(", 1)[1].split("private void DrawOverview()", 1)[0]
        self.assertIn("ClientLanguage.English", menu)
        self.assertIn("code = englishJob.Abbreviation.ToString();", menu)
        self.assertIn("string NavLabel(int index) => index == OverviewPage && !string.IsNullOrWhiteSpace(jobCode) ? jobCode : Pages[index].Name;", menu)
        self.assertIn("Nav(i, NavLabel(i), jobRow, jobName)", menu)
        self.assertIn("Matches(index, PageLabel(index), index == OverviewPage ? jobCode : null)", menu)
        self.assertIn("JobBadgeNameScale = 1.2f", menu)
        self.assertIn("ImGui.CalcTextSize(name) * JobBadgeNameScale", menu)
        self.assertIn("3 * JobBadgeGap() + MeasureJobBadgeName(jobName).X", menu)
        self.assertIn("var nameSize = MeasureJobBadgeName(jobName);", badge)
        self.assertIn("overviewWidth + badgeWidth + 2 * style.WindowPadding.X + style.ScrollbarSize", menu)
        self.assertIn("ImGui.GetTextLineHeight() * 1.25f", menu)
        self.assertIn("iconCenter.X + iconSize * .5f + gap", badge)
        self.assertIn("textMin.X + nameSize.X + gap", badge)
        self.assertIn("var font = ImGui.GetFont();", badge)
        chinese = "draw.AddText(font, fontSize * JobBadgeNameScale, textMin, ink, jobName.AsSpan());"
        english = "draw.AddText(font, fontSize, englishMin, ink, label.AsSpan());"
        self.assertLess(badge.index("DrawJobProfileIcon(draw, iconCenter"), badge.index(chinese))
        self.assertLess(badge.index(chinese), badge.index(english))
        self.assertNotIn("GetFromGameIcon", badge)
        self.assertNotIn("draw.AddImage", badge)


    def test_section_icons_use_six_fixed_pages_and_leave_overview_badge_intact(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        nav = menu.split("private void Nav(", 1)[1].split("private void Navigate(", 1)[0]
        icon = nav.split("private static void DrawSectionNavIcon", 1)[1]
        self.assertIn("var isSection = index != OverviewPage;", nav)
        self.assertIn("else if (isSection)", nav)
        self.assertIn("DrawSectionNav(index, label);", nav)
        self.assertIn("DrawCurrentJobBadge(label, jobName);", nav)
        self.assertIn("active ? activeIcon : idleIcon", nav)
        self.assertIn("at.X + side * .5f + JobBadgeGap()", nav)
        for page in ("JobWorkspacePage", "ActionsPage", "AppearancePage", "DiagnosticsPage", "ShortcutsPage", "GameStatusPage"):
            self.assertIn(f"case {page}:", icon)
        self.assertNotIn("case OverviewPage:", icon)
