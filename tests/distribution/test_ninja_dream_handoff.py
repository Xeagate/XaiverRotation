from pathlib import Path
import unittest


class NinjaDreamHandoffTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root = Path(__file__).resolve().parents[2]
        cls.live = (root / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        cls.nin = cls.live.split("case 30: // Ninja:", 1)[1].split("case 34: // Samurai:", 1)[0]

    def test_active_tcj_cannot_be_interrupted_by_normal_damage_candidates(self):
        tcj = self.live.split("if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)", 1)[1]
        active, after = tcj.split("if (tcjPendingUntil", 1)
        self.assertIn("XaiverNinjaTenChiJin.Next", active)
        self.assertIn("TenChiJinVariantAllowed(row)", active)
        self.assertIn("GetActionStatus(ActionType.Action, row, on)", active)
        self.assertTrue(active.rstrip().endswith("}"))
        self.assertIn("return;\n            }", active)
        self.assertNotIn("Dream Within a Dream", active)
        self.assertIn("Dream Within a Dream", after)

    def test_dream_uses_exact_ready_action_and_holds_only_for_credible_setup(self):
        self.assertIn('var dream = Target("Assassinate","Dream Within a Dream");', self.nin)
        self.assertIn("setupSuiton && charges > 0, usePoweredMudra && freeShadowSetup", self.nin)
        self.assertIn("canAlignStrike && awaitingSuitonStatus && suitonBurstTarget == enemy", self.nin)
        order = self.nin.split("var dreamFiller", 1)[1].split("action = First(XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave", 1)[1]
        self.assertIn("strikeNow, dreamBurst,", order)
        self.assertLess(order.index("dreamBurst"), order.index("tcjOpeningPriority ? startTcj : default"))
        self.assertLess(order.index("endingBurst ? spendInBurst"), order.index("dreamFiller"))
        self.assertLess(order.index("dreamFiller"), order.index("startTcj, enhancedDamage"))
        self.assertLess(order.index("dreamFiller"), order.index("bunshin"))
        self.assertNotIn("ShouldWeaveDreamBeforeTcj", self.nin)
        self.assertIn("var dreamBurst = dreamTiming == XaiverNinjaBurstPolicy.DreamTiming.Burst", self.nin)

    def test_native_submission_reuses_validated_short_ninjutsu_window(self):
        self.assertIn("var ninjaNinjutsuWindow = ninjaTiming &&", self.live)
        self.assertIn("bool weave = !gcd && (ninjaNinjutsuWindow", self.live)
        self.assertIn("!(reaperInShroud || ninjaNinjutsuWindow)", self.live)
        end = self.live.split("var actionFitsWeave =", 1)[1].split("if (action.IsValid &&", 1)[0]
        self.assertIn("ninjaNinjutsuWindow ? XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(weavesUsed, remaining, weaveLock, actionLock)", end)
