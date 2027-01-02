from pathlib import Path
import unittest


class LiveTargetModeWiring(unittest.TestCase):
    def test_same_native_return_uses_only_single_current_session_receipt(self):
        d = Path(__file__).parents[2] / "src/DalamudPlugin"
        driver = (d / "PvE/CombatAutoRotation.cs").read_text()
        selector = (d / "PvE/XaiverTargetSelector.cs").read_text()
        block = driver.split("var returningReceipt = initialTarget.ReturnableNativeLoss;",1)[1].split("var needsSoftTarget",1)[0]
        self.assertIn("liveAuto && inCombat && alive && selected is null && session.IsValid",block)
        self.assertIn("returningReceipt == session.Target",block)
        self.assertIn("Plugin.ObjectTable.SearchById(session.Target)",block)
        self.assertIn("Plugin.TargetManager.Target = returning;",block)
        self.assertLess(block.index("initialTarget.TryTakeVisibleSelection("),block.index("Plugin.TargetManager.Target = returning;"))
        self.assertIn("Plugin.TargetManager.Target?.GameObjectId == returning.GameObjectId",block)
        self.assertIn("initialTarget.ObserveSelected(returning.GameObjectId, eligible: true)",block)
        method = selector.split("internal static bool CanRecoverNativeReturn",1)[1].split("private static bool EligibleHostileInRange",1)[0]
        self.assertIn("XaiverTargetRanking.IsNoTarget(Plugin.TargetManager.Target?.GameObjectId ?? 0)",method)
        self.assertIn("XaiverTargetRanking.IsNoTarget(enemy.TargetObjectId)",method)
        self.assertIn("EligibleHostileInRange(actor, enemy)",method)
        self.assertNotIn("CanRecoverNativeReturn", (d / "PvE/XaiverOffensiveAoeGuard.cs").read_text())
        self.assertNotIn("CanRecoverNativeReturn", (d / "PvE/XaiverJobUtilityWeave.cs").read_text())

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
        self.assertEqual(driver.count("Plugin.TargetManager.Target = firstAutomatic;"), 1)
        sync = driver.split("if (liveAuto && !visibleRangedOnly && (initialTarget.Pending || needsSoftTarget))", 1)[1]
        self.assertLess(sync.index("initialTarget.TryTakeVisibleSelection("), sync.index("Plugin.TargetManager.Target = firstAutomatic;"))
        self.assertLess(sync.index("Plugin.TargetManager.Target = firstAutomatic;"), sync.index("executor.Update(actor, target)"))
        self.assertLess(driver.index("if (timelineOwnsActions)"), driver.index("initialTarget.TryTakeVisibleSelection("))
        self.assertIn("initialTarget.ObserveSelected(visibleId, eligibleSelection, confirmedSelectionLoss)", driver)
        self.assertIn("initialTarget.ObserveSelected(selected.GameObjectId, eligible: true)", driver)
        self.assertIn("CanKeepVisible(nowEnemy)", sync)
        self.assertLess(sync.index("initialTarget.ObserveSelected(nowEnemy.GameObjectId, eligible: true)"),
                        sync.index("Plugin.TargetManager.Target = firstAutomatic;"))
        self.assertIn("XaiverTargetSelector.ObserveSelectionLoss(actor, initialTarget.SelectionLossSubject, visibleId)", driver)
        self.assertIn("if (!selectionWasPending && initialTarget.Pending)", driver)
        self.assertIn("session.IsValid &&", driver)
        self.assertIn("XaiverTargetSelector.CanKeepObservedVisible(actor, enemy, initialTarget.PreviouslyEligibleSelection, session.Target)", driver)
        self.assertIn("CanKeepVisible(selected)", driver)
        self.assertIn("XaiverTargetRanking.IsNoTarget(enemy.TargetObjectId)", selector)
        self.assertNotIn("CanKeepObservedVisible", (d / "PvE/XaiverOffensiveAoeGuard.cs").read_text())
        self.assertNotIn("CanKeepObservedVisible", (d / "PvE/XaiverJobUtilityWeave.cs").read_text())
        self.assertIn("XaiverTargetSelector.CanContinueAuto(actor, candidate)", driver)
        self.assertIn("XaiverTargetSelector.CanContinueAuto(actor, automaticCandidate)", driver)
        self.assertEqual(2, driver.count("initialTarget.ModeChanged("))
        self.assertIn("if (!AutomaticTargeting) return;", driver)
        self.assertIn("if (needsSoftTarget && selected is null && candidateValid)", sync)
        self.assertIn("selected = automaticCandidate;", sync)
        self.assertIn("activeEnemy = selected;", sync)
        self.assertIn("allowInitialSelection: false", (d / "XaiverTimelineExecutor.cs").read_text())
        self.assertIn("StatusFlags.InCombat", selector)

    def test_last_overheat_gcd_does_not_get_extra_weave_after_buff_falls_off(self):
        d = Path(__file__).parents[2] / "src/DalamudPlugin"
        machinist = (d / "PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("shortAcceptedCycle || XaiverWeaveBudget.IsShortCycle(cycle)", machinist)
        self.assertLess(machinist.index('TryUse(manager, "Heat Blast", "Blazing Shot", targetId)'),
                        machinist.index("shortAcceptedCycle = true;"))
        self.assertIn("XaiverWeaveBudget.CanFitTwo(remaining)", machinist)
        self.assertIn("weavesUsed++;", machinist)
