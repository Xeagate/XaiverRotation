import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" /
          "PvE/HealerAutoRotation.cs").read_text(encoding="utf-8")


class HealerRotationAvailabilityTests(unittest.TestCase):
    def test_white_mage_assize_not_limited_to_holy_radius(self):
        self.assertIn('Center("Presence of Mind"), distance <= 20 ? Center("Assize")', SOURCE)

    def test_scholar_reserves_last_drain_but_still_refills(self):
        self.assertIn('flow <= 1 ? Center("Aetherflow")', SOURCE)
        self.assertIn('flow > 1 ? Enemy("Energy Drain")', SOURCE)

    def test_astrologian_fallback_uses_existing_triage_recipient(self):
        start = SOURCE.index("Spell ChooseAstrologian(ulong t, bool group)")
        section = SOURCE[start:SOURCE.index("Spell ChooseSageDamage()", start)]
        self.assertLess(section.index('Ready("Essential Dignity",t)'), section.index('Ready("Celestial Intersection",t)'))

    def test_sage_can_weave_psyche_when_rhizomata_is_unavailable(self):
        self.assertIn('40 => First(Plugin.JobGauges.Get<SGEGauge>().Addersgall == 0 ? Center("Rhizomata") : default,\n'
                      '                    Enemy("Psyche"))', SOURCE)
        self.assertLess(SOURCE.index("if (need.Target != 0)"), SOURCE.index('Enemy("Psyche")'))

    def test_verified_scholar_rows_do_not_compete_with_arcanist_names(self):
        self.assertIn('[17869] = "Ruin", [17870] = "Ruin II", [190] = "Physick"', SOURCE)
        self.assertIn('[167] = "Energy Drain", [16537] = "Whispering Dawn"', SOURCE)
        self.assertIn('var baseJob = rules.BaseJobRow;', SOURCE)
        for binding in ('28 => (ScholarRows, 29u)', '33 => (AstrologianCardRows, 99u)', '40 => (SageEukrasiaRows, 181u)'):
            self.assertIn(binding, SOURCE)
        self.assertIn('category == verified.Category', SOURCE)
        self.assertIn('rows.TryAdd(expectedName, row.RowId)', SOURCE)

    def test_emergency_and_party_weaves_preserve_triage_path(self):
        self.assertIn('UseBenediction(hp) ? Ready("Benediction",t)', SOURCE)
        self.assertIn('group ? Center("Whispering Dawn")', SOURCE)
        self.assertIn('NeedsPartyRegenCoverage(actor, 836, 3894)', SOURCE)
        self.assertIn('group ? Center("Physis", "Physis II")', SOURCE)

    def test_modern_ast_card_names_and_statuses(self):
        self.assertIn('row == 37023 && sheetName == "the Balance"', SOURCE)
        self.assertIn('row == 37026 && sheetName == "the Spear"', SOURCE)
        self.assertIn('card.Name == "The Balance" ? 3887u : 3889u', SOURCE)

    def test_self_area_damage_uses_each_verified_range(self):
        self.assertIn('SelfAreaDamage("Holy","Holy III")', SOURCE)
        self.assertIn('SelfAreaDamage("Art of War","Art of War II")', SOURCE)
        self.assertIn('SelfAreaDamage("Dyskrasia","Dyskrasia II")', SOURCE)

    def test_scholar_accepts_observed_seraphism_healing_morphs(self):
        self.assertIn('[37015] = "Manifestation", [37016] = "Accession"', SOURCE)
        self.assertIn('Ready("Adloquium",t,"Manifestation")', SOURCE)
        self.assertIn('Center("Succor","Concitation","Accession")', SOURCE)
        self.assertNotIn('Center("Seraphism")', SOURCE)

    def test_ast_uses_only_observed_lady_for_group_healing(self):
        start = SOURCE.index('Spell ChooseAstrologian(ulong t, bool group)')
        healing = SOURCE[start:SOURCE.index('Spell ChooseSageDamage()', start)]
        self.assertIn('group ? Center("Minor Arcana", "Lady of Crowns")', healing)
        self.assertIn('crown.Name == "Lady of Crowns" ? crown : default', healing)
        self.assertNotIn('Astral Draw', healing)

    def test_sage_taurochole_preserves_gauge_and_existing_reduction(self):
        self.assertIn('sage.Addersgall > 0 && hp <= 45 && !directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) && CanApplyTaurochole(t)', SOURCE)
        self.assertIn('ally.GameObjectId == recipient', SOURCE)
        self.assertIn('s.StatusId is 2618 or 2619', SOURCE)
        self.assertIn('? directHeals.Awaiting(t, hp, now, observe: !Plugin.IsTeachingProbe) ? default : Ready("Druochole",t)', SOURCE)

    def test_whm_glare_iv_is_a_proven_sacred_sight_spender_not_a_filler_rank(self):
        self.assertIn('SacredSightStatus = 3879', SOURCE)
        self.assertIn('24 => First(ChooseWhiteMageSpender(), MaintainDot(WhiteMageDots,', SOURCE)
        spender = SOURCE.split("Spell ChooseWhiteMageSpender()", 1)[1].split("Spell ChooseWhiteMage(", 1)[0]
        glare = spender.index('var glare = Enemy("Glare IV")')
        self.assertIn('status.SourceId != actor.EntityId || status.StatusId != SacredSightStatus', spender[:glare])
        self.assertIn('!float.IsFinite(status.RemainingTime) || status.RemainingTime <= 0) continue;', spender[:glare])
        self.assertIn('glare.Valid && (!misery.Valid || XaiverHealerLivePolicy.PrioritizeGlareIV(', spender[glare:])
        self.assertIn('status.RemainingTime, status.Param, ActionManager.GetAdjustedRecastTime(', spender[glare:])
        self.assertIn('Enemy("Stone","Stone II","Stone III","Stone IV","Glare","Glare III")', SOURCE)
        self.assertNotIn('"Glare","Glare III","Glare IV"))', SOURCE)

    def test_job_specific_weave_and_dot_gates_feed_the_live_resolver(self):
        idle = SOURCE.split('else if (gcd && job == 28)', 1)[1].split('var targetlessCard', 1)[0]
        self.assertIn('job == 28 && XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(', idle)
        self.assertIn('hasEnemy, need.Target != 0, weave, Plugin.JobGauges.Get<SCHGauge>().Aetherflow', idle)
        self.assertIn('action = Center("Aetherflow")', idle)
        self.assertNotIn('Energy Drain', idle)
        ast = SOURCE.split('Spell ChooseAstrologianDamageWeave()', 1)[1].split('var requestedCard', 1)[0]
        self.assertIn('status.StatusId != DivinationStatus', ast)
        self.assertNotIn('SourceId', ast)
        self.assertIn('covered |= XaiverHealerLivePolicy.DivinationBlocksRecast(status.RemainingTime)', ast)
        self.assertIn('divination |= XaiverHealerLivePolicy.DivinationCoversCrown(status.RemainingTime)', ast)
        self.assertIn('covered ? default : Center("Divination")', ast)
        sage = SOURCE.split('Spell ChooseSageDot(bool armed,', 1)[1]
        self.assertIn('!armed && rows.TryGetValue("Eukrasia", out var prepRow)', sage)
        self.assertIn('ActionManager.GetAdjustedRecastTime(ActionType.Action, prepRow)', sage)
        self.assertIn('XaiverHealerLivePolicy.SageDotPreparationThreshold(armed, prepMs)', sage)
        self.assertIn('Array.IndexOf(SageDots, s.StatusId) >= 0 && (!float.IsFinite(s.RemainingTime) || s.RemainingTime > refresh)', sage)

    def test_sage_held_eukrasia_can_use_only_non_morph_damage_fallbacks(self):
        section = SOURCE.split('Spell ChooseSageDamage()', 1)[1].split('Spell ChooseSageDot(bool armed,', 1)[0]
        self.assertIn('Resolve(manager, to, "Phlegma", ["Phlegma II","Phlegma III"], stationary, charged: true)', section)
        self.assertIn('sage.Addersting > 0 ? Enemy("Toxikon","Toxikon II")', section)
        start = section.index('if (sage.Eukrasia)')
        end = section.index('if (sagePreparation.AwaitingConfirmation)', start)
        held = section[start:end]
        self.assertIn('sagePreparation.OwnsPreparation ? ChooseSageDot(true) : default, phlegma, toxikon', held)
        self.assertNotIn('Enemy("Dosis"', held)
        self.assertNotIn('SelfAreaDamage(', held)

    def test_anchor_loss_keeps_native_healing_and_self_mp_only_in_combat(self):
        start = SOURCE.index('public unsafe void Update(IPlayerCharacter actor, IBattleNpc? enemy)')
        flow = SOURCE[start:]
        self.assertIn('!Plugin.Condition[ConditionFlag.InCombat]', flow)
        self.assertIn('if (enemy is not { IsTargetable: true, CurrentHp: > 0, GameObjectId: not 0 }) enemy = null;', flow)
        self.assertIn('var hasEnemy = enemy is not null && float.IsFinite(distance);', flow)
        triage = flow.index('if (need.Target != 0)')
        offense = flow.index('else if (hasEnemy && gcd)', triage)
        offensive_weaves = flow.index('else if (hasEnemy)', offense)
        lucid = flow.index('XaiverMpRecovery.MayUseLucid', offensive_weaves)
        self.assertIn('var t = need.Target;', flow[triage:offense])
        self.assertIn('MaintainDot(', flow[offense:offensive_weaves])
        self.assertIn('ChooseScholarDamageWeave()', flow[offensive_weaves:lucid])
        self.assertIn('Ready(XaiverMpRecovery.LucidName, actor.GameObjectId)', flow[lucid:])
        self.assertIn('group && hasEnemy ? Center("Assize")', flow)
        submit = flow.index('manager->UseAction(ActionType.Action, action.Row, action.Target)')
        self.assertLess(flow.index('Plugin.TrainingBlocksSubmission(action.Row, action.Name, action.Target)'), submit)
        self.assertIn('XaiverLiveDiagnostics.Readiness(m->GetActionStatus(ActionType.Action, adjusted, target), adjusted) != 0', flow)

    def test_accepted_sage_short_spell_owns_its_native_gcd_when_starter_is_ready(self):
        self.assertIn("IsRecastTimerActive(ActionType.Action, sageShortGcdRow)", SOURCE)
        self.assertIn("TryObserveSageShortNativeGcd(sageRecast, sageElapsed,", SOURCE)
        self.assertIn("if (gcd || sageRemaining >= recast - elapsed)", SOURCE)
        self.assertIn("UsesSageShortNativeGcd(job, action.Name) ? action.Row : 0", SOURCE)
        self.assertLess(SOURCE.index("manager->UseAction(ActionType.Action, action.Row, action.Target)"),
                        SOURCE.index("UsesSageShortNativeGcd(job, action.Name)"))

    def test_targetless_scholar_recovery_and_explicit_ast_card_do_not_replace_triage(self):
        self.assertIn("else if (gcd && job == 28)\n            action = RecoverFairy();", SOURCE)
        self.assertIn("MayPlayTargetlessCard(hasEnemy, need.Target != 0,", SOURCE)
        self.assertIn("var offGcd = weave || targetlessCard ||", SOURCE)
        self.assertIn("protectPlannedAction: action.Valid && (need.Target != 0 || gcd || targetlessCard)", SOURCE)
        self.assertIn("ally.GameObjectId != cardTarget || !IsCardPartyMember(cardTarget)", SOURCE)
