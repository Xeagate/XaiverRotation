"""Guard the real ordinary dispatch hookup, not a new emergency sender."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]

class TankShieldRecovery(unittest.TestCase):
    def test_existing_dispatch_only_retains_narrow_event_null_exception(self):
        s=(ROOT/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
        self.assertIn('now >= nextDefenseAttempt || earlyBrokenTbn',s)
        self.assertIn('(now >= nextDefenseAttempt || defense.Event is null && earlyBrokenTbn)',s)
        self.assertIn('XaiverTankDefensePolicy.Legal(',s)
        self.assertIn('XaiverTankDefensePolicy.DefenseWindow(weave, gcd,',s)
        self.assertIn('pullShieldRecovery.Arm(confirmedPullProof,now,ownTbn)',s)
        self.assertIn('if(defense.Event is null && defense.Move.Row==TheBlackestNightAction)',s)
        self.assertIn('nextDefenseAttempt = now + 5000;',s)
        self.assertLess(s.index('pullShieldRecovery.Observe('),s.index('if (now < nextAttempt'))
        self.assertIn('status.SourceId!=actor.EntityId',s)
        self.assertIn('status.StatusId!=1178',s)
        self.assertIn('!float.IsFinite(status.RemainingTime)',s)
        self.assertIn('sample.Fresh(sample.Scope,sample.Options,now,actor.CurrentHp,actor.MaxHp)',s)

    def test_proof_freshness_and_epoch_guarded_without_a_new_sender(self):
        s=(ROOT/'src/RotationEngine/PvE/XaiverTankPullDefense.cs').read_text()
        self.assertIn('p.PackEpoch!=epoch',s)
        self.assertIn('p.Scope!=scope',s)
        self.assertIn('p.MaxHp!=maxHp',s)
        self.assertIn('now-last is <0 or >250',s)
        self.assertIn('remaining*1000 <= gap+750',s)
        self.assertIn('if(!seen) return false',s)
        self.assertIn('if(proof is not {} p) return false;',s)
        self.assertNotIn('UseAction',s)
        self.assertIn('public void Reset() { NewPack();',s)

    def test_emergency_and_timeline_remain_separate(self):
        p=(ROOT/'src/DalamudPlugin/Plugin.cs').read_text()
        self.assertIn('XaiverEmergencyInvulnerabilityPolicy.AtThreshold(actor.CurrentHp, actor.MaxHp)',p)
        self.assertIn('emergencyInvulnerability.TryUse(actor, now, Configuration)',p)
        e=(ROOT/'src/RotationEngine/PvE/XaiverEmergencyInvulnerabilityPolicy.cs').read_text()
        self.assertIn('HpPercent = 15',e)
        t=(ROOT/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
        self.assertIn('timelineOwnsDefense && gigaflare is null',t)
        self.assertIn('gigaflare: gigaflare',t)
