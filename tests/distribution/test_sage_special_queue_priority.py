from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
class SageSpecialQueuePriority(unittest.TestCase):
    def test_wait_only_for_exact_due_unarmed_preparation(self):
        source=(ROOT/'src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
        body=source.split('Spell ChooseSageDamage()',1)[1].split('bool CanApplyTaurochole',1)[0]
        for text in ('var dot = ChooseSageDot(false);','if (sageWaitForPreparation) return default;',
                     'XaiverOrdinaryGcdQueue.Active','preparationRow == 24290',
                     'Plugin.AllowsSkill(preparationRow)','preparationGroup >= 0',
                     'GetActionStatus(ActionType.Action, preparationRow, Self, false) == 0'):
            self.assertIn(text,body)
        self.assertIn('if (sageWaitForPreparation) return; // Wait for the real GCD',source)
    def test_extracted_actual_route(self):
        source=(ROOT/'tests/NativeSageGcdQueuePriority.SmokeTests/run-route.py').read_text()
        self.assertIn('s[a:b]',source)
        fixture=(ROOT/'tests/NativeSageGcdQueuePriority.SmokeTests/RouteHarness.cs.template').read_text()
        for text in ('disabled prep','disabled dot','dot still active','near-dead dot','wrong recast group','unknown recast groups','wrong adjusted row'):
            self.assertIn(text,fixture)
