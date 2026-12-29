import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]

class BlmLowAoeRecovery(unittest.TestCase):
    def test_native_readiness_before_original_sender(self):
        s=(ROOT/"src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
        blm=s.split("case 25:",1)[1].split("case 27:",1)[0]
        self.assertIn("XaiverBlackMageLowAoeRecovery.Starved(actor.Level,area",blm)
        self.assertIn("target.IsTargetable && XaiverPveTarget.CanDamage(target)",blm)
        self.assertIn("CanUseQuestAbility(name) || !Plugin.AllowsSkill(row)",blm)
        self.assertIn("XaiverOrdinaryGcdQueue.Active",blm)
        self.assertIn("Decision.Hold) return;",blm)
        self.assertIn('ConfirmRecovery("Manafont",XaiverBlackMageLowAoeRecovery.Manafont,30)',blm)
        self.assertIn('ConfirmRecovery("Transpose",XaiverBlackMageLowAoeRecovery.Transpose,4)',blm)
        self.assertIn("!lowBlackStarved && black.InAstralFire",blm)
        original=s.index("m->UseAction(ActionType.Action, choice.Row, choice.Target)")
        self.assertLess(s.index("targetDistance > 25"),s.index("lowBlackStarved = !Plugin.IsTraining"))
        self.assertLess(s.index("Plugin.TrainingBlocksSubmission(choice.Row, choice.Name, choice.Target)"),original)
        self.assertIn("blackLowAoeRecovery.Reset()",s)
        self.assertLess(s.index("if (lowBlackStarved && choice.Row is XaiverBlackMageLowAoeRecovery.Transpose"),original)
        self.assertGreater(s.index("blackLowAoeRecovery.Accepted(blackRecoveryScope"),original)
        self.assertIn("var offGcd = weave || blackIdleRecovery ||",s)
        self.assertIn("blackLowAoeRecovery.Rejected(blackRecoveryScope",s)
        self.assertIn("XaiverOrdinaryGcdQueue.TrySubmit(m, choice.Row, choice.Target)",s)
    def test_new_scope_does_not_send_actions(self):
        helper=(ROOT/"src/DalamudPlugin/PvE/XaiverBlackMageLowAoeRecovery.cs").read_text()
        self.assertNotIn("UseAction(",helper)
        self.assertIn("level is >=18 and <35",helper)
        self.assertIn("mp is >=0 and <800",helper)
        self.assertIn("manager->GetActionStatus(ActionType.Action,row,target)==0",helper)
