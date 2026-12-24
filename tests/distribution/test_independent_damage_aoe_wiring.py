from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/'src'
class IndependentAoeWiring(unittest.TestCase):
    def test_scopes_match_actual_job_and_narrow_single_flare_condition(self):
        guard=(ROOT/'DalamudPlugin/PvE/XaiverOffensiveAoeGuard.cs').read_text()
        mch=(ROOT/'DalamudPlugin/PvE/MachinistAutoRotation.cs').read_text()
        ast=(ROOT/'DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
        blm=(ROOT/'DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
        for f in ('machinistRotation && actor.ClassJob.RowId == 31','astrologianRotation && actor.ClassJob.RowId == 33','blackMageFlareBridge && actor.ClassJob.RowId == 25'):
            self.assertIn(f,guard)
        self.assertIn('Begin(player, target, machinistRotation: true)',mch)
        self.assertIn('Begin(actor, enemy, astrologianRotation: true)',ast)
        self.assertIn('job == 25 && !area && !downtime && actor.Level >= 100',blm)
        self.assertIn('gauge.InAstralFire && XaiverCasterLivePolicy.CanBridgeBlackFlareStar',blm)
        self.assertIn('Begin(actor, target, blackMageFlareBridge: true)',blm)
