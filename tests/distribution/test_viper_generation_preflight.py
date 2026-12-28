from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/'src'
class ViperGenerationPreflight(unittest.TestCase):
    def test_automatic_start_only_and_exact_pair_switches(self):
        adapter=(ROOT/'DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
        engine=(ROOT/'RotationEngine/PvE/XaiverViperTiming.cs').read_text()
        body=adapter.split('ActionChoice ViperBeforeBasic()',1)[1].split('if (gcd)',1)[0]
        self.assertIn('Plugin.AllowsSkill(rootRow, expectedRow)',body)
        self.assertIn('XaiverViperTiming.CanBeginGenerationRoute(actor.Level, AllowsGenerationPair)',body)
        self.assertIn('useViperReawaken && Enabled("Reawaken") &&',body)
        self.assertIn('? ViperWeapon("Reawaken", Self) : default',body)
        self.assertLess(body.index('CanBeginGenerationRoute'),body.index('ViperWeapon("Reawaken", Self)'))
        gate=engine.split('public static bool CanBeginGenerationRoute',1)[1].split('public static (string? Primary',1)[0]
        self.assertIn('tribute = level >= 96 ? 5 : 4',gate)
        self.assertIn('GenerationRoots(expected)',gate)
        self.assertNotIn('GetActionStatus',gate)
        self.assertIn('if (action.Name != expected) return;',adapter)
