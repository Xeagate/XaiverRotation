import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ROTATION = (ROOT / "src/DalamudPlugin/PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")

class SelectedPullWiringTests(unittest.TestCase):
    def test_single_native_submission_after_selected_target_checks(self):
        method = ROTATION.split("private unsafe void TrySelectedPull(", 1)[1].split("public void Update(", 1)[0]
        self.assertEqual(1, method.count("manager->UseAction("))
        self.assertNotIn("TargetManager.Target =", method)
        self.assertNotIn("XaiverTargetSelector.Select(", method)
        submission = method.index("manager->UseAction(")
        for required in ("Plugin.IsTraining", "timelineOwnsActions", "HasVisibleCountdown()",
                         "IsTeachingTarget(enemy)", "GetActionInRangeOrLoS", "Plugin.AllowsSkill(", "Plugin.TrainingBlocksSubmission(",
                         "action.EffectRange != 0", "Target?.GameObjectId != target"):
            self.assertIn(required, method[:submission])
        self.assertIn("selectedPull.Cancel()", method[submission:])

    def test_only_out_of_combat_arm_can_reach_submission(self):
        update = ROTATION.split("public void Update(", 1)[1]
        self.assertEqual(1, update.count("TrySelectedPull("))
        wait = update.split("== XaiverRotationPhase.WaitingForCombat)", 1)[1].split("if (timelineOwnsActions)", 1)[0]
        self.assertIn("if (selectedPull.Armed)", wait)
        self.assertIn("TrySelectedPull(actor, now, timelineOwnsActions)", wait)

    def test_explicit_job_workspace_only(self):
        ui = (ROOT / "src/DalamudPlugin/StatusWindow.cs").read_text(encoding="utf-8")
        overlay = (ROOT / "src/DalamudPlugin/JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertNotIn("SetSelectedPull(", overlay)
        self.assertNotIn("SelectJobAttack(", overlay)
        self.assertIn("jobDefaults.DrawPreset(configuration, autoRotation, ToggleJobCombatOptions, DrawDirectCycleControls)", ui)
        self.assertEqual(1, ui.count("autoRotation.SelectJobAttack("))
        self.assertIn('DrawMode("自動", XaiverFloatingMode.Auto)', ui)
        self.assertIn('DrawMode("手動", XaiverFloatingMode.Manual)', ui)
        self.assertIn('DrawMode("關閉", XaiverFloatingMode.Off)', ui)
        self.assertEqual(1, ui.count("autoRotation.SetSelectedPull("))
        self.assertIn('ImGui.Checkbox("主動開怪（僅下一次）", ref activePull)', ui)
        mode = ROTATION.split("internal void SelectJobAttack(", 1)[1].split("internal void SetSelectedPull(", 1)[0]
        self.assertNotIn("SetSelectedPull", mode)
        self.assertNotIn("selectedPull.Arm", mode)
        consent = ROTATION.split("internal void SetSelectedPull(", 1)[1].split("public bool IsRunning", 1)[0]
        self.assertIn("job != ActiveJob", consent)
        self.assertIn("!enabled || !CanArmSelectedPull", consent)
