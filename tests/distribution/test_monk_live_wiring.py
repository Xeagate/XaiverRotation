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

    def test_synced_perfect_balance_uses_native_ready_path_without_blitz(self):
        self.assertIn("XaiverMonkLivePolicy.MayStartBalance(actor.Level, afterOpo, perfectBalance,", self.monk)
        self.assertIn('MonkOption(XaiverMeleeQuickOption.NoBalance), Enabled("Perfect Balance"),', self.monk)
        self.assertIn('useBlitz, Enabled("Masterful Blitz"), monk.BeastChakra1 == BeastChakra.None)', self.monk)
        self.assertIn('? Around("Perfect Balance") : default;', self.monk)
        self.assertIn("perfectBalance && XaiverMonkLivePolicy.IsStandaloneBalanceLevel(actor.Level)", self.monk)
        self.assertIn("planned = Opo();", self.monk)

    def test_verified_monk_preview_and_safe_ready_weaves(self):
        forecast = self.src.split("private unsafe void ForecastPosition", 1)[1]
        self.assertIn("XaiverMonkLivePolicy.CanVerifyCoeurlHandoff", forecast)
        self.assertIn("XaiverVerifiedMonkSamuraiPositionals.Read(actor, target)", forecast)
        self.assertIn("PositionalHint.ConfirmForecast", forecast)
        self.assertIn("monkTiming && shortGcd && weavesUsed == 1", self.src)
        self.assertIn("recentWeaponskill && monkLastWeaponskillTarget == enemy", self.src)
        weave = self.monk.split("// Ready burst buffs", 1)[1]
        self.assertLess(weave.index("riddle, brotherhood, windRiddle"), weave.index("prepareBalance ? balance"))
        self.assertIn("pool ? default : chakraSpend", weave)
        self.assertIn("var riddle = !Plugin.SixtyMemberEnabled(job,7395,actor.Level) || holdFire", self.monk)
        self.assertIn("var windRiddle = holdWind", self.monk)

    def test_ready_monk_gcd_has_same_target_positional_deadline(self):
        gate = self.src.split("var stillWaiting = now >= trueNorthPendingUntil", 1)[1].split("// Jump-style attacks", 1)[0]
        self.assertIn("if (job == 20)", gate)
        self.assertIn("monkLastWeaponskillTarget = 0;", self.src)
        accepted = self.src.split("lastWeaponskillAt = now;", 1)[1]
        self.assertIn("if (job == 20) monkLastWeaponskillTarget = enemy;", accepted)
        self.assertEqual(self.src.count("monkLastWeaponskillTarget = "), 2)
        self.assertIn("XaiverMonkLivePolicy.WithinGcdHandoff(enemy == monkLastWeaponskillTarget", gate)
        self.assertIn("if (job is not (20 or 22 or 34 or 39) && XaiverBossModPositionalPolicy.UseTrueNorthFallback(", gate)


if __name__ == "__main__":
    unittest.main()
