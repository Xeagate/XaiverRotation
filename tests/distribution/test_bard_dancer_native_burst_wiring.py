from pathlib import Path
import unittest


class BardDancerNativeBurstWiring(unittest.TestCase):
    def setUp(self):
        self.source = (
            Path(__file__).parents[2] / "src/DalamudPlugin/PvE/RangedLivePreview.cs"
        ).read_text()

    def test_bard_uses_canonical_minuet_and_non_class_job_blast_row(self):
        self.assertIn('(Bard, 3559) => "the Wanderer\'s Minuet"', self.source)
        self.assertIn('result[action.RowId == 3559 ? "The Wanderer\'s Minuet" : extraName]', self.source)
        self.assertIn('(Bard, 25784) => "Blast Arrow"', self.source)
        self.assertIn('action.ClassJobCategory.RowId == category', self.source)
        self.assertIn('HasOwnStatus(2692)', self.source)
        self.assertIn('"Apex Arrow", "Blast Arrow", requiresReplacement: true', self.source)

    def test_bard_observed_hawk_protects_barrage_even_when_native_gcd_readiness_is_transient(self):
        scope = self.source.split("private unsafe void ReadBard", 1)[1].split("private unsafe void ReadDancer", 1)[0]
        self.assertIn("automatic && SelfSeconds(3861) is > 0", scope)
        self.assertIn('HasLegalHawkSpender("Straight Shot", "Refulgent Arrow", 2,70)', scope)
        self.assertIn('area && HasLegalHawkSpender("Wide Volley", "Shadowbite",25,72)', scope)
        self.assertIn("ObservedHawksEyeCanSpend: observedHawkCanSpend", scope)
        helper=scope.split("bool HasLegalHawkSpender",1)[1].split("bool CanClearHawkAfterRecast",1)[0]
        self.assertIn("manager->GetAdjustedActionId(root)",helper)
        self.assertIn("level < upgradeMinimum",helper)
        self.assertIn("Plugin.AllowsSkill(root, adjusted)",helper)
        self.assertIn("XaiverOffensiveAoeGuard.SubmissionAllowed(adjusted, aim)",helper)
        self.assertIn("!XaiverNativeHostileRange.ConfirmedVeto(adjusted, aim)",helper)
        self.assertNotIn("GetActionStatus(",helper)
        self.assertNotIn("UseAction(",helper)
        policy=(Path(__file__).parents[2] / "src/RotationEngine/Jobs/PhysicalRanged/BRD/Rotation.cs").read_text()
        self.assertIn("maintenance?.ObservedHawksEyeCanSpend != true",policy)
        self.assertIn("maintenance?.ObservedHawksEyeCanSpend == true && ready.Contains(XaiverBardAction.Barrage)",policy)

    def test_bard_standalone_procs_do_not_require_an_unrelated_hotbar_replacement(self):
        self.assertIn('HasOwnStatus(3862)', self.source)
        self.assertIn('HasOwnStatus(3863)', self.source)
        self.assertIn('"Barrage", "Resonant Arrow", requiresReplacement: false', self.source)
        self.assertIn('"Radiant Finale", "Radiant Encore", requiresReplacement: false', self.source)
        self.assertIn('manager->GetActionStatus(ActionType.Action, proc, target) != 0', self.source)
        self.assertIn('!Plugin.AllowsSkill(parent, proc)', self.source)

    def test_dancer_standalone_devilment_uses_verified_technical_unlock(self):
        self.assertIn('XaiverRangedAutoPolicy.DancerTechnicalUnavailable(', self.source)
        self.assertIn('step == 15998', self.source)
        self.assertIn('ReadDancerTechnicalQuestUnlock(step)', self.source)
        self.assertIn('ui->IsUnlockLinkUnlockedOrQuestCompleted(link)', self.source)
        self.assertIn('technicalActive || technicalUnavailable', self.source)
        self.assertIn('!technicalActive && !technicalUnavailable && local is { Level: >= 70 }', self.source)

    def test_dancer_observes_real_transform_and_own_proc(self):
        self.assertIn('XaiverDancerAction.Tillana => "Technical Step"', self.source)
        self.assertIn('XaiverDancerAction.FinishingMove => "Standard Step"', self.source)
        self.assertIn('XaiverDancerAction.DanceOfTheDawn => "Saber Dance"', self.source)
        self.assertIn('requiresReplacement: true)', self.source)
        self.assertIn('ActiveProcSeconds(1821) == 0', self.source)
        self.assertIn('IsDancerFinishRow(baseName, adjusted, name)', self.source)


if __name__ == "__main__":
    unittest.main()
