import unittest
from pathlib import Path


class NinjaQuickToggles(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        cls.ninja = source.split("case 30: // Ninja", 1)[1].split("case 34:", 1)[0]

    def test_new_cooldowns_are_gated_but_confirmed_tenri_is_not(self):
        self.assertIn('var trick = ninjaStrike60 ? Resolve', self.ninja)
        self.assertIn('kassatsuCanAutoStart = ninjaKassatsu60 &&', self.ninja)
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

    def test_bunshin_reserve_affects_only_optional_spend_lane(self):
        self.assertIn('NinjaOption(XaiverMeleeQuickOption.Bunshin) && Enabled("Bunshin")', self.ninja)
        self.assertIn('XaiverNinjaMudraQuestNative.BunshinLearned(actor.Level, rows)', self.ninja)
        self.assertIn('m->GetAdjustedActionId(16493) == 16493 && m->IsRecastTimerActive', self.ninja)
        self.assertIn('openingOverlap, ninjaSpend, reserveBunshin) ? ninkiDamage : default', self.ninja)
        self.assertIn('spendBeforeMug ? ninkiSpend : dokumori', self.ninja)
        self.assertIn('spendBeforeMeisui, meisui', self.ninja)
        self.assertIn('var ninkiSpend = enhancedDamage ? ninkiDamage : First(bunshin, ninkiDamage)', self.ninja)

    def test_true_ready_mudra_reservation_precedes_all_ordinary_fallbacks(self):
        start = self.ninja.split('var holdPlainMudraForKassatsu', 1)[1].split('// Finish real procs', 1)[0]
        self.assertIn('var mudraAdmitted', start)
        self.assertIn('CanBeginRoute(route) && jutsu.IsValid && input.IsValid', start)
        self.assertIn('CanSpendMudra(charges, canAlignStrike && !ninjaSpend, setupSuiton, powered, ninjaBurst, mudraPressure)', start)
        self.assertIn('m->GetActionStatus(ActionType.Action, input.Id, Self, false) == 0', start)
        self.assertLess(start.index('if (ordinaryEarly && mudraAdmitted) return;'), start.index('if (mudraAdmitted && Submit'))
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs").read_text()
        self.assertIn('"Ten" or "Chi" or "Jin" or "Ninjutsu"', source)

    def test_opening_overcap_exception_cannot_override_available_strike(self):
        hold = self.ninja.split('bool holdMudraForStrike', 1)[1].split('var holdPlainMudraForKassatsu', 1)[0]
        self.assertIn('openingOverlap && canAlignStrike && shadowForTarget && !trickRecastActive', hold)
        self.assertIn('strikeOpeningDelay && !powered && !setupSuiton', hold)
        self.assertIn('CanRelieveOpeningMudraCap(mudraPressure, openingElapsed', hold)
        self.assertIn('charges, mudraRefill, shadowWalker, route', hold)
        self.assertIn('var mudraRefill = mudraCapEnabled ? NextMudraRefill() : null', self.ninja)
