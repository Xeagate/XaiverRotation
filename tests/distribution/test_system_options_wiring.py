import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class SystemOptionsWiringTests(unittest.TestCase):
    def read(self, path):
        return (PLUGIN / path).read_text(encoding="utf-8")

    def test_interruption_policy_precedes_submission_and_wipe_respects_opt_in(self):
        plugin = self.read("Plugin.cs")
        guard = plugin.index("if (stop != XaiverSystemStop.None)")
        self.assertLess(plugin.index("autoRotation.OnDutyWipe(preserveDrkContinuousSession:retainDrk);"), guard)
        self.assertLess(guard, plugin.index("TimelineExecutor.Tick("))
        self.assertIn("Configuration.RetryOpenerAfterWipe && controlsVisible", plugin)
        self.assertIn("preserveConfirmedWipeCandidate: Configuration.RetryOpenerAfterWipe", plugin)
        self.assertIn("DutyState.DutyCompleted += dutyCompletedHandler", plugin)
        self.assertIn("DutyState.DutyCompleted -= dutyCompletedHandler", plugin)
        self.assertIn("Plugin.Transitioning || Plugin.ViewingCutscene", self.read("PvE/CombatAutoRotation.cs"))

    def test_window_flags_and_timer_reach_their_consumers(self):
        plugin = self.read("Plugin.cs")
        self.assertIn("ImGuiWindowFlags.NoInputs, Configuration.HudClickThrough", plugin)
        self.assertIn("Configuration.ControlLocked", plugin)
        self.assertIn("Configuration.HudLocked", plugin)
        self.assertIn("XaiverOverlayVisibilityCondition.Allows(configuration.HudVisibility,", self.read("ActionHudWindow.cs"))
        self.assertIn("Plugin.GcdBarHeight", self.read("ControlWidgets.cs"))
        self.assertIn("nextAutoSelection = now + Plugin.AutoTargetRefresh", self.read("PvE/CombatAutoRotation.cs"))
        self.assertIn("systemStatus.Dispose()", plugin)
        self.assertNotIn("rotation.Start(", self.read("XaiverSystemStatus.cs"))

    def test_settings_search_and_general_are_preserved(self):
        settings = self.read("SettingsWindow.cs")
        self.assertIn('DrawTab("通用", DrawGeneral)', settings)
        self.assertIn('DrawTab("系統", DrawSystem)', settings)
        self.assertIn("XaiverSystemOptions.Matches(optionSearch", settings)
        self.assertIn("ImGuiTabItemFlags.SetSelected", settings)
        self.assertIn("OpenQueue?.Invoke()", settings)

    def test_server_bar_click_cycles_modes_on_guarded_framework_path(self):
        plugin = self.read("Plugin.cs")
        bar = self.read("XaiverSystemStatus.cs")
        loop = plugin.split("private void OnFrameworkUpdate", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        self.assertIn("interaction.ClickType == MouseClickType.Left", bar)
        self.assertIn("interaction.ScrollDirection == MouseScrollDirection.None", bar)
        self.assertIn("indicator != XaiverModeIndicator.PvpOff", bar)
        self.assertIn("entry.OnClick = null;", bar.split("public void Dispose()", 1)[1])
        self.assertIn("Interlocked.Exchange(ref dtrModeCyclePending, 1)", plugin)
        self.assertIn("Interlocked.Exchange(ref dtrModeCyclePending, 0)", loop)
        self.assertLess(loop.index("if (stop != XaiverSystemStop.None)"), loop.index("if (dtrModeCycle && !pvp"))
        self.assertIn("XaiverFloatingControlState.NextMode(autoRotation.SelectedMode)", loop)
        self.assertIn("StartRotation(automatic: next == XaiverFloatingMode.Auto);", loop)
        self.assertIn('selectedMode == XaiverFloatingMode.Auto ? "AUTO (PRACTICE)" : "MANUAL (PRACTICE)"', bar)
        self.assertIn('case "toggle":\n                ToggleRotation();', plugin)
        self.assertIn("autoRotation.Stop();", plugin.split("private void ToggleRotation()", 1)[1])
        self.assertNotIn("UseAction", bar)

    def test_manual_and_auto_hotbar_macros_route_to_explicit_modes(self):
        status = self.read("StatusWindow.cs")
        plugin = self.read("Plugin.cs")
        self.assertIn('DrawShortcut("手動模式", "/xaiver manual")', status)
        self.assertIn('DrawShortcut("自動模式", "/xaiver auto")', status)
        self.assertNotIn('DrawShortcut("複製啟停指令", "/xaiver toggle")', status)
        self.assertNotIn('DrawShortcut("複製啟動指令", "/xaiver start")', status)
        self.assertIn("ImGui.SetClipboardText(command);", status)
        self.assertIn('case "manual":\n            case "start":\n                StartRotation();', plugin)
        self.assertIn('case "auto":\n                StartRotation(automatic: true);', plugin)
        self.assertIn('case "toggle":\n                ToggleRotation();', plugin)
        self.assertIn("private void StartRotation() => StartRotation(false);", plugin)
        self.assertIn("autoRotation.Start(Configuration.AreaFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0), automatic);", plugin)
