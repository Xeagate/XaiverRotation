from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]/'src'
class IndependentRaidwideSources(unittest.TestCase):
    def test_tank_native_raidwide_not_gated_by_global_bmr_latch(self):
        s=(ROOT/'DalamudPlugin/PvE/XaiverTankDefenseWeave.cs').read_text()
        routed=s.split('var suppressUnboundRaidwide',1)[1].split('if (defenseEnabled && XaiverTankDefensePolicy.TrashPressure',1)[0]
        self.assertIn('selectedRaid is { } eligibleRaid && receipt.Allows(eligibleRaid)',routed)
        self.assertNotIn('receipt.Allows(bmrEvent)',routed)
        self.assertIn('XaiverTankDefenseReceipt.SameRaidwide(nativeEvent,prediction)',routed)
        self.assertIn('return new(reprisal,raidEvent,sameBmr)',routed)
        self.assertIn('GroupProtected',routed)
        self.assertIn('MayUseReprisal',routed)
        self.assertIn('if (!receipt.AllowsNativeRaidwide(eventKey)',s)
        self.assertNotIn('UseAction(',s)
    def test_party_earlier_bmr_no_legal_candidate_falls_through_without_retrying_native_send(self):
        s=(ROOT/'DalamudPlugin/PvE/XaiverPartyMitigationWeave.cs').read_text()
        self.assertIn('if (receipt.Allows(forecast))',s)
        self.assertIn('tryNativeAfterBmr = candidate.Value.BmrOnly && nativeCandidate is not null',s)
        self.assertIn('candidate = nativeCandidate; caster = nativeCaster;',s)
        self.assertIn('caster is null || selected.BmrOnly',s)
        self.assertIn('return false;// rejection does not consume a weave or stall ordinary rotation',s)
        self.assertIn('return true; // adapter consumes the one weave',s)
