from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
def src(s): return (ROOT/s).read_text(encoding="utf-8")

class PullDefenseWiring(unittest.TestCase):
    def test_default_and_same_total_control(self):
        config=src("src/DalamudPlugin/Configuration.cs")
        policy=src("src/RotationEngine/PvE/XaiverTankPullDefense.cs")
        native=src("src/DalamudPlugin/PvE/XaiverTankPullDefenseNative.cs")
        weave=src("src/DalamudPlugin/PvE/XaiverTankDefenseWeave.cs")
        self.assertIn("Default => new(true,2,100)",policy)
        self.assertIn("Valid ? this : Disabled",policy)
        self.assertIn("saved.Normalize():XaiverTankPullDefenseOptions.Default",config)
        self.assertIn("cfg?.AutoTankDefenseJobs?.Contains(job)!=true",native)
        self.assertIn("TrashPressure(attackers, actor.CurrentHp, actor.MaxHp) || earlierPull",weave)
        self.assertIn("!XaiverTankDefensePolicy.OrdinaryTrashProtected(ActiveStatuses(actor))",weave)

    def test_native_evidence_is_readonly_and_timeline_independent(self):
        native=src("src/DalamudPlugin/PvE/XaiverTankPullDefenseNative.cs")
        self.assertIn("duty.ContentType.RowId!=2",native)
        self.assertIn("Plugin.PartyList.Length!=4",native)
        self.assertIn("enemy.TargetObjectId==actor.GameObjectId",native)
        self.assertIn("Plugin.TimelinePlayback.IsArmed",native)
        self.assertIn("enemy.NameId==541",native)
        for forbidden in ["UseAction(", "SetTarget(", "TankDefenseRaidwideIn(", "ConfirmedLocalTankbusterIn("]:
            self.assertNotIn(forbidden,native)
        rotation=src("src/DalamudPlugin/PvE/TankAutoRotation.cs")
        self.assertIn("pullProof:pullProof,pullSelected:rangedTargetlessDefense?0:target?.GameObjectId??0",rotation)
        self.assertIn("pullDefense.Reset()",rotation)
