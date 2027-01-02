import unittest
from pathlib import Path

SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
SAM = SOURCE.split("case 34: // Samurai:", 1)[1].split("case 39: // Reaper:", 1)[0]


class SamuraiHiganbana(unittest.TestCase):
    def test_live_refresh_reads_own_target_dot_and_reserves_one_sen(self):
        self.assertIn("Remaining(1228, true)", SAM)
        self.assertIn("samuraiHiganbanaTarget == enemy", SAM)
        self.assertIn("canUseMeikyo && !prepareHiganbanaSen", SAM)
        self.assertIn("HasSingleSen(sam.HasSetsu, sam.HasGetsu, sam.HasKa)", SAM)
        self.assertIn('openingStep.Action != "Higanbana" || singleSen', SAM)
        self.assertIn("singleSen, area, higanbanaLeft", SAM)
        self.assertIn('if (samStarter) planned = To("Yukikaze")', SAM)
        self.assertIn("XaiverSamuraiQuickPolicy.CanRefreshHiganbana(pendingRepeat, comboExpiring,", SAM)
        self.assertIn('if (flower.Name == "Higanbana") planned = flower;', SAM)

    def test_repeat_protection_precedes_higanbana_and_new_iaijutsu(self):
        self.assertIn("XaiverSamuraiQuickPolicy.ProtectRepeat(", SAM)
        self.assertIn("RepeatMorphGraceMilliseconds", SAM)
        self.assertLess(SAM.index("if (pendingRepeat && !planned.IsValid)"),
                        SAM.index('var flower = To("Iaijutsu","Higanbana")'))
        self.assertIn("if (!planned.IsValid && !pendingRepeat && (sen == 3", SAM)
        self.assertIn("!pendingRepeat && ogi.Name", SAM)

    def test_enpi_keeps_gcd_running_with_high_kenki_when_no_melee_spend_is_available(self):
        ranged = SAM.split("if (!near && !(gcd && outerArea))", 1)[1].split("var fugetsu", 1)[0]
        self.assertIn('MayUseRangedFiller(job, distance, near, gcd, rangedEngaged)', ranged)
        self.assertIn('pendingRepeat || meikyoActive', ranged)
        self.assertIn('action = First(outerFuga, XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged) ? Target("Enpi") : default)', ranged)
        self.assertNotIn('sam.Kenki', ranged)

    def test_meikyo_is_a_read_only_pre_pull_hint_and_respects_skill_switch(self):
        opener = SOURCE.split("MaySuggestMeikyoOpener", 1)[1].split("if (!near && job != 30", 1)[0]
        self.assertIn('Plugin.Condition[ConditionFlag.InCombat], meikyoActive) && Enabled("Meikyo Shisui")', opener)
        self.assertIn('Plugin.ObserveReadOnlyTeachingHint(prep.Id, prep.Name, now)', opener)
        self.assertNotIn("Submit(m,", opener)

    def test_full_opener_precedes_the_normal_solver_and_uses_native_receipts(self):
        self.assertIn("samuraiOpenedAt = activation.Resuming || !activation.ObservedPull", SOURCE)
        self.assertLess(SAM.index("samuraiOpening.Observe("), SAM.index("SelectSamuraiGcd("))
        self.assertIn("Enabled(step.Slot) && Enabled(step.Action)", SAM)
        self.assertIn("m->LastHandledActionSequence, now, OpenerStepEnabled", SAM)
        self.assertIn("openerCandidate.Name == openingStep.Action", SAM)
        self.assertIn("samuraiOpening.Submit(action.Name, gcd, sequenceBeforeSubmission, m->LastUsedActionSequence, now)", SOURCE)

    def test_basic_combo_blocks_meikyo_and_wins_last_gcd_over_new_burst(self):
        self.assertIn('var samStarter = Prev("Hakaze", "Gyofu");', SAM)
        self.assertIn('CanUseSamuraiMeikyo(meikyoActive, samComboInProgress)', SAM)
        self.assertIn('openingStep.Action != "Meikyo Shisui" || canUseMeikyo', SAM)
        self.assertIn('var meikyo = canUseMeikyo && !prepareHiganbanaSen ?', SAM)
        self.assertLess(SAM.index('if (!planned.IsValid && comboExpiring)'), SAM.index('var startOgi ='))
        priority = SAM.split('if (!planned.IsValid && comboExpiring)', 1)[1].split('CanRefreshHiganbana', 1)[0]
        self.assertLess(priority.index('!sam.HasKa ? To("Shifu")'), priority.index('!sam.HasSetsu ? To("Yukikaze")'))

    def test_zanshin_waits_for_observed_gcds_in_fixed_and_fallback_openers(self):
        self.assertIn('openingStep.Action != "Zanshin" || zanshinAfterOpenerGcds', SAM)
        self.assertIn('var zanshin = zanshinAfterOpenerGcds &&', SAM)
        self.assertIn('samuraiOpeningGcds.Observe(m->LastHandledActionSequence, now)', SAM)
        self.assertIn('if (gcd && !nativeWeave && samuraiOpenedAt >= 0)', SOURCE)
        self.assertIn('samuraiOpeningGcds.Submit(sequenceBeforeSubmission, m->LastUsedActionSequence, now)', SOURCE)

    def test_snow_moon_flower_teaching_preserves_the_exact_native_form(self):
        finisher = SAM.split('var iaijutsu = Resolve(m, "Iaijutsu",', 1)[1].split("planned = startOgi;", 1)[0]
        self.assertIn('"Midare Setsugekka", "Tendo Setsugekka"', finisher)
        self.assertIn("ForIaijutsu(iaijutsu.Name, sen, area)", finisher)
        self.assertIn("XaiverTeachingForecast.Ready(m, iaijutsu.Id, on)", finisher)
        self.assertIn("m->GetActionStatus(ActionType.Action, iaijutsu.Id, on) == 0", finisher)
        hotbars = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/XaiverTeachingHotbars.cs").read_text()
        self.assertIn("slot.CommandId == XaiverHotbarTeachingPolicy.SamuraiIaijutsuRoot", hotbars)
        self.assertIn("actions->GetAdjustedActionId(slot.CommandId)", hotbars)

    def test_shoha_waits_for_ikishoten_even_before_iaijutsu(self):
        hold = SAM.split("var holdShoha =", 1)[1].split("var prepareIkishoten", 1)[0]
        self.assertNotIn("samIaijutsuAhead", hold)
        self.assertIn('var ikishotenAllowed = !no120 && Enabled("Ikishoten")', SAM)
        self.assertIn("ikishotenNative.IsValid", hold)
        self.assertIn("sam.Kenki <= 50 || freeKenkiSpace.IsValid", hold)
        selection = SAM.split("action = First(openerMeikyo, zanshinExpiring", 1)[1]
        self.assertLess(selection.index("prepareIkishoten"), selection.index('holdShoha ? default : shoha'))
        self.assertLess(selection.index(", ikishoten,"), selection.index('holdShoha ? default : shoha'))
        self.assertIn('holdShoha ? default : shoha', selection)
        self.assertLess(selection.index("meditationAtRisk ? shoha : default"), selection.index("prepareIkishoten"))
