import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class ReaperSoulsowTests(unittest.TestCase):
    def test_enabled_out_of_combat_buff_check_can_only_prepare_the_self_action(self):
        prep = (ROOT / "PvE/ReaperPreparation.cs").read_text()
        self.assertIn("reset.CanPrepare(actor.GameObjectId, Plugin.ClientState.TerritoryType", prep)
        self.assertIn("status.StatusId == XaiverReaperSoulsowReset.Status", prep)
        self.assertNotIn("autoRotation.IsEnabled", prep)
        self.assertIn("Plugin.WaitingForActionConfirmation(manager, now)", prep)
        self.assertIn("Plugin.Condition[ConditionFlag.InCombat]", prep)
        self.assertIn("Plugin.TimelinePlayback.IsArmed", prep)
        self.assertIn("manager->GetAdjustedActionId(row) != row", prep)
        self.assertIn("manager->UseAction(ActionType.Action, row, Self)", prep)
        self.assertNotIn("TargetManager.Target =", prep)
        self.assertNotIn("StartRotation(", prep)
        self.assertEqual(prep.count("->UseAction("), 1)
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertLess(plugin.index("reaperPreparation.Observe("), plugin.index("if (wiped && !pvp)"))
        self.assertIn('SoulsowReset, "自動播魂種"', (ROOT / "JobCombatOptionsWindow.cs").read_text())
