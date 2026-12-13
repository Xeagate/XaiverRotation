import unittest
from pathlib import Path


class MachinistComboTests(unittest.TestCase):
    def test_normal_filler_preserves_native_combo_on_rejection(self):
        src = (Path(__file__).resolve().parents[2] /
               "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        filler = src.split("if (XaiverMachinistLivePolicy.PreferAreaFiller(", 1)[1].split(
            "private unsafe bool TryHeatBridge(", 1)[0]
        start = filler.index("XaiverMachinistFiller.Next(level, manager->Combo.Timer, manager->Combo.Action,")
        continuation = filler.index("if (TryUse(manager, root, upgrade, targetId)) return;")
        guard = filler.index("if (!XaiverMachinistFiller.CanRestartAfterRejection(")
        starter = filler.index('TryUse(manager, "Split Shot", "Heated Split Shot", targetId)')
        self.assertLess(start, continuation)
        self.assertLess(continuation, guard)
        self.assertLess(guard, starter)
        self.assertIn("XaiverTimelineJobControls.EffectiveSkill(31, row,", filler[continuation:guard])
        self.assertIn("return;", filler[guard:starter])
        self.assertEqual(1, filler.count('TryUse(manager, "Split Shot"'))
