import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
MCH=(ROOT/"src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
NATIVE=(ROOT/"src/DalamudPlugin/PvE/XaiverMachinistLowHeatNative.cs").read_text()
POLICY=(ROOT/"src/RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistLivePolicy.cs").read_text()
class MchLowHeat(unittest.TestCase):
    def test_only_bounded_low_sync_fallback(self):
        route=MCH.split("private unsafe bool TryWeave",1)[1].split("private bool FullMetalEnabled",1)[0]
        self.assertIn("level is >= 30 and < 35",route)
        self.assertLess(route.rindex("if (canHypercharge && TryStartHypercharge"),route.index("TryStartLowLevelHypercharge"))
        self.assertLess(route.rindex("TryDeployRobot"),route.index("TryStartLowLevelHypercharge"))
        self.assertIn("now >= reassemblePendingUntil",route)
        self.assertIn("level >= 35 && !overheated",POLICY)
        self.assertIn("if (level < 35) return false;",MCH.split("private bool HasEnabledOverheatShot",1)[1])
    def test_native_gate_existing_sender_and_no_forecast(self):
        route=MCH.split("private unsafe bool TryStartLowLevelHypercharge",1)[1].split("internal unsafe bool SubmitCountdownReassemble",1)[0]
        self.assertIn("if (!Gate()) return false;",route)
        self.assertIn('if (!Gate() || !SubmitAction(manager,row,"Hypercharge",NoExplicitTarget))',route)
        self.assertIn("lowHeatBackoff.Record(row,targetId,now)",route)
        self.assertIn("hyperchargePendingUntil = now + StatusConfirmationMilliseconds;",route)
        self.assertIn("Plugin.TimelinePlayback.IsArmed",NATIVE)
        self.assertIn("manager->GetActionStatus(ActionType.Action, Row, Self)",NATIVE)
        self.assertIn("manager->GetActionStatus(ActionType.Action,candidate,enemyId,false)",NATIVE)
        self.assertNotIn("UseAction(",NATIVE)
        self.assertNotIn('"Heat Blast"',NATIVE)
