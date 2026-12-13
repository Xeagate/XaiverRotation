import re
import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class LimitedJobPilotWiring(unittest.TestCase):
    def test_only_current_engaged_manual_target_can_reach_the_sender(self):
        src = (PLUGIN / "PvE" / "LimitedJobCombatPilot.cs").read_text(encoding="utf-8")
        arm = src.split("internal bool TryArm", 1)[1].split("internal void Stop", 1)[0]
        frame = src.split("internal unsafe void Update", 1)[1]
        self.assertIn("XaiverLimitedJobPilot.AllowsTerritory(current.Territory)", arm)
        for stage in (arm, frame):
            self.assertIn("XaiverPveTarget.TryObserve", stage)
            self.assertIn("!XaiverTargetSelector.CanContinueAuto(actor, target)", stage)
            self.assertIn("Plugin.TargetManager.Target?.GameObjectId", stage)
        self.assertIn("current != run", frame)
        self.assertNotRegex(src, r"TargetManager\.Target\s*=(?!=)")
        sender = frame.index("manager->UseAction(")
        self.assertEqual(len(re.findall(r"->UseAction(?:Location)?\(", frame)), 1)
        for gate in ("manager->ActionQueued", "Plugin.WaitingForActionConfirmation", 
                     "manager->GetActionStatus", "GetActionInRangeOrLoS",
                     "Plugin.TrainingBlocksSubmission", "var recipient = IsSelf(choice) ? actor.GameObjectId : run.Target"):
            self.assertLess(frame.index(gate), sender)
        self.assertIn("!Plugin.IsTraining", src)

    def test_other_senders_are_mutually_exclusive_with_the_pilot(self):
        src = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        gate = src.split("if (limitedJobPilot.IsArmed)", 1)[1].split("if (!autoRotation.IsEnabled)", 1)[0]
        self.assertIn("autoRotation.IsEnabled || TimelinePlayback.IsArmed || TimelineExecutor.Active", gate)
        self.assertIn("limitedJobPilot.Stop()", gate)
        self.assertLess(gate.index("limitedJobPilot.Update(now)"), gate.index("return;"))


if __name__ == "__main__":
    unittest.main()
