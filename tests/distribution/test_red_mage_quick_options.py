import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text(encoding="utf-8")


class RedMageQuickOptions(unittest.TestCase):
    def test_only_new_melee_is_opted_out(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('choice = Exact("Resolution"', red)
        self.assertIn('choice = Exact("Scorch"', red)
        self.assertIn('After("Enchanted Zwerchhau", "Zwerchhau", 2)', red)
        self.assertIn('After("Enchanted Riposte", "Riposte", 1)', red)
        self.assertIn('comboStage is null && !noRedMelee', red)
        self.assertIn("prepareManafication = !noRedMelee", red)

    def test_native_finisher_roots_and_bounded_recovery(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('Exact("Verflare", thunderRank, "Verthunder", "Verthunder II")', red)
        self.assertIn('Exact("Verholy", aeroRank, "Veraero", "Veraero II")', red)
        self.assertIn("redBlockedComboUntil = now + 1500", red)
        self.assertIn("now >= redBlockedComboUntil", red)

    def test_instant_setup_is_not_spent_on_filler_when_long_spell_is_ready(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('choice = Instant(RankedEnemy(areaRank, "Scatter"));', red)
        self.assertNotIn('areaRank is not null ? RankedEnemy(areaRank, "Scatter") : default', red)
        self.assertLess(red.index('var thunder = Instant'), red.index('if (!choice.Valid) choice = grand;'))
        self.assertIn('grandSeconds > 0 ? Exact("Grand Impact"', red)

    def test_embolden_wait_requires_same_native_ready_manafication_candidate(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertEqual(red.count('Around("Manafication")'), 1)
        self.assertIn('var manafication = prepareManafication ? Around("Manafication") : default;', red)
        self.assertIn('paidComboReady, swordplay && swordplayRange, manafication.Valid)', red)
        self.assertIn('choice = First(manafication,', red)
        self.assertIn('!holdEmbolden || noRedMelee ? embolden : default,', red)

    def test_all_quick_controls_respect_live_policies(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        for option in ("NoMelee", "NoFleche", "Swiftcast", "Opener", "NoAcceleration", "SpendResources", "Corps"):
            self.assertIn(f"XaiverRedMageQuickOption.{option}", red)
        self.assertIn("XaiverRedMageQuickPolicy.MayCloseGap", red)
        self.assertIn('(target.StatusFlags & StatusFlags.InCombat) != 0', red)
        self.assertIn('Ready(m, enemy, "Corps-a-corps", stationary, [], charged: true)', red)
        self.assertIn("XaiverRedMageQuickPolicy.CanSetupInstant", red)
        self.assertIn("redPullStartedAt >= 0", red)
        self.assertNotIn("UseAction", red)
