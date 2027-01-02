import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]


class SummonerLiveWiring(unittest.TestCase):
    def setUp(self):
        self.caster = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
        self.smn = self.caster.split("case 27:", 1)[1].split("case 35:", 1)[0]

    def test_filler_and_recast_use_learned_rank(self):
        self.assertIn("SummonerSingleRoot(actor.Level)", self.caster)
        self.assertIn("var referenceName = job == 35 ? XaiverCasterLivePolicy.RedJoltRoot(actor.Level) : singleRoot", self.caster)
        self.assertIn("rows.TryGetValue(referenceName, out var learnedGcd)", self.caster)
        self.assertIn("Mode(multi is not null ? To(multi) : default, To(single))", self.smn)

    def test_pet_recovery_targets_player_and_keeps_native_phase_gate(self):
        self.assertIn("var hasPet = Plugin.BuddyList.PetBuddy is not null", self.smn)
        self.assertIn("SummonerNeedsCarbuncle(hasPet,", self.smn)
        self.assertIn('SmnSelf("Summon Carbuncle")', self.smn)
        self.assertIn("Ready(m, actor.GameObjectId, action", self.smn)
        self.assertIn("m->GetActionStatus(ActionType.Action, adjusted, target", self.caster)

    def test_demi_uses_learned_root_and_never_accepts_unchanged_filler_as_morph(self):
        self.assertIn("var trance = XaiverCasterLivePolicy.SummonerTranceRoot(actor.Level)", self.smn)
        self.assertIn("choice = To(trance, demis)", self.smn)
        self.assertIn('IsAdjusted("Aethercharge", demis)', self.smn)
        self.assertIn("if (IsAdjusted(learned, variants)) return SmnCommitted(learned, variants, reserve)", self.smn)
        self.assertIn("learned != original && IsAdjusted(original, variants)", self.smn)
        self.assertIn("? SmnCommitted(original, variants, reserve) : default", self.smn)
        self.assertIn("choice = SmnSelf(trance)", self.smn)


    def test_dreadwyrm_trance_accepts_confirmed_morph_before_bahamut_trait(self):
        self.assertIn("IsSummonerTranceActive(", self.smn)
        self.assertIn("actor.Level, summoner.SummonTimerRemaining, demiMorph", self.smn)
        self.assertNotIn("var demiMorph = actor.Level >= 70", self.smn)


    def test_current_favor_and_trance_guards_are_in_live_paths(self):
        self.assertIn("CanStartSummonerTrance(hasPet, summoner.SummonTimerRemaining, demiCurrentlyActive)", self.smn)
        self.assertIn("Math.Max(OwnTime(2701), OwnTime(1212))", self.smn)
        self.assertEqual(self.smn.count("CanCompleteSummonerSlipstream(garudaFavor,"), 3)
        self.assertIn("if (pending.Valid && XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(garudaFavor,", self.smn)

    def test_owned_ruby_glimmer_deadline_precedes_only_optional_flow(self):
        self.assertIn("var flashSeconds = OwnTime(3873)",self.smn)
        self.assertIn('actor.Level >= 96 && flash is { Row: 36991, Name: "Searing Flash" }',self.smn)
        self.assertIn("flashSeconds is > 0 and <= XaiverWeaveBudget.DefaultAbilityLockSeconds",self.smn)
        self.assertIn("XaiverOffensiveAoeGuard.SubmissionAllowed(flash.Row, flash.Target)",self.smn)
        self.assertIn("XaiverNativeHostileRange.Allows(flash.Row, flash.Target)",self.smn)
        self.assertIn("expiringFlash, observedPartyWindow > 0 ? flowAction : default,",self.smn)
        self.assertIn("flash, flowAction);",self.smn)
        order=self.smn.split("choice = First(useSearing",1)[1]
        self.assertLess(order.index("astral,"),order.index("expiringFlash"))
        self.assertLess(order.index('To("Enkindle Bahamut"'),order.index("expiringFlash"))
        self.assertNotIn("UseAction(",self.smn)
    def test_quick_options_gate_new_sends_without_aborting_native_phases(self):
        self.assertIn("Plugin.SummonerQuickOptions", self.smn)
        for flag in ("NoDemi", "NoPrimals", "FastPrimals", "NoAetherflow", "SpendResources",
                     "PreferIfritCast", "SwiftIfrit", "SwiftSlipstream"):
            self.assertIn("XaiverSummonerQuickOption." + flag, self.smn)
        self.assertIn("PreferredPrimal(smnOptions)", self.smn)
        self.assertIn('MayStartCrimsonCyclone(smnOptions, targetDistance, Own(2724) || UntimedFavor(2724, "Crimson Cyclone"))', self.smn)
        self.assertIn('ExactAstral("Crimson Cyclone")', self.smn)
        self.assertIn('First(ExactAstral("Crimson Strike"), To("Crimson Strike"))', self.smn)
        self.assertIn('SmnSelf("Swiftcast")', self.smn)
        self.assertIn('row.RowId == 7561 && row.IsRoleAction', self.caster)
