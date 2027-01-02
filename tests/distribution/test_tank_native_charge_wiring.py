import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")


class TankNativeChargeWiringTests(unittest.TestCase):
    def test_native_ready_first_partial_charge_still_validates_target(self):
        self.assertIn("var nativeReady = XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action.Id, target), action.Id) == 0;", SOURCE)
        self.assertIn("if (!nativeReady && (manager->GetCurrentCharges(action.Id) == 0 ||", SOURCE)
        self.assertIn("manager->GetActionStatus(ActionType.Action, action.Id, target, false) != 0", SOURCE)
        self.assertIn("else if (!nativeReady || manager->IsRecastTimerActive", SOURCE)

    def test_standard_readiness_does_not_infer_any_charge(self):
        self.assertNotIn("Math.Max(1, (int)manager->GetCurrentCharges(action.Id))", SOURCE)
        self.assertIn("Math.Max(0, (int)manager->GetCurrentCharges(action.Id))", SOURCE)
        self.assertIn("maximum is 1 or 2 && current >= 1 && current <= maximum", SOURCE)
        self.assertLess(SOURCE.index("if (charged && (Plugin.ObjectTable.LocalPlayer"), SOURCE.index("if (XaiverTeachingForecast.Ready(manager, action.Id, target))"))
        self.assertIn("if (action.Id is 52 or 25757 or 16146 &&", SOURCE)
        self.assertIn("(int)m->GetCurrentCharges(fang.Id), (int)ActionManager.GetMaxCharges(fang.Id, actor.Level)", SOURCE)
