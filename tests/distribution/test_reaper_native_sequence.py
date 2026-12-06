import unittest
from pathlib import Path


class ReaperNativeSequence(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" / "PvE/MeleeAutoRotation.cs"
        cls.source = source.read_text(encoding="utf-8")
        cls.block = cls.source.split("case 39: // Reaper:", 1)[1].split("case 41: // Viper:", 1)[0]

    def test_reaping_and_lemures_reject_unadjusted_parents(self):
        self.assertIn("candidate.Name == expected ? candidate : default", self.block)
        self.assertIn('Morph("Gibbet", "Void Reaping")', self.block)
        self.assertIn('Morph("Blood Stalk", "Lemure\'s Slice")', self.block)
        self.assertIn('reaper.LemureShroud == 1 || reaper.VoidShroud >= 2', self.block)
        self.assertIn('? First(voidSpender, sacrificium) : First(sacrificium, voidSpender);', self.block)
        self.assertIn('Morph("Gluttony", "Sacrificium")', self.block)

    def test_committed_finishers_and_harvest_use_native_state(self):
        self.assertIn('pendingPerfectio ? Morph("Communio", "Perfectio")', self.block)
        self.assertIn("Remaining(XaiverReaperPolicy.PerfectioParata)", self.block)
        self.assertIn("MayHarvest(sacrifice, bloodsown, idealHost > 0, pendingOcculta, pendingPerfectio)", self.block)
        self.assertIn("PreserveLastLemure(Enabled(\"Communio\"), enshroudSeconds)", self.block)
        self.assertIn("IsExpiring(parata) ? perfectio : default", self.block)

    def test_short_weave_follows_actual_reaping_cycle(self):
        self.assertIn("if (reaperTiming) reaperObservedCycle = time;", self.source)
        self.assertIn("XaiverReaperPolicy.UseSingleWeave(reaperObservedCycle,", self.source)

    def test_final_shroud_recovers_one_native_ready_spender_without_recording_another_gcd(self):
        shroud = self.block.split("if (enshrouded)", 1)[1].split("if (hasSoulFinisher)", 1)[0]
        self.assertIn('CanRecoverShroudWeave(reaper.LemureShroud, enshroudSeconds,', self.block)
        self.assertIn("reaperRecoveryAcceptedAtStack = reaperStackAtDecision", self.source)
        self.assertNotIn("reaperRecoveryAcceptedAtStack =", self.block)
        self.assertLess(shroud.index("action = RecoverShroudWeave();"), shroud.index('Target("Communio")'))
        self.assertIn("WaitForReapConfirmation(", shroud)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, communio.Id) == 0", shroud)
        self.assertIn("reaperStationary", shroud)
        self.assertIn("reaperRecoveryRetryAt = now + 120", self.block)
        self.assertNotIn("action = refresh", shroud)
        self.assertIn("if (gcd && !reaperLateWeave)", self.source)
        self.assertIn("reaperSpentAtStack = reaperStackAtDecision;", self.source)
        self.assertIn("reaperSpentAtStack != reaper.LemureShroud", self.block)
