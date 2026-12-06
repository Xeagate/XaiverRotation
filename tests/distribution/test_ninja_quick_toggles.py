import unittest
from pathlib import Path


class NinjaQuickToggles(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        cls.ninja = source.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]

    def test_new_cooldowns_are_gated_but_confirmed_tenri_is_not(self):
        self.assertIn('var trick = ninja60 ? Resolve', self.ninja)
        self.assertIn('kassatsuCanAutoStart = ninja60 &&', self.ninja)
        self.assertIn('(!setupSuiton || tcjOpeningPriority) && ninja120', self.ninja)
        self.assertIn('var mugReady = ninja120 && !teamOpeningDelay', self.ninja)
        finisher = self.ninja.split('var finishTcj =', 1)[1].split('if (finishTcj.Name', 1)[0]
        self.assertNotIn('ninja120', finisher)

    def test_option_lanes_and_bounded_phantom_hold(self):
        for option in ('Suiton', 'Opener', 'NoOvercap', 'Ranged', 'Spend', 'Bunshin', 'Align120'):
            self.assertIn(f'NinjaOption(XaiverMeleeQuickOption.{option})', self.ninja)
        self.assertIn('nextTwoMinute is > 0 and <= 8', self.ninja)
        self.assertIn('phantomSeconds > nextTwoMinute.Value + ninjaGcd', self.ninja)
        self.assertNotIn('Elusive Jump', self.ninja)
