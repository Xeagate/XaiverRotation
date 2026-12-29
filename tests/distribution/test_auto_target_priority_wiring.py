import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class AutoTargetPriorityWiringTests(unittest.TestCase):
    def test_choice_reaches_existing_live_auto_selector_without_retaking_target(self):
        runtime = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        method = runtime.split("internal bool MayConfigureAutoTarget(", 1)[1].split(
            "private unsafe void ApplyPendingAreaMode", 1
        )[0]
        self.assertIn("if (!AutomaticTargeting) return;", method)
        self.assertIn("actor.ClassJob.RowId == job", method)
        self.assertIn("Plugin.TrySetAutoTargetPriorityFor(job, priority)", method)
        self.assertIn("Plugin.TrySetAutoTargetOptionFor(job, priority, enabled)", method)
        self.assertIn("nextAutoSelection = 0", method)
        self.assertIn("nextInitialTargetCheck = 0", method)
        for bypass in ("activeEnemy =", "Select(actor", "ActivateSession", "Stop("):
            self.assertNotIn(bypass, method)
        auto = runtime.split("if (liveAuto && !visibleRangedOnly && (initialTarget.Pending || needsSoftTarget))", 1)[1].split("if (!IsRunning)", 1)[0]
        self.assertIn("initialTarget.TryTakeVisibleSelection", auto)
        self.assertNotIn("initialTarget.ModeChanged", method)
        self.assertIn("Plugin.AutoTargetPriority", auto)
        self.assertIn("!initialTarget.StartupPending && candidateValid", auto)
        self.assertIn("KeepTargetForWildfire", auto)
        self.assertIn("KeepTargetForMudra", auto)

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
        self.assertIn("if (leftClicked && mode != selected)", mode)
        self.assertIn("mode == XaiverFloatingMode.Auto && ImGui.IsItemClicked(ImGuiMouseButton.Right)", mode)
        left = mode.split("if (leftClicked && mode != selected)", 1)[1].split("if (rightClicked", 1)[0]
        right = mode.split("if (rightClicked", 1)[1].split("var highlight", 1)[0]
        self.assertNotIn("ImGui.OpenPopup", left)
        self.assertIn("startRotation(mode == XaiverFloatingMode.Auto)", left)
        self.assertIn("ImGui.OpenPopup(AutoTargetPopup);", right)
        self.assertNotIn("startRotation", right)
        self.assertIn("XaiverSettingsChoices.AutoTargetChoices", menu)
        self.assertIn("ImGui.Checkbox", menu)
        self.assertIn("rotation.TrySetAutoTargetOption(job, priority, enabled)", menu)
        self.assertIn("ImGui.BeginDisabled(!rowEnabled)", menu)
        self.assertIn("rotation.TrySetAutoTargetPriority(job, priority)", menu)
        self.assertIn("job != autoTargetPopupJob", menu)
        self.assertIn("rotation.MayConfigureAutoTarget(job)", menu)
        config = (PLUGIN / "Configuration.cs").read_text()
        self.assertIn("AutoTargetOptionsByJob[job] = updated", config)
        self.assertIn("XaiverAutoTargetPolicy.Effective(TargetOptionsFor(job)", config)
