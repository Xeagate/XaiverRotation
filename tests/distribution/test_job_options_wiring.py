import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class JobOptionsWiringTests(unittest.TestCase):
    def read(self, path):
        return (PLUGIN / path).read_text(encoding="utf-8")

    def test_pvp_and_offline_scope_not_changed_by_job_setting(self):
        status = self.read("StatusWindow.cs")
        self.assertIn('DrawJobTab("技能開關", () => skillPanel.Draw(configuration, job, quickToggle: true))', status)
        self.assertIn("DrawJobTab(SolverTab, () => DrawRotationSolver(job), focusSolverTab)", status)
        self.assertIn("Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job", status)
        self.assertIn("pvpPanel.Draw(job)", status)

    def test_job_overrides_have_live_consumers(self):
        plugin = self.read("Plugin.cs")
        self.assertIn("TargetPriorityFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0)", plugin)
        self.assertIn("TrueNorthFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0)", plugin)
        rotation = self.read("PvE/CombatAutoRotation.cs")
        self.assertIn("XaiverTargetSelector.Select(actor, Plugin.AutoTargetPriority, session.Target, dragonLine, area)", rotation)
        self.assertIn("Plugin.UseTrueNorthForPositionals", self.read("PvE/MeleeAutoRotation.cs"))
        skill_panel = self.read("XaiverSkillPanel.cs")
        self.assertIn("RefreshSkillHints(job, live);", skill_panel)
        self.assertNotIn("rotation.Stop(", skill_panel)
        self.assertNotIn("rotation.Start(", skill_panel)
        self.assertIn("if (job == live) Plugin.ClearActionHints();", skill_panel)

    def test_settings_and_previous_entry_points_remain_available(self):
        plugin = self.read("Plugin.cs")
        for command in ('"toggle"', '"jobs"', '"options"', '"settings"'):
            self.assertIn(f"case {command}:", plugin)
        settings = self.read("SettingsWindow.cs")
        self.assertIn('DrawTab("通用", DrawGeneral)', settings)
        self.assertIn('DrawTab("自動與目標", DrawCombatOptions)', settings)
        self.assertIn("DrawManualMacroQueue?.Invoke()", settings)


    def test_target_controls_and_diagnostics_move_to_settings_without_breaking_sidebar_pages(self):
        settings = self.read("SettingsWindow.cs")
        status = self.read("StatusWindow.cs")
        switch = status.split("switch (page)", 1)[1].split("default:", 1)[0]
        self.assertNotIn('("自動與目標",', status)
        self.assertNotIn("DrawTargetRules", status)
        self.assertIn("ShortcutsPage = 5;", status)
        self.assertIn("page = ShortcutsPage;", status)
        self.assertIn("case ShortcutsPage: DrawShortcuts();", switch)
        self.assertNotIn("RotationSolverPage", status)
        self.assertIn("case JobWorkspacePage: DrawJobWorkspace();", switch)
        for fragment in (
            'DrawTab("自動與目標", DrawCombatOptions)',
            'DrawCombatSubtab("控制", DrawTargetControls);',
            'DrawCombatSubtab("判定", () => XaiverDecisionPanel.Draw(autoRotation));',
            'DrawCombatSubtab("選敵設定", DrawTargetSettings);',
            'ControlWidgets.Header(autoRotation);',
            'ControlWidgets.DrawMode(autoRotation, configuration);',
            'configuration.AutoTargetRefreshMilliseconds',
            'ChangeTrainingMode?.Invoke(training)',
            'configuration.UseTrueNorthForPositionals',
        ):
            self.assertIn(fragment, settings)

    def test_overview_is_read_only_without_duplicate_rotation_controls(self):
        overview = self.read("StatusWindow.cs").split("private void DrawOverview()", 1)[1].split("private void DrawActions()", 1)[0]
        self.assertNotIn("循環控制", overview)
        self.assertNotIn("ControlWidgets.DrawMode", overview)
        self.assertNotIn("XaiverDashboard", overview)
        self.assertIn("ControlWidgets.GcdBar();", overview)
        self.assertIn("ControlWidgets.DrawTrace(compact: false);", overview)
        self.assertIn("ControlWidgets.DrawMode(rotation, configuration);", self.read("ControlWindow.cs"))
        self.assertIn("ControlWidgets.DrawMode(autoRotation, configuration);", self.read("SettingsWindow.cs"))

    def test_settings_remains_a_live_control_when_other_windows_are_shut(self):
        plugin = self.read("Plugin.cs")
        self.assertIn("new SettingsWindow(Configuration, appearance, autoRotation)", plugin)
        self.assertIn("statusWindow.IsOpen || settingsWindow.IsOpen || controlWindow.IsOpen || floatingControl.IsOpen;", plugin)
        self.assertIn("var controlsVisible = RotationControlsVisible || actionTimeline.IsOpen;", plugin)
        self.assertIn("TimelineExecutor.ObserveWipeRetry(TimelinePlayback, autoRotation, now, controlsVisible)", plugin)
        self.assertIn("if (!RotationControlsVisible &&", plugin)
        self.assertIn("if (!visible && autoRotation.IsEnabled && !RotationControlsVisible &&", plugin)
        self.assertIn("if (!RotationControlsVisible)\n            statusWindow.IsOpen = true;", plugin)


    def test_both_skill_pages_support_double_click_toggle(self):
        panel = self.read("XaiverSkillPanel.cs")
        status = self.read("StatusWindow.cs")
        self.assertEqual(status.count("quickToggle: true"), 2)
        self.assertIn("bool quickToggle = false", panel)
        self.assertIn("if (doubleClick && previousIconPress == skill.Id)", panel)
        self.assertIn("enabled = !enabled;", panel)
        self.assertIn("setEnabled(skill.Id, enabled);", panel)
        self.assertIn("ImGui.IsItemClicked(ImGuiMouseButton.Left)", panel)
        self.assertIn("SetSkill(config, job, live, id, state)", panel)
        self.assertIn("SetSkill(config, job, live, selected.Id, enabled)", panel)
        self.assertIn("if (ImGui.Button(hasIcon", panel)
