import unittest
from pathlib import Path

SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
SAM = SOURCE.split("case 34: // Samurai:", 1)[1].split("case 39: // Reaper:", 1)[0]


class SamuraiHiganbana(unittest.TestCase):
    def test_live_refresh_reads_own_target_dot_and_reserves_one_sen(self):
        self.assertIn("Remaining(1228, true)", SAM)
        self.assertIn("samuraiHiganbanaTarget == enemy", SAM)
        self.assertIn("prepareHiganbanaSen ? meikyo : default", SAM)
        self.assertIn("XaiverSamuraiQuickPolicy.CanRefreshHiganbana(pendingRepeat, comboExpiring,", SAM)
        self.assertIn('if (flower.Name == "Higanbana") action = flower;', SAM)

    def test_repeat_protection_precedes_higanbana_and_new_iaijutsu(self):
        self.assertIn("XaiverSamuraiQuickPolicy.ProtectRepeat(", SAM)
        self.assertIn("RepeatMorphGraceMilliseconds", SAM)
        self.assertLess(SAM.index("if (pendingRepeat && !action.IsValid)"),
                        SAM.index('var flower = Target("Iaijutsu","Higanbana")'))
        self.assertIn("if (!action.IsValid && !pendingRepeat && (sen == 3", SAM)
        self.assertIn("!pendingRepeat && ogi.Name", SAM)

    def test_enpi_keeps_gcd_running_with_high_kenki_when_no_melee_spend_is_available(self):
        ranged = SAM.split("if (!near)", 1)[1].split("var fugetsu", 1)[0]
        self.assertIn('MayUseRangedFiller(job, distance, near, gcd, engaged)', ranged)
        self.assertIn('pendingRepeat || Remaining(1233) > 0', ranged)
        self.assertIn('action = Target("Enpi")', ranged)
        self.assertNotIn('sam.Kenki', ranged)
