import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class AutoTargetPriorityWiringTests(unittest.TestCase):
    def test_choice_reaches_existing_live_auto_selector_without_retaking_target(self):
        runtime = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        method = runtime.split("private bool MayChangeAutoTarget(", 1)[1].split(
            "private unsafe void ApplyPendingAreaMode", 1
        )[0]
        self.assertIn("AutomaticTargeting && IsEnabled", method)
        self.assertIn("actor.ClassJob.RowId == job", method)
        self.assertIn("Plugin.TrySetAutoTargetPriorityFor(job, priority)", method)
        self.assertIn("Plugin.TrySetAutoTargetOptionFor(job, priority, enabled)", method)
        self.assertIn("nextAutoSelection = 0", method)
        self.assertIn("nextInitialTargetCheck = 0", method)
        for bypass in ("activeEnemy =", "Select(actor", "ActivateSession", "Stop("):
            self.assertNotIn(bypass, method)
        auto = runtime.split("else if (now >= nextAutoSelection", 1)[1].split("if (activeEnemy is not", 1)[0]
        self.assertIn("KeepTargetForWildfire", auto)
        self.assertIn("KeepTargetForMudra", auto)
        self.assertIn("Plugin.AutoTargetPriority", auto)

    def test_persistence_is_per_job_and_uses_the_same_effective_priority(self):
        configuration = (PLUGIN / "Configuration.cs").read_text()
        plugin = (PLUGIN / "Plugin.cs").read_text()
        write_path = configuration.split("internal void SetTargetPriorityFor(", 1)[1].split(
            "internal bool TrueNorthFor", 1
        )[0]
        self.assertIn("TargetPriorityByJob[job] = priority", write_path)
        self.assertIn("Save();", write_path)
        self.assertIn("XaiverAutoTargetPolicy.Allows(config.TargetOptionsFor(job), priority)", plugin)
        self.assertIn("config.SetTargetPriorityFor(job, priority)", plugin)
        self.assertIn("skillConfiguration?.TargetPriorityFor(ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0)", plugin)


    def test_auto_button_opens_dropdown_without_rearming_and_toggles_each_choice(self):
        floating = (PLUGIN / "FloatingControlWindow.cs").read_text()
        mode = floating.split("private void DrawModes(", 1)[1].split("private void DrawAutoTargetChoices(", 1)[0]
        menu = floating.split("private void DrawAutoTargetChoices(", 1)[1].split("private void DrawRailSegment(", 1)[0]
        self.assertIn("if (mode != selected)", mode)
        self.assertIn("mode == XaiverFloatingMode.Auto && selected == XaiverFloatingMode.Auto", mode)
        self.assertIn("ImGui.OpenPopup(AutoTargetPopup);", mode)
        self.assertLess(mode.index("if (mode != selected)"), mode.index("ImGui.OpenPopup(AutoTargetPopup);"))
        self.assertIn("XaiverSettingsChoices.AutoTargetChoices", menu)
        self.assertIn("ImGui.Checkbox", menu)
        self.assertIn("rotation.TrySetAutoTargetOption(job, priority, enabled)", menu)
        self.assertIn("ImGui.BeginDisabled(!rowEnabled)", menu)
        self.assertIn("rotation.TrySetAutoTargetPriority(job, priority)", menu)
        self.assertIn("job != autoTargetPopupJob", menu)
        config = (PLUGIN / "Configuration.cs").read_text()
        self.assertIn("AutoTargetOptionsByJob[job] = updated", config)
        self.assertIn("XaiverAutoTargetPolicy.Effective(TargetOptionsFor(job)", config)
