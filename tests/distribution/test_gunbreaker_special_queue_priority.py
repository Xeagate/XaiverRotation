from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
class GunbreakerSpecialQueuePriority(unittest.TestCase):
    def test_native_chain_guard_precedes_any_ordinary_fallback(self):
        source=(ROOT/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
        gnb=source.split('case XaiverTankJob.Gunbreaker:',1)[1].split('Add(XaiverTankIntent.BurstStrike',1)[0]
        self.assertLess(gnb.index('if (ordinaryEarly && actor.Level'),gnb.index('Submit(m, ProvenFollowup(comboState.Root'))
        self.assertIn('Plugin.AllowsSkill(handoffRoot, handoffNext)) return;',gnb)
        self.assertIn('if (outsideMelee && gun.AmmoComboStep != 0)',gnb)
    def test_replay_uses_live_branch_and_mapping(self):
        test=(ROOT/'tests/NativeGunbreakerGcdQueuePriority.SmokeTests/run-route.py').read_text()
        template=(ROOT/'tests/NativeGunbreakerGcdQueuePriority.SmokeTests/RouteHarness.cs.template').read_text()
        self.assertIn('s[a:b]',test)
        self.assertIn('policy[c:d]',test)
        for token in ('Savage Claw','Wicked Talon','Noble Blood','Lion Heart','disabled pair','level sync','ordinary queue','outside melee'):
            self.assertIn(token,template)
