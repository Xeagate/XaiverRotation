import unittest
from pathlib import Path


class DarkKnightLiveWiringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" / "PvE/TankAutoRotation.cs"
        cls.source = path.read_text(encoding="utf-8")
        cls.block = cls.source.split("case XaiverTankJob.DarkKnight:", 1)[1].split("case XaiverTankJob.Gunbreaker:", 1)[0]

    def test_delirium_does_not_require_blood_for_first_enhanced_gcd(self):
        self.assertIn("DarkKnightLowDeliriumStatus = 1972", self.source)
        self.assertIn("DarkKnightEnhancedDeliriumStatus = 3836", self.source)
        self.assertIn("HasFreeDelirium(lowDelirium, enhancedDelirium,", self.block)
        self.assertNotIn("DeliriumComboStep", self.block)
        self.assertIn('cut.Name is "Scarlet Delirium" or "Comeuppance" or "Torcleaver"', self.block)
        self.assertIn('sweep.Name == "Impalement"', self.block)

    def test_salt_followup_is_self_targeted_and_requires_live_field(self):
        self.assertIn("DarkKnightSaltedEarthStatus = 749", self.source)
        self.assertIn("var saltReady = near && Own(DarkKnightSaltedEarthStatus);", self.block)
        self.assertIn('saltReady && actor.Level >= 86 ? Ready("Salt and Darkness", Self)', self.block)
        self.assertIn('near && !saltReady && (saltSettled || Plugin.IsTeachingProbe || Plugin.IsTraining) ? Ready("Salted Earth", Self)', self.block)

    def test_ranged_fallback_and_burst_use_native_evidence(self):
        self.assertIn("!near && !withinApproachBuffer && !paladinRanged && !darkKnightRanged", self.source)
        self.assertIn('single = Ready("Unmend", singleTarget);', self.block)
        self.assertIn('XaiverDrkUnmendFallback.MayPlan(actor,target,visibleAtEntry,gcd,', self.block)
        self.assertIn('XaiverDrkUnmendFallback.SubmissionEngaged(action.Target)', self.source)
        self.assertIn('area && group.IsValid && XaiverOffensiveAoeGuard.CandidateAllowed(group.Id)', self.block)
        self.assertNotIn('darkKnightRanged && beyondApproachBuffer', self.block)
        self.assertIn("dark.ShadowTimeRemaining > 0", self.block)
        self.assertIn("ReadyChargeCount(m, shadow)", self.block)
        self.assertIn('TryOffGcd(m, gcdReference, livingShadow,\n                    saltFollowup, delirium', self.block)
