from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class RotationFollowupWiring(unittest.TestCase):
    def test_fallbacks_are_not_movement_or_prepull(self):
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        self.assertIn("(target.StatusFlags & StatusFlags.InCombat) != 0", melee)
        self.assertIn('XaiverNinjaBurstPolicy.CanUseRangedFallback(', melee)
        self.assertIn('NinjaOption(XaiverMeleeQuickOption.Ranged), manualMudra, holdPlainMudraForKassatsu', melee)
        self.assertIn('action = Target("Throwing Dagger");', melee)
        self.assertIn('Morph("Soulsow", "Harvest Moon")', melee)
        self.assertNotIn('Target("Soulsow")', melee)
        self.assertIn("XaiverReaperMovementObservation.MayCastHarpe(", melee)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, harpe.Id)", melee)
        self.assertIn("reaperQuick.Has(XaiverMeleeQuickOption.Ranged), reaperStationary", melee)
        self.assertIn("baseCycle > 0 && XaiverWeaveBudget.IsShortCycle(baseCycle)", melee)
        self.assertIn('job.Row == 39 && a.RowId == 24388', (ROOT / "XaiverSkillPanel.cs").read_text())

    def test_live_conditions_feed_shared_policies(self):
        ranged = (ROOT / "PvE/RangedLivePreview.cs").read_text()
        self.assertNotIn("HawksEyeActive:", ranged)
        self.assertNotIn("voiceExpected", ranged)
        self.assertIn('var timing = new XaiverDancerTiming(devilmentExpected', ranged)
        self.assertIn('timing: timing', ranged)
        healer = (ROOT / "PvE/HealerAutoRotation.cs").read_text()
        self.assertLess(healer.index("if (need.Target != 0)"),
                        healer.index("XaiverMpRecovery.MayUseLucid("))
        self.assertIn("protectPlannedAction: action.Valid && (need.Target != 0 || gcd || targetlessCard)", healer)
        self.assertIn("!manager->UseAction(ActionType.Action, action.Row, action.Target)", healer)


    def test_lucid_is_pinned_and_submitted_in_both_live_adapters(self):
        caster = (ROOT / "PvE/CasterAutoRotation.cs").read_text()
        healer = (ROOT / "PvE/HealerAutoRotation.cs").read_text()
        for source in (caster, healer):
            self.assertIn("XaiverLocalActionRows.KnownPveRows()", source)
            self.assertIn("row.RowId == XaiverMpRecovery.LucidRow", source)
            self.assertIn("XaiverMpRecovery.SupportsLucid(selectedJob)", source)
            self.assertIn("XaiverMpRecovery.MayUseLucid(job, actor.Level, actor.CurrentMp,", source)
            self.assertIn("XaiverMpRecovery.LucidStatus", source)
            lucid = source.index("XaiverMpRecovery.MayUseLucid(")
            submit = source.index("Plugin.TrainingBlocksSubmission", lucid)
            self.assertIn("actor.GameObjectId", source[lucid:submit])
            self.assertIn("else if (!offGcd)", source[submit:])
            self.assertIn("Plugin.AllowsSkill(", source[lucid:submit])
        self.assertIn("job == 25 && Plugin.JobGauges.Get<BLMGauge>().InAstralFire", caster)
        self.assertIn("protectPlannedAction: gcd && choice.Valid", caster)

    def test_outer_area_and_ranged_fallback_preserve_real_native_constraints(self):
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        self.assertIn("MayUseOuterArea(job, distance, area, engaged)", melee)
        self.assertIn("gcd && outerArea", melee)
        self.assertIn("!action.IsValid && (near || outerArea)", melee)
        self.assertIn("outerArea && useAoeButtons && !inVice ? ViperBasic(true)", melee)
        self.assertIn("near && !Plugin.IsTraining && Plugin.Condition[ConditionFlag.InCombat] && samuraiOpening.Observe", melee)
        self.assertIn("CanUseRangedFiller(inVice && !areaViceBlocked, reawakened", melee)
        for source in (melee, tank):
            self.assertIn("XaiverNativeHostileRange.Allows(action.Id, action.Target)", source)
            self.assertIn("Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)", source)
        self.assertIn("!outerPack && canUseShortRangedAnchor && !continuationPending", tank)
        self.assertIn("outsideMelee && gun.AmmoComboStep != 0", tank)
        self.assertIn("job != XaiverTankJob.DarkKnight && area && outsideMelee", tank)
