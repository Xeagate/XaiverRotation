from pathlib import Path
import unittest


class LiveTargetModeWiring(unittest.TestCase):
    def test_auto_syncs_the_hard_target_before_submission_and_manual_only_follows(self):
        d = Path(__file__).parents[2] / "src/DalamudPlugin"
        driver = (d / "PvE/CombatAutoRotation.cs").read_text()
        selector = (d / "PvE/XaiverTargetSelector.cs").read_text()
        self.assertIn("XaiverTargetSelector.Select(actor, XaiverTargetPriority.Manual, session.Target)", driver)
        self.assertIn("XaiverTargetSelector.Select(actor, Plugin.AutoTargetPriority, session.Target, dragonLine, area)", driver)
        self.assertIn("session = session with { Target = target.GameObjectId };", driver)
        self.assertIn("executor.Update(actor, target)", driver)
        self.assertIn("XaiverPveAdapterKind.Machinist => machinist", driver)
        self.assertIn("XaiverPveAdapterKind.Ranged => ranged", driver)
        self.assertNotIn("Plugin.TargetManager.Target =", selector)
        self.assertEqual(driver.count("Plugin.TargetManager.Target = target;"), 1)
        sync = driver.split("if (XaiverAutoTargetSync.NeedsHardTarget(", 1)[1]
        self.assertLess(sync.index("Plugin.TargetManager.Target = target;"), sync.index("executor.Update(actor, target)"))
        self.assertIn("if (Plugin.TargetManager.Target?.GameObjectId != target.GameObjectId)", sync)
        self.assertIn("waitingForTarget = true;", sync)
        self.assertLess(driver.index("if (timelineOwnsActions)"), driver.index("NeedsHardTarget("))
        self.assertIn("StatusFlags.InCombat", selector)

    def test_last_overheat_gcd_does_not_get_extra_weave_after_buff_falls_off(self):
        d = Path(__file__).parents[2] / "src/DalamudPlugin"
        machinist = (d / "PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("shortAcceptedCycle || XaiverWeaveBudget.IsShortCycle(cycle)", machinist)
        self.assertLess(machinist.index('TryUse(manager, "Heat Blast", "Blazing Shot", targetId)'),
                        machinist.index("shortAcceptedCycle = true;"))
        self.assertIn("XaiverWeaveBudget.CanFitTwo(remaining)", machinist)
        self.assertIn("weavesUsed++;", machinist)
