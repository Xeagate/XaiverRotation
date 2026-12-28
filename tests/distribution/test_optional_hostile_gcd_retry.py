"""Audit only the three additive optional GCD chooser sites and their existing authority."""
from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin/PvE'

class OptionalHostileGcdRetryTests(unittest.TestCase):
    def test_narrow_calls_preserve_original_final_senders_and_combination_gates(self):
        tank=(PVE/'TankAutoRotation.cs').read_text()
        melee=(PVE/'MeleeAutoRotation.cs').read_text()
        self.assertEqual(tank.count('XaiverOptionalHostileGcdRetry.ShouldYield('),2)
        self.assertEqual(melee.count('XaiverOptionalHostileGcdRetry.ShouldYield('),1)
        self.assertIn('gcd && !area && !free && !Own(1897) && gauge >= 50 && single.IsValid',tank)
        self.assertIn('gcd && !area && !free && !lowDelirium && !enhancedDelirium',tank)
        self.assertIn('single.Id, single.Target, now, gauge, Math.Max(bloodOnNext,',tank)
        self.assertIn('single.Name == "Souleater" ? 30 : 10',tank)
        self.assertIn('action.Id == 24380 && !area && near && !hasSoulFinisher && !waitingForExecutioner',melee)
        self.assertIn('!pendingPerfectio && !pendingOcculta && !enshrouded',melee)
        self.assertIn('OrdinaryReaperCombo() is { IsValid: true } alternative',melee)
        self.assertIn('action = alternative;',melee)
        self.assertIn('action = OrdinaryReaperCombo();',melee)
        for name in ('Caster','Ranged','Healer','Machinist'):
            self.assertNotIn('XaiverOptionalHostileGcdRetry', (PVE/f'{name}AutoRotation.cs').read_text())
        reader=(PVE/'XaiverOptionalHostileGcdRetry.cs').read_text()
        for flag in ('receipt.IsBlocked(row,target,now)', 'receipt.IsBlocked(alternative,target,now)', 'alternativeTarget != target',
                     'gauge + maximumAlternativeGain > 100', 'a.RowId == id','a.ActionCategory.RowId == 3',
                     'manager->GetActionStatus(ActionType.Action,alternative,target) == 0','!XaiverPveTarget.CanDamage(enemy)'):
            self.assertIn(flag,reader)
        self.assertNotIn('UseAction(',reader)
        self.assertNotIn('TargetManager',reader)
