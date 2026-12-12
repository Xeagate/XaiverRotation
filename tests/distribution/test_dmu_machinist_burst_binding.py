from pathlib import Path
import unittest


class DmuMachinistBurstBinding(unittest.TestCase):
    ROOT = Path(__file__).resolve().parents[2]

    def test_auto_and_both_authored_paths_share_the_runtime_gate(self):
        plugin = (self.ROOT / "src/DalamudPlugin/Plugin.cs").read_text(encoding="utf-8")
        mow = (self.ROOT / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        executor = (self.ROOT / "src/DalamudPlugin/XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        frame = plugin.split("private void UpdateRuntime", 1)[1].split("private static void DropDmuBurstCues", 1)[0]
        self.assertLess(frame.index("XaiverDmuBurstObservation.Update(now, wiped || recommenced || dutyDone)"),
                        frame.index("TimelineExecutor.TryLiveSkill("))
        normal = frame.rsplit("XaiverTimelineObservation.Update", 1)[1]
        self.assertLess(normal.index("DropDmuBurstCues();"), normal.index("TimelineExecutor.TryLiveSkill("))
        self.assertIn("Gate.BlocksStart(31, 17209, targetId)", mow)
        weave = mow.split("private unsafe bool TryWeave", 1)[1].split("private unsafe bool TryApplyWildfire", 1)[0]
        self.assertLess(weave.index("var canWildfire = !XaiverDmuBurstObservation.Gate.BlocksStart(31, 2878, targetId)"),
                        weave.index("var pairedNativeReady = recurringWindow && canWildfire"))
        apply = mow.split("private unsafe bool TryApplyWildfire", 1)[1].split("private unsafe", 1)[0]
        self.assertLess(apply.index("Gate.BlocksStart(31, 2878, targetId)"), apply.index("TryUse("))
        self.assertIn("Gate.CanAlignReturnQueen(targetId, gauge.Battery, partyBuffSeconds)", mow)
        self.assertIn("Gate.ObserveConfirmedQueenSpend(targetId)", mow)
        live = executor.split("internal unsafe bool TryLiveSkill", 1)[1].split("private unsafe bool Submit", 1)[0]
        self.assertLess(live.index("Gate.BlocksStart(cue.Job, cue.ActionId"),
                        live.index("if (!Submit(player"))
        self.assertIn("step => !DmuBlocksOpener", executor)

    def test_read_only_traces_follow_observation_and_accepted_submission(self):
        repo = self.ROOT
        rotation = (repo / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        observation = (repo / "src/DalamudPlugin/XaiverDmuBurstObservation.cs").read_text()
        self.assertLess(rotation.index("ReadOwnStatus(target, player.EntityId, WildfireStatus)"),
                        rotation.index("XaiverDmuBurstObservation.ObserveOwnWildfire"))
        medicine = rotation.split("private unsafe bool TryBurstMedicine", 1)[1].split("private unsafe", 1)[0]
        self.assertLess(medicine.index("manager->UseAction"), medicine.index("RecordNativeAcceptance"))
        self.assertNotIn("UseAction", observation)
        self.assertNotIn("XaiverDmuMachinistMedicinePolicy", rotation)
        self.assertNotIn("WildfireDamage", observation)
        self.assertNotIn("MedicatedApplied", observation)

    def test_p2_observer_supplies_identity_health_and_targetability_to_shared_gate(self):
        observation = (self.ROOT / "src/DalamudPlugin/XaiverDmuBurstObservation.cs").read_text()
        gate = (self.ROOT / "src/RotationEngine/PvE/XaiverDmuMachinistBurstGate.cs").read_text()
        self.assertIn("0x4C32 or 0x4C34 or 0x4C35", observation)
        self.assertIn("npc.GameObjectId, npc.BaseId, npc.IsTargetable, defeated, cast, npc.CurrentHp, npc.MaxHp, npc.IsDead", observation)
        self.assertIn("Gate.Observe(territory, CollectionsMarshal.AsSpan(Actors), now)", observation)
        self.assertIn("ObserveP2ToP3(actors);", gate)
        self.assertIn("ObserveP1ToP2(actors);", gate)
        self.assertIn("ObserveP3ToP4(actors);", gate)
        self.assertIn("Gate.TracksP1Actor(npc.GameObjectId)", observation)
        self.assertIn("(HoldingP1ToP2 || HoldingP2ToP3 || HoldingP3ToP4 || Evidence", gate)


if __name__ == "__main__":
    unittest.main()
