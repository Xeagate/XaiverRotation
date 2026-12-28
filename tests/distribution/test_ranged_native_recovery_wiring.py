import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class RangedNativeRecoveryWiringTests(unittest.TestCase):
    def test_preview_and_submit_share_same_charge_gate(self):
        preview = (PLUGIN / "PvE/RangedLivePreview.cs").read_text(encoding="utf-8")
        live = (PLUGIN / "PvE/RangedAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("IsCandidateReady(manager, adjusted, aim, charged)", preview)
        self.assertIn("var nativeStatus = manager->GetActionStatus(ActionType.Action, row, target);", preview)
        self.assertIn("if (nativeStatus == 0 || charged && manager->GetCurrentCharges(row) > 0 &&", preview)
        self.assertIn("charged && manager->GetCurrentCharges(row) > 0", preview)
        self.assertIn("GetActionStatus(ActionType.Action, row, target, false) == 0", preview)
        self.assertIn("RangedLivePreview.IsCandidateReady(manager, action.Row, action.Target, action.Charged)", live)
        self.assertLess(live.index("Plugin.TrainingBlocksSubmission"), live.index("manager->UseAction"))

    def test_short_window_retries_do_not_change_weave_slot_cap(self):
        live = (PLUGIN / "PvE/RangedAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("nextAttempt = now + 16", live)
        self.assertIn("nextAttempt = now + XaiverActionCadence.PollMilliseconds", live)
        self.assertIn("shortGcd: policy.ShortGcd || acceptedShortDanceCycle", live)

    def test_overheat_recovery_preserves_training_and_normal_action_checks(self):
        mch = (PLUGIN / "PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("if (overheatShotUnavailableSince == 0) overheatShotUnavailableSince = now;", mch)
        self.assertIn("if (Plugin.IsTraining || XaiverMachinistLivePolicy.ShouldWaitForOverheatShot", mch)
        self.assertIn("else overheatShotUnavailableSince = 0;", mch)
        self.assertLess(mch.index("ShouldWaitForOverheatShot"), mch.index("if (TryOpeningTool"))
