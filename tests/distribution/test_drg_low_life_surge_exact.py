import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SRC=(ROOT/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
NATIVE=(ROOT/"src/DalamudPlugin/PvE/XaiverDragoonLowLifeSurgeNative.cs").read_text()
class DrgLowLifeSurge(unittest.TestCase):
    def test_preserve_original_priority_and_scope(self):
        drg=SRC.split("case 22: // Dragoon",1)[1].split("case 30: // Ninja",1)[0]
        self.assertIn("actor.Level is >= 6 and < 26",drg)
        self.assertIn("nextDragoonGcd.Id == XaiverDragoonLowLifeSurgePolicy.Vorpal",drg)
        self.assertLess(drg.index("XaiverDragoonPolicy.MayUseLifeSurge(nextLifeSurgeWeaponskill"),drg.index("lowSurge,"))
        self.assertIn("selectedLowDragoonSurge = lowSurge.Id",drg)
        self.assertIn("selectedLowDragoonSurge) lowDragoonSurgePendingUntil = now + 1500",SRC)
        self.assertIn("lowDragoonSurgeBackoff.Record(XaiverDragoonLowLifeSurgePolicy.LifeSurge,enemy,now)",SRC)
    def test_existing_sender_and_native_gate(self):
        self.assertIn("XaiverDragoonLowLifeSurgeNative.CanUse(m,rows,actor.GameObjectId,enemy,actor.Level",SRC)
        self.assertIn("!Plugin.TimelineExecutor.Active && !Plugin.TimelinePlayback.IsArmed",NATIVE)
        self.assertIn("manager->GetActionStatus(ActionType.Action,Vorpal,enemyId,false)==0",NATIVE)
        self.assertIn("manager->GetActionStatus(ActionType.Action,Life,Self)==0",NATIVE)
        self.assertNotIn("UseAction(",NATIVE)
