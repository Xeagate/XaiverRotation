from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class NativeSubmissionStatus(unittest.TestCase):
    def test_common_submission_keeps_scope_and_checks_adjusted_action(self):
        source = (ROOT / "src/DalamudPlugin/Plugin.cs").read_text(encoding="utf-8-sig")
        gate = source.split("bool TrainingBlocksSubmission(", 1)[1].split("void ClearActionHints", 1)[0]
        self.assertIn("manager->GetAdjustedActionId(row)", gate)
        self.assertIn("!IsTraining && OwnNativeStatusBlocksSubmission(effective)", gate)
        self.assertLess(gate.index("if (teachingProbeOnly)"), gate.index("!IsTraining && OwnNativeStatusBlocksSubmission(effective)"))
        self.assertIn("ObjectTable.LocalPlayer", gate)
        self.assertIn("DutyState.ContentFinderCondition.RowId == 0", gate)
        self.assertIn("ClientState.IsPvP", gate)
        self.assertIn("action.ActionCategory.RowId", gate)
        self.assertIn("actor.StatusList", gate)
        self.assertNotIn("TargetManager.Target.StatusList", gate)
        self.assertNotIn("EncounterWatchLists", gate)
        self.assertNotIn("UseAction(", gate)
