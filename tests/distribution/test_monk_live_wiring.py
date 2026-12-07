import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class MonkLiveWiringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.src = (ROOT / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        cls.monk = cls.src.split("case 20: // Monk:", 1)[1].split("case 22: // Dragoon:", 1)[0]

    def test_expiring_reply_precedes_blitz_without_unconditional_reply_priority(self):
        select = self.monk.split("ActionChoice SelectMonkGcd", 1)[1]
        self.assertLess(select.index("ExpiringMonkReply"), select.index('Resolve(m, "Masterful Blitz"'))
        self.assertIn("!planned.IsValid && useBlitz", select)
        self.assertIn("m->GetActionStatus(ActionType.Action, blitz.Id, on, !preview) == 0", select)

    def test_balance_uses_observed_form_and_never_falls_back_to_a_wrong_form(self):
        balance = self.monk.split("if (!planned.IsValid && perfectBalance", 1)[1].split("waitingOnBalance = true;", 1)[0]
        self.assertIn("var first = Form(monk.BeastChakra1);", balance)
        self.assertIn("var second = Form(monk.BeastChakra2);", balance)
        self.assertIn("BalanceCandidates(chooseSolar, first, first | second)", balance)
        for form, call in (("Opo", "Opo()"), ("Raptor", "Raptor()"), ("Coeurl", "Coeurl()")):
            self.assertIn(f"candidates.HasFlag(XaiverMonkBeastForm.{form}) ? {call} : default", balance)
        self.assertIn("if (!planned.IsValid) planned = First(fireReply, windReply);", balance)
        self.assertNotIn("First(Opo(), Raptor(), Coeurl())", balance)

    def test_ready_monk_gcd_has_same_target_positional_deadline(self):
        gate = self.src.split("var stillWaiting = now >= trueNorthPendingUntil", 1)[1].split("// Jump-style attacks", 1)[0]
        self.assertIn("if (job == 20)", gate)
        self.assertIn("monkLastWeaponskillTarget = 0;", self.src)
        accepted = self.src.split("lastWeaponskillAt = now;\n                lastPositionForecastTarget", 1)[1]
        self.assertIn("if (job == 20) monkLastWeaponskillTarget = enemy;", accepted)
        self.assertEqual(self.src.count("monkLastWeaponskillTarget ="), 2)
        self.assertIn("XaiverMonkLivePolicy.WithinGcdHandoff(enemy == monkLastWeaponskillTarget", gate)
        self.assertIn("if (job is not (20 or 22) && XaiverBossModPositionalPolicy.UseTrueNorthFallback(", gate)


if __name__ == "__main__":
    unittest.main()
