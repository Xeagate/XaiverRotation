from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"

class VerifiedStatusGate(unittest.TestCase):
    def test_offensive_and_defensive_classification_remain_separate(self):
        target = (PLUGIN / "PvE/XaiverPveTarget.cs").read_text()
        selector = (PLUGIN / "PvE/XaiverTargetSelector.cs").read_text()
        defense = (PLUGIN / "PvE/XaiverTankDefenseWeave.cs").read_text()
        self.assertIn("IsAttackable(enemy) && !HasConfirmedInvulnerability(enemy)", target)
        self.assertIn("XaiverPveTarget.CanDamage(current)", selector)
        self.assertIn("XaiverPveTarget.CanDamage(enemy)", selector)
        self.assertIn("XaiverPveTarget.IsAttackable(enemy)", defense)
        self.assertNotIn("CanDamage(", defense)
    def test_submissions_only_veto_confirmed_target_and_own_status(self):
        gate = (PLUGIN / "Plugin.cs").read_text()
        self.assertIn("!IsTraining && VerifiedEncounterStatusBlocksSubmission(effective, target)", gate)
        section = gate.split("bool VerifiedEncounterStatusBlocksSubmission(",1)[1].split("bool BmrMechanicBlocksSubmission",1)[0]
        self.assertIn("action.CanTargetHostile", section)
        self.assertIn("ObjectTable.SearchById(target)", section)
        self.assertIn("XaiverPveTarget.HasConfirmedInvulnerability(enemy)", section)
        self.assertIn("actor.StatusList", section)
        self.assertIn("DutyState.ContentFinderCondition.RowId == 0", section)
        self.assertNotIn("UseAction(", section)
        self.assertNotIn("TargetManager.Target", section)
    def test_mitigation_only_has_no_rotation_fallthrough(self):
        driver = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        tank = (PLUGIN / "PvE/TankAutoRotation.cs").read_text()
        self.assertIn("tank.Update(actor, mitigationAnchor, mitigationOnly: true)", driver)
        self.assertLess(tank.index("XaiverTankDefenseWeave.Find("), tank.index("if (mitigationOnly) return;"))
        self.assertLess(tank.index("if (mitigationOnly) return;"), tank.index("if (medicineEffect is { } med && actor.Level"))
