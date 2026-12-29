from pathlib import Path
import unittest


class ChargedToolHorizon(unittest.TestCase):
    def test_charged_drill_can_forecast_without_weakening_the_actual_gate(self):
        root = Path(__file__).resolve().parents[2]
        source = (root / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        forecast = source.split("private unsafe bool IsToolReady(", 1)[1].split("private static unsafe bool IsToolGroupReady", 1)[0]
        self.assertIn("GetActionStatus(ActionType.Action, action, targetId, false) != 0", forecast)
        self.assertIn("XaiverMachinistToolChargeNative.TryRead", forecast)
        self.assertIn("if (current > 0) return true", forecast)
        self.assertIn("ReadWeaponToolRecast(manager, action, interval)", forecast)
        self.assertIn("ChargedDrillRefillsBeforeGcd(refill, secondsUntilGcd)", forecast)
        submission = source.split("private unsafe bool TryUse(", 1)[1]
        self.assertIn("GetActionStatus", submission)
        self.assertIn("UseAction(", submission)
        self.assertIn("XaiverMachinistToolChargeNative.HasUsableCharge", submission)
        queue = (root / "src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs").read_text()
        self.assertIn("actor.ClassJob.RowId == 31", queue)
        self.assertIn("XaiverMachinistToolChargeNative.HasUsableCharge", queue)
        self.assertLess(queue.index("if (machinistTool && !XaiverMachinistToolChargeNative.HasUsableCharge"),
                        queue.index("if (specific >= 0 && specific != shared)"))
        teaching = (root / "src/DalamudPlugin/XaiverTeachingForecast.cs").read_text()
        self.assertLess(teaching.index("if (machinistTool &&"), teaching.index("if (specific >= 0 && specific != sharedGroup)"))
        self.assertIn("GetActionStatus(ActionType.Action, row, target, false) == 0", queue)
        self.assertIn("f.Receipt.TryMark()", queue)
        self.assertIn("XaiverNativeHostileRange.OrdinaryGcdAllows", queue)
