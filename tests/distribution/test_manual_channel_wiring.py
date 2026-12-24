from pathlib import Path
import unittest

ROOT = Path(__file__).parents[2] / "src" / "DalamudPlugin"

class ManualChannelWiring(unittest.TestCase):
    def test_all_auto_routes_pause_before_any_new_action(self):
        s = (ROOT / "PvE" / "CombatAutoRotation.cs").read_text()
        update = s.split("public void Update(bool timelineOwnsActions", 1)[1]
        self.assertEqual(update.count("PreserveManualChannel(actor, now)"), 2)
        first, second = [i for i in range(len(update)) if update.startswith("PreserveManualChannel(actor, now)",i)]
        self.assertLess(first, update.index("TryMachinistCountdownReassemble"))
        self.assertLess(first, update.index("TrySelectedPull(actor,"))
        self.assertLess(second, update.index("var selected = XaiverTargetSelector.Select"))
        self.assertIn("Plugin.IsTraining || !XaiverManualChannel.Active(actor)", s)

    def test_timeline_submission_waits_without_sending_or_cancelling(self):
        s = (ROOT / "XaiverTimelineExecutor.cs").read_text()
        submit = s.split("private unsafe bool Submit(IPlayerCharacter",1)[1]
        self.assertLess(submit.index("XaiverManualChannel.Active(player)"), submit.index("step.Kind == XaiverOpenerActionKind.Item"))
        self.assertIn("XaiverTimelineJournalState.ClientBusy", submit)
