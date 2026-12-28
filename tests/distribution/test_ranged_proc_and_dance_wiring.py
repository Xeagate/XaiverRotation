from pathlib import Path
import unittest


class RangedProcAndDanceWiring(unittest.TestCase):
    def setUp(self):
        self.source = (
            Path(__file__).parents[2] / "src/DalamudPlugin/PvE/RangedLivePreview.cs"
        ).read_text()

    def test_bard_range_proc_includes_synced_upgrade_family(self):
        self.assertIn('Add(XaiverBardAction.AreaProc, "Wide Volley", "Shadowbite");', self.source)
        self.assertIn('(Bard, 36974) => "Wide Volley"', self.source)
        self.assertIn('if (TryReady(manager, actions, destination, charged, names)', self.source)
        self.assertIn('IsCandidateReady(manager, adjusted, aim, charged)', self.source)
        self.assertIn('var nativeStatus = manager->GetActionStatus(ActionType.Action, row, target);', self.source)
        self.assertIn('if (nativeStatus == 0 || charged && manager->GetCurrentCharges(row) > 0 &&', self.source)
        labels = (Path(__file__).parents[2] / "src/DalamudPlugin/UiZhTw.cs").read_text()
        self.assertIn('["Wide Volley"] = "廣域群射"', labels)

    def test_dancer_only_applies_finish_distance_after_known_completed_dance(self):
        active_dance = self.source.split('if (gauge.IsDancing)', 1)[1].split(
            'var labels = new Dictionary<XaiverDancerAction, Candidate>();', 1
        )[0]
        prefix, live_finish = active_dance.split('var finish = FindAdjustedFinish', 1)
        finish, steps = live_finish.split('var next = (uint)gauge.NextStep;', 1)
        self.assertNotIn('distance', prefix)
        self.assertIn('manager->ActionQueued', prefix)
        self.assertIn('MayFinishDance(result.Name, gauge.CompletedSteps)', finish)
        self.assertIn('TargetInDanceFinishRange(distance)', finish)
        self.assertIn('return;', finish)
        self.assertIn('FindVerifiedStep(manager, next, name)', steps)
        self.assertNotIn('distance', steps)
        self.assertIn('ConditionFlag.InCombat', self.source)


if __name__ == '__main__':
    unittest.main()
