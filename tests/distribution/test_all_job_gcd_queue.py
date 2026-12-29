from pathlib import Path
import unittest
PVE=Path(__file__).resolve().parents[2]/'src/DalamudPlugin/PvE'
class AllJobGcdQueue(unittest.TestCase):
    def test_every_native_adapter_opens_the_shared_lane_and_checks_actual_sender(self):
        for name in ('TankAutoRotation','MeleeAutoRotation','CasterAutoRotation','HealerAutoRotation','MachinistAutoRotation','RangedAutoRotation'):
            s=(PVE/(name+'.cs')).read_text()
            if name=='RangedAutoRotation':
                self.assertIn('XaiverOrdinaryGcdQueue.TryOpen', (PVE/'RangedLivePreview.cs').read_text())
            else:
                self.assertIn('XaiverOrdinaryGcdQueue.TryOpen',s,name)
            self.assertIn('XaiverOrdinaryGcdQueue.TrySubmit',s,name)
        controller=(PVE/'CombatAutoRotation.cs').read_text()
        self.assertLess(controller.index('XaiverOrdinaryGcdQueue.Begin'),controller.index('executor.Update(actor, target)'))
        self.assertIn('ordinaryGcdQueue.Reset()',controller)
        self.assertIn('XaiverOrdinaryGcdQueue.Ready',(PVE.parent/'XaiverTeachingForecast.cs').read_text())
        scope=(PVE/'XaiverOrdinaryGcdQueue.cs').read_text()
        for key in ('XaiverGcdQueueTiming.InWindow','Plugin.GcdQueueAheadSeconds','!Plugin.TimelinePlayback.IsArmed','GetActionStatus(ActionType.Action, row, target, false)','specific >= 0 && specific != shared','f.Receipt.TryMark()','data.ActionCategory.RowId is not (2 or 3)','OrdinaryKey(key)'):
            self.assertIn(key,scope)
        self.assertNotIn('->UseAction(',scope)
