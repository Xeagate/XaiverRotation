"""Actual tank sender: native-owned early GCD, not a recast bypass or repeated retry."""
from pathlib import Path
import unittest
PVE=Path(__file__).resolve().parents[2]/'src/DalamudPlugin/PvE'
class DrkPrequeue(unittest.TestCase):
    def test_early_gcd_partition_and_native_guard(self):
        s=(PVE/'TankAutoRotation.cs').read_text()
        gate=s.split('bool earlyGcd =',1)[1].split('gcd |= earlyGcd || ordinaryEarly;',1)[0]
        for x in ('!gcd','!earlyDrkGcd.Attempted','!mitigationOnly','job == XaiverTankJob.DarkKnight','actor.Level == 70','!Plugin.TimelinePlayback.IsArmed','!Plugin.TimelinePlayback.IsAutoFollowEnabled','!Plugin.TimelineExecutor.Active','XaiverDrkNativeGcdQueue.InWindow'):
            self.assertIn(x,gate)
        self.assertIn('var weave = !gcd &&',s)
        self.assertIn('earlyDrkGcd.Reset();',s)
        self.assertIn('if (earlyGcd || ordinaryEarly) return; // Native queue denial',s)
        submit=s.split('private unsafe bool Submit(',1)[1]
        self.assertLess(submit.index('XaiverDrkNativeGcdQueue.Ready'),submit.index('manager->UseAction('))
        self.assertLess(submit.index('earlyDrkGcd.TryMark()'),submit.index('manager->UseAction('))
        self.assertIn('queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record',submit)
        self.assertIn('queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) weavesUsed = 0',submit)
        self.assertIn('queueVisibleTarget',submit)
        read=(PVE/'XaiverDrkNativeGcdQueue.cs').read_text()
        self.assertIn('XaiverGcdQueueTiming.InWindow(cycle, elapsed, aheadSeconds)',read)
        self.assertIn('specific >= 0 && specific != shared',read)
        self.assertIn('GetActionStatus(ActionType.Action, row, target, false) == 0',read)
        self.assertNotIn('->UseAction(',read)
