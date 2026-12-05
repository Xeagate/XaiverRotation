import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class JobCombatWindow(unittest.TestCase):
    def test_independent_floating_window_with_shared_job_settings(self):
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        window = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("windowSystem.AddWindow(jobCombatOptionsWindow);", plugin)
        self.assertIn("windowSystem.AddWindow(floatingControl);", plugin)
        self.assertIn("statusWindow.ToggleFloating = () => SetFloating(!floatingControl.IsOpen);", plugin)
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

    def test_sidebar_shortcut_is_below_existing_float_and_tracks_real_visibility(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        original = menu.index('ImGui.Button("懸浮窗", new Vector2(-1, 0))')
        combat = menu.index("###XaiverSidebarJobCombatOptions", original)
        hud = menu.index('ImGui.Button("技能 HUD",', original)
        self.assertLess(original, combat)
        self.assertLess(combat, hud)
        self.assertIn('ImGui.Button("戰技懸浮窗###XaiverSidebarJobCombatOptions"', menu)
        self.assertNotIn("戰技懸浮窗：", menu)
        self.assertIn("ToggleJobCombatOptions?.Invoke();", menu[combat:hud])
        self.assertIn("statusWindow.ToggleJobCombatOptions = () => jobCombatOptionsWindow.IsOpen = !jobCombatOptionsWindow.IsOpen;", plugin)
        self.assertIn("statusWindow.JobCombatOptionsVisible = () => jobCombatOptionsWindow.IsOpen;", plugin)

    def test_sidebar_positions_job_badge_and_footer_without_moving_controls(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        card = menu.split("void DrawBrandCard()", 1)[1].split("void DrawSidebarFooter()", 1)[0]
        footer = menu.split("void DrawSidebarFooter()", 1)[1].split("void OpenShortcuts()", 1)[0]
        row = menu.split("void Nav(int index, string label)", 1)[1].split("void DrawOverview()", 1)[0]
        self.assertIn("BrandArtworkResource", card)
        self.assertNotIn('TextUnformatted("XaiverRotation")', card)
        self.assertIn("MathF.Min(available.X, available.Y)", card)
        self.assertIn("new Vector2(artSize)", card)
        self.assertNotIn('API 15', card)
        self.assertNotIn("GetFromGameIcon", card)
        self.assertIn('version?.ToString(3)', footer)
        self.assertIn('TextDisabled("API 15")', footer)
        self.assertIn("MathF.Max(0, ImGui.GetContentRegionAvail().Y - footerHeight)", footer)
        self.assertIn("if (index == JobWorkspacePage)", row)
        self.assertIn("draw.AddImage", row)
        setting = menu.index('ImGui.Button("插件設定", new Vector2(-1, 0))')
        self.assertGreater(menu.index("DrawSidebarFooter();", setting), setting)

    def test_compact_control_sidebar_button_uses_existing_toggle(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.Button("小型控制", new Vector2(-1, 0))) ToggleControl?.Invoke();', menu)
        self.assertIn("statusWindow.ToggleControl = controlWindow.Toggle;", plugin)
        self.assertIn("settingsWindow.OpenControl = () => controlWindow.IsOpen = true;", plugin)

    def test_sidebar_settings_button_toggles_existing_window(self):
        menu = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('ImGui.Button("插件設定", new Vector2(-1, 0))) ToggleSettings?.Invoke();', menu)
        self.assertIn('statusWindow.ToggleSettings = ToggleSettingsUi;', plugin)
        self.assertIn('private void ToggleSettingsUi() => settingsWindow.Toggle();', plugin)
        self.assertIn('ImGui.Button("開啟插件設定")) OpenSettings?.Invoke();', menu)
        self.assertIn('statusWindow.OpenAppearanceSettings = settingsWindow.OpenAppearance;', plugin)
