from pathlib import Path
import unittest


class MachinistDamageChargeWiring(unittest.TestCase):
    def test_upgrades_are_verified_and_both_eligibility_paths_keep_native_checks(self):
        source = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        rows = (Path(__file__).parents[2] / "src/RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistActionRows.cs").read_text()
        self.assertIn('[36979] = "Double Check"', rows)
        self.assertIn('[36980] = "Checkmate"', rows)
        self.assertIn("XaiverMachinistActionRows.Matches(action.RowId", source)
        self.assertIn("sameGroup ? (int)manager->GetCurrentCharges(baseAction) : 0", source)
        self.assertIn("XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action, targetId), action) == 0", source)
        self.assertIn("observed > 0 && manager->GetActionStatus(ActionType.Action, action, targetId, false) == 0", source)
        self.assertIn("!manager->UseAction(ActionType.Action, action, target)", source)
