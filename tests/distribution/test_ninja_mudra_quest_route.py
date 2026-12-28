from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/'src/DalamudPlugin/PvE'
class NinjaMudraQuestRoute(unittest.TestCase):
    def test_route_preflight_before_first_native_submission(self):
        adapter=(ROOT/'MeleeAutoRotation.cs').read_text()
        helper=(ROOT/'XaiverNinjaMudraQuestNative.cs').read_text()
        gate=adapter.split('bool CanBeginRoute(XaiverMudraRoute route)',1)[1].split('var standardRoute',1)[0]
        self.assertIn('Enabled("Ninjutsu")',gate)
        self.assertIn('Enabled(result)',gate)
        self.assertIn('XaiverOffensiveAoeGuard.CandidateAllowed(resultRow) && RouteLearned(route)',gate)
        self.assertIn('CanBeginRoute(route) && jutsu.IsValid && input.IsValid',adapter)
        self.assertIn('CanBeginRoute(XaiverMudraRoute.Raiton) ? XaiverMudraRoute.Raiton : XaiverMudraRoute.Fuma',adapter)
        self.assertIn('Learned(XaiverMeleeLivePolicy.MudraSecond(route))',helper)
        self.assertIn('Learned(XaiverMeleeLivePolicy.MudraThird(route))',helper)
        self.assertIn('Learned(XaiverMeleeLivePolicy.MudraResult(route))',helper)
        self.assertNotIn('UseAction',helper)
        self.assertNotIn('GetActionStatus',helper)  # future inputs cannot be ready yet
