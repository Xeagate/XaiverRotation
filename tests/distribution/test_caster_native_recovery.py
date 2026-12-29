import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]


class CasterNativeRecovery(unittest.TestCase):
    def setUp(self):
        self.caster = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
        self.blm = self.caster.split("case 25:", 1)[1].split("case 27:", 1)[0]
        self.rdm = self.caster.split("case 35:", 1)[1].split("case 42:", 1)[0]
        self.pct = self.caster.split("case 42:", 1)[1].split("if (!choice.Valid ||", 1)[0]

    def test_blm_checks_quest_unlocked_not_row_presence_and_can_change_element(self):
        self.assertIn("IsUnlockLinkUnlockedOrQuestCompleted(link)", self.caster)
        self.assertIn('CanUseQuestAbility("Blizzard IV")', self.blm)
        self.assertNotIn('EnabledRecast("Blizzard IV").HasValue', self.blm)
        self.assertIn('!iceTransitionAvailable', self.blm)
        self.assertIn('!fireTransitionAvailable', self.blm)
        self.assertIn('First(To("Fire III"), To("Fire"))', self.blm)

    def test_rdm_uses_learned_rows_and_requires_native_adjustment_for_old_roots(self):
        self.assertIn('Exact("Grand Impact", joltRoots)', self.rdm)
        self.assertIn('RankedEnemy(areaRank, "Scatter")', self.rdm)
        self.assertIn('RankedEnemy(thunderRank, "Verthunder")', self.rdm)
        self.assertIn("IsAdjusted(original, verifiedForms) ? To(original, verifiedForms)", self.caster)
        ranked = self.caster.split("Spell RankedEnemy(", 1)[1].split("Spell Around(", 1)[0]
        self.assertLess(ranked.index("IsAdjusted(original, subsequent)"), ranked.index("var direct = To(learned"))
        self.assertIn("subsequent.Contains(transformed.Name, StringComparer.Ordinal)", ranked)

    def test_pictomancer_retains_native_ink_recovery_and_training_gate(self):
        self.assertIn("if (!choice.Valid) choice = inks;", self.pct)
        self.assertIn('First(To("Blizzard in Cyan"', self.pct)
        guard = self.caster.index("Plugin.TrainingBlocksSubmission(choice.Row, choice.Name, choice.Target)")
        self.assertLess(guard, self.caster.index("m->UseActionLocation"))
        self.assertLess(guard, self.caster.index("m->UseAction("))


    def test_exact_ice_paradox_precedes_leave_phase_and_raw_combo_is_rejected(self):
        ice = self.blm.split("else if (black.InUmbralIce)", 1)[1]
        single_ice = ice.split("var canGenerateHearts = actor.Level >= 58 && CanUseQuestAbility", 1)[1]
        self.assertLess(single_ice.index('IsExactForm(iceParadox.Name, "Paradox")'), single_ice.index('CanEnterBlackSingleFire('))
        self.assertIn('Exact("Enchanted Zwerchhau", "Zwerchhau")', self.rdm)
        self.assertIn('Exact("Enchanted Redoublement", "Redoublement")', self.rdm)
        self.assertIn('return direct.Name == exact && XaiverOffensiveAoeGuard.CandidateAllowed(direct.Row) ? direct : default;', self.rdm)

    def test_motifs_require_live_cast_time_and_muses_require_exact_forms(self):
        self.assertIn("CanDrawPictoMotif(stationary, Own(3685), Own(3688), castMilliseconds)", self.pct)
        self.assertIn('IsExactForm(starry.Name, "Starry Muse")', self.pct)
        self.assertIn('IsExactForm(striking.Name, "Striking Muse")', self.pct)
        self.assertIn("IsPictoCreatureMuseForm(creature.Name)", self.pct)

    def test_red_spell_radius_does_not_authorize_combo_cone_and_native_riposte_falls_back(self):
        shape = self.rdm.split("var redMeleeArea", 1)[1].split("var joltRank", 1)[0]
        self.assertIn("this.area && actor.Level >= 52 && targetDistance <= 8", shape)
        self.assertIn('rows.TryGetValue("Enchanted Moulinet", out var moulinetRow)', shape)
        self.assertIn("Plugin.AllowsSkill(moulinetRoot, moulinetRow)", shape)
        starter = self.rdm.split("if (!choice.Valid && comboStage is null && !noRedMelee)", 1)[1]
        self.assertLess(starter.index('To("Moulinet", "Enchanted Moulinet")'),
                        starter.index('To("Riposte", "Enchanted Riposte")'))
        self.assertIn("area: false, swordplay: swordplay", starter)
        self.assertIn('singleStarter.Name == "Enchanted Riposte"', starter)

    def test_moving_black_mage_uses_native_firestarter_before_phase_exit_or_scathe(self):
        fire = self.blm.split("else if (black.InAstralFire)", 1)[1].split("else if (black.InUmbralIce)", 1)[0]
        proc = fire.index('if (!choice.Valid && !stationary && Own(165))')
        self.assertIn('choice = To("Fire III");', fire[proc:])
        self.assertLess(fire.index('To("Fire IV")'), proc)
        self.assertLess(proc, fire.index('To("Blizzard III")'))
        self.assertIn('MayUseBlackMovementFiller(choice.Valid, stationary', self.blm)
        self.assertIn('choice = To("Scathe");', self.blm)
        ready = self.caster.split("private unsafe Spell Ready(", 1)[1]
        self.assertIn("ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted, applyProcs: true), stationary", ready)
        self.assertIn("m->GetActionStatus(ActionType.Action, adjusted, target)", ready)

    def test_moving_pictomancer_prefers_proc_damage_without_overriding_reserved_landscape(self):
        gcd = self.pct.split('var swiftLandscape', 1)[1].split('var starry', 1)[0]
        moving = gcd.index('if (!choice.Valid && !stationary)')
        self.assertLess(gcd.index('swiftLandscape, preferPicture'), moving)
        self.assertIn('choice = First(hammer, paint, inks);', gcd[moving:])
        self.assertLess(moving, gcd.index('if (!choice.Valid && preferPicture'))
        self.assertLess(moving, gcd.index('choice = First(Weapon(), Landscape(), Creature());'))

    def test_summoner_and_red_mage_keep_their_native_moving_options(self):
        smn = self.caster.split("case 27:", 1)[1].split("case 35:", 1)[0]
        self.assertIn('DemiSpell(single,"Ruin",demiSingle)', smn)
        self.assertIn('First(To("Ruin IV"), Mode(', smn)
        self.assertIn('ExactAstral("Crimson Strike")', smn)
        self.assertIn('var dualcast = Own(1249) || Own(167);', self.rdm)
        self.assertIn('var acceleration = Own(1238);', self.rdm)
        self.assertIn('XaiverCasterLivePolicy.CanSpendRedInstantSetup(dualcast, acceleration,', self.rdm)
        self.assertIn('if (!choice.Valid) choice = grand;', self.rdm)
        ready = self.caster.split("private unsafe Spell Ready(", 1)[1]
        self.assertLess(ready.index("Plugin.AllowsSkill(row, adjusted)"),
                        ready.index("ActionManager.GetAdjustedCastTime(ActionType.Action, adjusted, applyProcs: true)"))

    def test_expiring_grand_impact_precedes_starting_fresh_melee(self):
        self.assertIn("XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(", self.rdm)
        priority = self.rdm.index("XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(")
        self.assertLess(self.rdm.index('if (comboStage is null || choice.Valid) redBlockedCombo = null;'), priority)
        self.assertLess(priority, self.rdm.index('if (!choice.Valid && comboStage is null && !noRedMelee)'))
        self.assertIn('!choice.Valid && comboStage is null && grand.Valid &&', self.rdm)
        self.assertIn('OwnTime(3877)', self.rdm)

    def test_red_group_long_cast_is_available_when_no_faster_candidate_exists(self):
        fallback = 'if (!choice.Valid && area && stationary && areaRank is not null)'
        self.assertIn(fallback, self.rdm)
        self.assertLess(self.rdm.index('RankedEnemy(joltRank, "Jolt")'), self.rdm.index(fallback))
        self.assertIn('RankedEnemy(areaRank, "Scatter")', self.rdm.split(fallback, 1)[1])

    def test_red_movement_fallback_uses_verified_enchanted_form_only(self):
        marker = 'XaiverCasterLivePolicy.CanUseRedMovementReprise('
        self.assertIn(marker, self.rdm)
        self.assertIn('!choice.Valid && comboStage is null &&', self.rdm)
        self.assertLess(self.rdm.index('if (!choice.Valid) choice = grand;'), self.rdm.index(marker))
        self.assertIn('To("Reprise", "Enchanted Reprise")', self.rdm.split(marker, 1)[1])
        self.assertIn('reprise is { Row: 16528, Name: "Enchanted Reprise" }', self.rdm)

    def test_black_swiftcast_is_legal_weave_fallback_not_new_gcd_sender(self):
        self.assertIn('selectedJob is 25 or 27 && row.RowId == 7561 && row.IsRoleAction && name == "Swiftcast"', self.caster)
        branch = self.blm.split("Spell BlackMovementInstant()", 1)[1]
        self.assertIn("if (stationary || Own(BlackTriplecastStatus) || Own(167) || now < blackMovementInstantPendingUntil) return default;", branch)
        self.assertIn('Ready(m, Self, "Triplecast", stationary, [], charged: true)', branch)
        self.assertLess(branch.index("if (triple.Valid) return triple;"), branch.index('Around("Swiftcast")'))
        self.assertIn("Plugin.AllowsSkill(row, adjusted)", branch)
        self.assertIn("m->GetActionStatus(ActionType.Action, adjusted, enemy, false) == 0", branch)
        self.assertIn("XaiverNativeHostileRange.Allows", branch)
        self.assertIn('else choice = First(!lowBlackStarved && black.InAstralFire', self.blm)
        self.assertIn("BlackMovementInstant(),", self.blm)
        self.assertIn("actor.Level >= 66 ? Ready", branch)
        self.assertIn("actor.Level >= 80 && black.PolyglotStacks > 0", branch)
        self.assertIn("if (job == 25 && choice.Row is 7421 or 7561) blackMovementInstantPendingUntil = now + 1400;", self.caster)
        self.assertNotIn("m->UseAction", branch)
