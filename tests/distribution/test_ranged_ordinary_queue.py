from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
class RangedOrdinaryQueue(unittest.TestCase):
    def test_open_before_sampling_but_after_committed_dance(self):
        s=(ROOT/'src/DalamudPlugin/PvE/RangedLivePreview.cs').read_text()
        bard=s[s.index('private unsafe void ReadBard'):s.index('private unsafe void ReadDancer')]
        dnc=s[s.index('private unsafe void ReadDancer'):s.index('private Dictionary<string, uint> Catalog')]
        self.assertLess(bard.index('GetWindow(manager'),bard.index('Add(XaiverBardAction.SingleFiller'))
        self.assertLess(dnc.index('if (gauge.IsDancing)'),dnc.index('GetWindow(manager'))
        self.assertLess(dnc.index('GetWindow(manager'),dnc.index('Add(XaiverDancerAction.SingleCombo'))
    def test_projection_not_used_in_actual_sender(self):
        live=(ROOT/'src/DalamudPlugin/PvE/RangedLivePreview.cs').read_text()
        use=(ROOT/'src/DalamudPlugin/PvE/RangedAutoRotation.cs').read_text()
        shared=(ROOT/'src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text()
        sender=use[use.index('private unsafe bool Submit('):]
        self.assertNotIn('RangedSelectionReady',sender)
        self.assertIn('RangedLivePreview.IsCandidateReady',sender)
        self.assertLess(sender.index('XaiverOrdinaryGcdQueue.TrySubmit'),sender.index('manager->UseAction'))
        readiness=live[live.index('internal static unsafe bool IsCandidateReady'):live.index('internal static unsafe bool ExactTechnicalPreparationReady')]
        self.assertNotIn('RangedSelectionReady',readiness)
        projection=shared[shared.index('internal static unsafe bool RangedSelectionReady'):shared.index('internal static unsafe bool TrySubmit')]
        self.assertNotIn('UseAction(',projection)
        self.assertNotIn('TryMark(',projection)
        self.assertIn('GetActionStatus(ActionType.Action, row, target, false)',projection)
        self.assertIn('detail->IsActive',projection)
        self.assertIn('!MatchesScope(f, actor)',projection)
        self.assertIn('f.ActorJob',projection)
        self.assertIn('f.ActorLevel',projection)
        self.assertIn('RangedOrdinaryRow(actor.ClassJob.RowId, row)',shared)
        self.assertIn('!OrdinaryKey(key)',shared)
if __name__=='__main__':unittest.main()
