import unittest
from pathlib import Path


class TankWindowTests(unittest.TestCase):
    def test_each_rule_in_its_own_live_lane(self):
        src = (Path(__file__).resolve().parents[2] /
               "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
        lanes = src.split("case XaiverTankJob.")
        for name, rule in (("Paladin", "SavePaladinFollowup"), ("Warrior", "TryWarriorPath"),
                           ("DarkKnight", "MakeBloodRoom"), ("Gunbreaker", "ProtectReignBeforeFang")):
            marker = "XaiverTankWindowPolicy." + rule + "("
            self.assertEqual(1, src.count(marker))
            self.assertTrue(any(part.startswith(name + ":") and marker in part for part in lanes))
        self.assertIn("if (saveFollow && Submit(m, follow)) return;", src)
        self.assertIn('TryWarriorPath(actor.Level, Prior("Maim")', src)
        self.assertIn('single = Ready("Storm\'s Path", singleTarget);', src)
        self.assertIn("m->GetActionStatus(ActionType.Action, generator.Id, Self, false) == 0", src)
        self.assertIn("if (spendBlood)", src)
        self.assertIn("if (!area && XaiverTankWindowPolicy.ProtectReignBeforeFang", src)
        self.assertLess(src.index("XaiverTankBurstPreparation.GunbreakerNativeCombo("),
                        src.index("XaiverTankWindowPolicy.ProtectReignBeforeFang("))
