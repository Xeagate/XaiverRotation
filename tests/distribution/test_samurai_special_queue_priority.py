from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
class SamuraiSpecialQueuePriority(unittest.TestCase):
    def test_live_samurai_uses_same_priority_before_speculative_queue(self):
        source=(ROOT/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
        sam=source.split('case 34: // Samurai:',1)[1].split('case 39: // Reaper:',1)[0]
        branch=sam.split('if (gcd)\n                {\n                    if (ordinaryEarly)',1)[1].split('else\n                {\n                    var previewPosition',1)[0]
        self.assertLess(branch.index('SelectSamuraiGcd(preview: true'),branch.index('SelectSamuraiGcd(preview: false'))
        self.assertIn('XaiverOrdinaryGcdQueue.Ready(m, handoff.Id, handoff.Target)',branch)
        self.assertIn('XaiverSamuraiQuickPolicy.ReserveSpecialGcdHandoff',branch)
        self.assertIn('PreviewPosition(default, blocked: true);\n                            return;',branch)
        sel=sam.split('ActionChoice SelectSamuraiGcd(bool preview',1)[1].split('var handoff =',1)[0]
        self.assertIn('if (!preview) return Ready(m, on, name, upgrades);',sel)
        self.assertIn('if (!preview && samuraiRepeatWaitAt < 0)',sel)
    def test_extracted_native_decisions_replay_actual_production_block(self):
        test=(ROOT/'tests/NativeSamuraiGcdQueuePriority.SmokeTests/run-route.py').read_text()
        fixture=(ROOT/'tests/NativeSamuraiGcdQueuePriority.SmokeTests/RouteHarness.cs.template').read_text()
        self.assertIn('SelectSamuraiGcd(bool preview, out bool waitingOnRepeat)',test)
        self.assertIn('s[a:b]',test)
        for token in ('three sen Midare','two sen AOE','one snow sen Higanbana','native repeat','native admitted special remains queueable','disabled special cannot hold ordinary GCD'):
            self.assertIn(token,fixture)
