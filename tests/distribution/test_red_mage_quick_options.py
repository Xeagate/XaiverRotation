import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text(encoding="utf-8")


class RedMageQuickOptions(unittest.TestCase):
    def test_only_new_melee_is_opted_out(self):
        red = SOURCE.split("            case 35:", 1)[1].split("            case 42:", 1)[0]
        self.assertIn('choice = First(To("Scorch","Resolution"), finish, manaFinisher)', red)
        self.assertIn('Prev("Enchanted Zwerchhau")', red)
        self.assertIn('Prev("Enchanted Riposte")', red)
        self.assertIn("else if (!noRedMelee && XaiverCasterLivePolicy.CanBeginRedMelee(", red)
        self.assertIn("prepareManafication = !noRedMelee", red)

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
