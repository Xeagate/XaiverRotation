import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
class DrkDeliriumQueuePriority(unittest.TestCase):
    def read(self,path):
        return (ROOT/path).read_text(encoding='utf-8')
    def test_actual_driver_reserves_only_native_ready_free_morph(self):
        s=self.read('src/DalamudPlugin/PvE/TankAutoRotation.cs')
        lane=s.split('var ordinaryEarly =',1)[1].split('gcd |= earlyGcd || ordinaryEarly;',1)[0]
        self.assertIn('job != XaiverTankJob.DarkKnight || actor.Level != 70',lane)
        self.assertIn('!(job == XaiverTankJob.DarkKnight &&',lane)
        self.assertLess(lane.index('XaiverDrkDeliriumQueuePriority.ShouldWait'),lane.index('XaiverOrdinaryGcdQueue.TryOpen'))
        self.assertIn('ShouldWait(m,actor,target,near || outerPack,area,gcdReference',lane)
        h=self.read('src/DalamudPlugin/PvE/XaiverDrkDeliriumQueuePriority.cs')
        for term in ('actor.Level<96','XaiverGcdQueueTiming.InWindow','manager->GetAdjustedActionId(parent)',
                     'data.ClassJob.RowId!=0','data.IsPlayerAction ||','Plugin.AllowsSkill(parent,row)',
                     'XaiverNativeHostileRange.Allows(row,on)','manager->GetActionStatus(ActionType.Action,row,on,false)==0'):
            self.assertIn(term,h)
        self.assertNotIn('UseAction(',h)
        self.assertNotIn('TargetManager.Target =',h)
        self.assertIn('Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)',s)
    def test_free_priority_and_normal_fallback(self):
        s=self.read('src/DalamudPlugin/PvE/TankAutoRotation.cs').split('case XaiverTankJob.DarkKnight:',1)[1].split('case XaiverTankJob.Gunbreaker:',1)[0]
        self.assertLess(s.index('AllowsObservedSpender'),s.index('choices[XaiverTankIntent.Bloodspiller]'))
        self.assertLess(s.index('MayPrioritizeScorn'),s.index('Submit(m, Ready("Disesteem", singleTarget))'))
        self.assertIn('single = near && Prior("Syphon Strike")',s)
        self.assertIn('group = near || outerPack ?',s)
        self.assertIn('HoldForSixtySecondBurst(align60',s)
        self.assertIn('var reserve = XaiverDarkKnightPolicy.MitigationReserve',s)
