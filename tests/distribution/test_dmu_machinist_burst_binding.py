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


if __name__ == "__main__":
    unittest.main()
