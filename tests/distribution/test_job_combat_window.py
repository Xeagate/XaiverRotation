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
        self.assertIn('combatOptionsOpen ? "戰技懸浮窗：開" : "戰技懸浮窗：關"', menu)
        self.assertIn("ToggleJobCombatOptions?.Invoke();", menu[combat:hud])
        self.assertIn("statusWindow.ToggleJobCombatOptions = () => jobCombatOptionsWindow.IsOpen = !jobCombatOptionsWindow.IsOpen;", plugin)
        self.assertIn("statusWindow.JobCombatOptionsVisible = () => jobCombatOptionsWindow.IsOpen;", plugin)
