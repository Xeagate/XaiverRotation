import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]

class BlackMagePartialFireRecovery(unittest.TestCase):
    def test_native_hardcast_only_replaces_existing_fire_four_and_rechecks(self):
        s=(ROOT/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
        route=s.split('if(blackAf1Instant==XaiverBlackMageAf1.Instant.None && choice.Row==3577',1)[1].split('// Firestarter',1)[0]
        self.assertIn('XaiverBlackMageAf1.Eligible(',route)
        self.assertIn('XaiverBlackMageAf1.Instant.HardcastUpgrade,choice.Row,stationary',route)
        self.assertIn('upgrade.Row==XaiverBlackMageAf1.FireIII && upgrade.Target==enemy',route)
        self.assertLess(s.index('blackAf1Instant,blackAf1Replaced,stationary))return;'),s.index('else if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction'))
        helper=(ROOT/'src/DalamudPlugin/PvE/XaiverBlackMageAf1.cs').read_text()
        self.assertIn('gauge.AstralSoulStacks!=0 || gauge.IsParadoxActive',helper)
        self.assertIn('local.StatusList.Any(s=>s.StatusId is 165 or 167 or 1211)',helper)
        self.assertIn('!ExactReady(3577,"Fire IV",true)',helper)
    def test_pending_only_after_native_acceptance_and_before_ordinary_fallback(self):
        s=(ROOT/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
        reject=s.split('else if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction',1)[1].split('if(lowBlackStarved)blackLowAoeRecovery.Accepted',1)[0]
        self.assertIn('return;',reject)
        self.assertNotIn('blackFirestarter.Accepted',reject)
        self.assertIn('if(job==25)blackFirestarter.Accepted(firestarterScope,now,choice.Row,blackParadoxAwaitFirestarter);',s)
        self.assertIn('blackParadoxAwaitFirestarter=partialFireScope && black.IsParadoxActive && !Own(165);',s)
        self.assertLess(s.index('if (!choice.Valid && blackFirestarterPending) return;'),s.index('if (!choice.Valid && mp >= 800)'))
        movement=s.split('Spell BlackMovementInstant()',1)[1].split('break;',1)[0]
        self.assertLess(movement.index('if (blackFirestarterPending) return default;'),movement.index('Ready(m, Self, "Triplecast"'))
