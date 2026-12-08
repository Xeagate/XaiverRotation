from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class RotationAuditTests(unittest.TestCase):
    def test_ast_gravity_selects_using_its_actual_shared_aoe_geometry(self):
        healer = (ROOT / "src/DalamudPlugin/PvE/HealerAutoRotation.cs").read_text()
        route = healer.split("var areaDamage =", 1)[1].split("Spell Ready", 1)[0]
        self.assertIn("area &&", route)
        self.assertIn("job == 33\n                ? XaiverOffensiveAoeGuard.CandidateAllowed(3615)", route)
        self.assertNotIn("centeredOnTarget", route)
        shared = (ROOT / "src/RotationEngine/XaiverOffensiveAoePolicy.cs").read_text()
        for row in (3615, 25872):
            self.assertIn(f"{row} => new(XaiverAoeShape.TargetCircle, 8", shared)

    def test_self_centered_healers_preflight_before_the_single_target_fallback(self):
        healer = (ROOT / "src/DalamudPlugin/PvE/HealerAutoRotation.cs").read_text()
        route = healer.split("var areaDamage =", 1)[1].split("Spell Ready", 1)[0]
        for row in (139, 16539, 24297):
            self.assertIn(f"XaiverOffensiveAoeGuard.CandidateAllowed({row})", route)
        self.assertIn("XaiverPveTarget.IsAttackable(areaAnchor)", route)
        self.assertNotIn("CountSelfArea", healer)
        self.assertIn('Enemy("Ruin","Broil"', healer)
        self.assertIn('Enemy("Dosis","Dosis II","Dosis III")', healer)
