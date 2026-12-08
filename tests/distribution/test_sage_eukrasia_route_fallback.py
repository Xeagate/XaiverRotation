from pathlib import Path
import unittest


class SageEukrasiaRouteFallback(unittest.TestCase):
    def test_a_disabled_area_dot_does_not_strand_an_owned_preparation(self):
        path = Path(__file__).parents[2] / "src/DalamudPlugin/PvE/HealerAutoRotation.cs"
        src = path.read_text()
        dot = src.split("Spell ChooseSageDot(", 1)[1].split("bool CanApplyTaurochole(", 1)[0]
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(37032)", dot)
        self.assertIn("if (group.Valid) return group;", dot)
        self.assertIn("return TryRoute(areaDot: false);", dot)
        self.assertIn("Plugin.AllowsSkill(baseRow, final)", dot)
        self.assertIn("sagePreparation.OwnsPreparation ? ChooseSageDot(true)", src)
