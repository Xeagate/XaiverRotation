from pathlib import Path
import unittest


class ChargedToolHorizon(unittest.TestCase):
    def test_charged_drill_can_forecast_without_weakening_the_actual_gate(self):
        root = Path(__file__).resolve().parents[2]
        source = (root / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        forecast = source.split("private unsafe bool IsToolReady(", 1)[1].split("private static unsafe bool IsToolGroupReady", 1)[0]
        self.assertIn("GetActionStatus(ActionType.Action, action, targetId, false) != 0", forecast)
        self.assertIn("manager->GetCurrentCharges(action) > 0", forecast)
        self.assertIn("ReadWeaponToolRecast(manager, action, interval)", forecast)
        self.assertIn("ChargedDrillRefillsBeforeGcd(refill, secondsUntilGcd)", forecast)
        submission = source.split("private unsafe bool TryUse(", 1)[1]
        self.assertIn("GetActionStatus", submission)
        self.assertIn("UseAction(", submission)
