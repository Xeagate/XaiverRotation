import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class MonkMeditationTests(unittest.TestCase):
    def test_monk_spends_a_free_gcd_only_after_ranged_checks(self):
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        handling = melee.split("case 20: // Monk:", 1)[1].split("ActionChoice SelectMonkGcd", 1)[0]
        self.assertLess(handling.index("var farFire = MonkFireReply()"), handling.index("XaiverMonkMeditation.CanMeditate"))
        self.assertIn('Around("Steeled Meditation", "Forbidden Meditation")', handling)
        self.assertIn("monk.Chakra, distance, area, action.IsValid", handling)
        self.assertIn("never record it as a form/weapon combo step", handling)

    def test_auto_can_charge_on_selected_distant_hostile_without_retargeting(self):
        driver = (ROOT / "PvE/CombatAutoRotation.cs").read_text()
        fallback = driver.split("private IBattleNpc? SelectedDistantMonkTarget", 1)[1].split("public void Update", 1)[0]
        self.assertIn("Plugin.TargetManager.Target is not IBattleNpc target", fallback)
        self.assertIn("!XaiverPveTarget.IsAttackable(target)", fallback)
        self.assertIn("armed.Job != 20", fallback)
        self.assertIn("?? SelectedDistantMonkTarget(actor)", driver)
        self.assertIn("melee.Update(actor, distantMonkTarget); // No retarget", driver)
