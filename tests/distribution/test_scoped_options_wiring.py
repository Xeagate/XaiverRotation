import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class ScopedOptionsWiringTests(unittest.TestCase):
    def read(self, path):
        return (PLUGIN / path).read_text(encoding="utf-8")

    def test_utility_selection_uses_native_cast_and_ready_flags(self):
        helper = self.read("PvE/XaiverJobUtilityWeave.cs")
        self.assertIn("enemy.IsCasting, enemy.IsCastInterruptible", helper)
        self.assertIn("HasInterruptSubmissionWindow(enemy.CurrentCastTime, enemy.TotalCastTime)", helper)
        self.assertIn("NeedsSelfProtection(actor.CurrentHp, actor.MaxHp)", helper)
        self.assertIn("GetActionStatus", helper)
        self.assertNotIn("->UseAction(", helper)
        for name in ("Tank", "Melee", "Ranged", "Machinist"):
            adapter = self.read(f"PvE/{name}AutoRotation.cs")
            self.assertIn("XaiverJobUtilityWeave.Find(", adapter)
            self.assertIn("Plugin.TrainingBlocksSubmission", adapter)

    def test_interrupt_scan_and_targetless_hard_interrupt_keep_owner_and_safety(self):
        helper = self.read("PvE/XaiverJobUtilityWeave.cs")
        dispatch = self.read("PvE/CombatAutoRotation.cs")
        recovery = self.read("PvE/XaiverTargetlessInterruptRecovery.cs")
        self.assertIn("XaiverTargetSelector.CanContinueAuto(actor, enemy)", helper)
        self.assertIn("XaiverNativeHostileRange.Allows", helper)
        self.assertNotIn("TargetManager.Target =", helper)
        self.assertNotIn("TargetManager.Target =", recovery)
        self.assertLess(dispatch.index("if (timelineOwnsActions)"), dispatch.index("targetlessInterrupt.TryUse"))
        self.assertLess(dispatch.index("if (alive && PreserveManualChannel(actor, now)) return;"), dispatch.index("targetlessInterrupt.TryUse"))
        self.assertIn("if (selected is null && alive && !Plugin.IsTraining)", dispatch)
        for check in ("Plugin.TimelineExecutor.Active", "role.Row is not (7538 or 7551)",
                      "manager->ActionQueued", "TrainingBlocksSubmission", "manager->GetActionStatus",
                      "XaiverTargetSelector.CanContinueAuto", "XaiverJobUtilityWeave.CanInterrupt"):
            self.assertIn(check, recovery)
        self.assertLess(recovery.index("TrainingBlocksSubmission"), recovery.index("manager->UseAction"))
        self.assertLess(recovery.index("manager->UseAction"), recovery.index("Plugin.Trace.Accepted"))

    def test_explicit_timeline_only_bypasses_hold_burst(self):
        plugin = self.read("Plugin.cs")
        explicit = self.read("XaiverTimelineExecutor.cs")
        self.assertLess(plugin.index("XaiverSkillSwitches.Allows(disabled"), plugin.index("XaiverJobCombatOptions.HoldsBurst("))
        self.assertIn("automaticBurst: false", explicit)
        self.assertIn("!AllowsActionForm", explicit)
        self.assertIn("Plugin.TrainingBlocksSubmission", explicit)
