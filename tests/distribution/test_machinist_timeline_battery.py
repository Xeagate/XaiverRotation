import unittest
from pathlib import Path


class MachinistTimelineBattery(unittest.TestCase):
    def test_scripted_actions_share_battery_guard_without_gating_items_or_other_jobs(self):
        source = (Path(__file__).parents[2] / "src/DalamudPlugin/XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        submit = source.split("private unsafe bool SubmitNative", 1)[1].split("PreflightFinding", 1)[0]
        prior = submit.split("manager->UseAction(", 1)[0]
        self.assertIn("type == ActionType.Action", prior)
        self.assertIn("player.ClassJob.RowId == 31", prior)
        self.assertIn("Plugin.JobGauges.Get<MCHGauge>().Battery", prior)
        self.assertIn("manager->Combo.Timer", prior)
        self.assertIn("manager->Combo.Action", prior)
        self.assertIn("WouldOverflowBattery(battery, id, timer, previous)", prior)
        self.assertIn("WouldOverflowBattery(battery, manager->GetAdjustedActionId(id), timer, previous)", prior)
        self.assertIn("return Block(XaiverTimelineJournalState.InvalidCondition", prior)
