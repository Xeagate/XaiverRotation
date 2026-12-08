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
