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

    def test_explicit_timeline_only_bypasses_hold_burst(self):
        plugin = self.read("Plugin.cs")
        explicit = self.read("XaiverTimelineExecutor.cs")
        self.assertLess(plugin.index("XaiverSkillSwitches.Allows(disabled"), plugin.index("XaiverJobCombatOptions.HoldsBurst("))
        self.assertIn("automaticBurst: false", explicit)
        self.assertIn("!AllowsActionForm", explicit)
        self.assertIn("Plugin.TrainingBlocksSubmission", explicit)
