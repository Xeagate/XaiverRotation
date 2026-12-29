from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/"src/DalamudPlugin/PvE"
class NinjaUnownedSequenceGuard(unittest.TestCase):
    def test_early_gate_after_owned_paths_before_any_ordinary_ability(self):
        s=(ROOT/"MeleeAutoRotation.cs").read_text()
        owned=s.index("if (job == 30 && mudra != XaiverMudraProgress.Inactive)")
        guard=s.index("if (job == 30 && XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))")
        clock=s.index("var firstName = gcdStarter;",guard)
        self.assertLess(owned,guard)
        self.assertIn("return;",s[owned:guard])
        self.assertIn("BlockNinjaPosition();",s[guard:clock])
        self.assertIn("return;",s[guard:clock])
        for kind in ["XaiverJobUtilityWeave.FindInterrupt(m, actor, target)","XaiverJobUtilityWeave.Find(m, actor, target, considerInterrupt: false)","XaiverPartyMitigationWeave.TryUse(m, actor, weave, now)","var medicineTransformed","var manualMudra"]:
            self.assertLess(guard,s.index(kind))
        self.assertLess(s.index("if (Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0)"),guard)
        self.assertLess(s.index("MayClearOwnedRabbit(mudra"),guard)
        self.assertLess(s.index("KeepAcceptedTenChiJinStage("),guard)
        self.assertLess(s.index("MayReleaseUnstartedMudra("),guard)
        self.assertNotIn("Submit(",s[guard:clock])
        self.assertNotIn("RecoverNinja",s[guard:clock])
