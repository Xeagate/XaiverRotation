import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
FACING = (ROOT / "src/DalamudPlugin/PvE/XaiverMeleeFacing.cs").read_text(encoding="utf-8")


class LiveMeleePositionals(unittest.TestCase):
    def test_facing_uses_enemy_rotation_native_omni_and_observed_ignore(self):
        self.assertIn("actor.Position - target.Position", FACING)
        self.assertIn("target.Rotation, !npc.IsOmnidirectional", FACING)
        self.assertIn("XaiverPositional.TrueNorthStatus", FACING)
        self.assertIn("XaiverPositional.DirectionalDisregardStatus", FACING)
        self.assertIn("return XaiverEnemyArc.Unknown;", FACING)

    def test_legal_weave_only_for_confident_wrong_arc(self):
        self.assertIn("!Plugin.UseTrueNorthForPositionals || !weave || !near", SOURCE)
        self.assertIn("XaiverPositional.MayUseTrueNorthInWindow(weavesUsed, remaining, shortGcd", SOURCE)
        self.assertIn("!XaiverPositional.NeedsTrueNorth(EnemyArc(), requiredPosition)", SOURCE)
        self.assertIn('Resolve(m, "True North", [])', SOURCE)
        self.assertIn("var nativeReady = m->GetActionStatus(ActionType.Action, north.Id, Self) == 0", SOURCE)
        self.assertIn("m->GetCurrentCharges(north.Id) == 0", SOURCE)
        self.assertIn("m->GetActionStatus(ActionType.Action, north.Id, Self, false) != 0", SOURCE)
        self.assertIn("if (action.Id == XaiverPositional.TrueNorthAction)", SOURCE)
        self.assertNotIn("UseAction", FACING)

    def test_monk_rechecks_native_timing_without_bypassing_it(self):
        self.assertIn("monkTiming ? XaiverMonkTiming.PollMilliseconds", SOURCE)
        self.assertIn("if (monkTiming) nextAttempt = now + XaiverMonkTiming.BusyPollMilliseconds", SOURCE)
        self.assertIn("monkTiming ? XaiverMonkTiming.AfterAcceptedMilliseconds", SOURCE)
        self.assertIn("m->ActionQueued || Plugin.WaitingForActionConfirmation(m, now) || !float.IsFinite(m->AnimationLock)", SOURCE)
        self.assertIn("m->AnimationLock > 0", SOURCE)

    def test_positional_selection_does_not_override_buffs_forms_or_combo(self):
        self.assertIn("TrueNorthFor(nextDragoonGcd)", SOURCE)
        self.assertIn("TrueNorthFor(mnkNext)", SOURCE)
        self.assertIn("TrueNorthFor(samNext)", SOURCE)
        self.assertIn("TrueNorthFor(upcomingSoul)", SOURCE)
        self.assertIn("MeikyoFinisherOrder(actor.Level, sam.HasGetsu,", SOURCE)
        self.assertIn("sam.HasKa, sam.HasSetsu, fugetsu, fuka, EnemyArc()", SOURCE)
        self.assertIn('Remaining(XaiverReaperPolicy.EnhancedGibbet) > 0, ReaperFamilyEnabled("Gibbet", gibbet)', SOURCE)
        self.assertIn("EnemyArc() == XaiverEnemyArc.Rear ? rear : default, flank, rear);", SOURCE)

    def test_true_north_is_high_priority_without_breaking_urgent_sequences(self):
        self.assertIn("m->GetActionStatus(ActionType.Action, upcoming.Id, enemy, false) != 0", SOURCE)
        self.assertIn("First(TrueNorthFor(mnkNext), chakraAtRisk", SOURCE)
        self.assertIn("? SelectMonkGcd(out blockedPosition) : default", SOURCE)
        dragoon = SOURCE.split("case 22: // Dragoon:", 1)[1].split("case 30: // Ninja:", 1)[0]
        self.assertLess(dragoon.index("focusNext ? focusSpend : default"),
                        dragoon.index("TrueNorthFor(nextDragoonGcd)"))
        self.assertIn("steerForRearTrick ? default : TrueNorthFor(ninjaComboNext)", SOURCE)
        self.assertIn("ninjaComboNorth, shadowComboAtRisk ? ninkiDamage : default, spendBeforeMeisui, meisui", SOURCE)
        self.assertIn("XaiverWeaveBudget.CanFitTwo(remaining) ? TrueNorthFor(trickReady, beforeAbility: true)", SOURCE)
        self.assertIn("zanshinExpiring ? zanshin : default, TrueNorthFor(samNext)", SOURCE)
        self.assertIn("First(TrueNorthFor(upcomingSoul), arcane, prealign ? enshroudAction : default,", SOURCE)
        self.assertIn("First(followup, TrueNorthFor(upcoming), ire)", SOURCE)
        self.assertIn("First(ViperBeforeBasic(), PlanViperBasic())", SOURCE)

    def test_early_position_hint_is_display_only_and_runs_during_preceding_gcd(self):
        source = SOURCE.split("private unsafe void ForecastPosition", 1)[1].split("private unsafe ActionChoice Resolve", 1)[0]
        self.assertIn("lastPositionForecastTarget != target.GameObjectId", source)
        self.assertIn("XaiverPositionalForecast.AfterWeaponskill", source)
        self.assertIn("XaiverPositionalForecast.VerifiedMorph", source)
        for operation in ("UseAction", "SetTarget", "Submit(", "Position =", "TrueNorthFor("):
            self.assertNotIn(operation, source)
        before_dispatch = SOURCE.split("if (gcd) PreviewPosition(action);", 1)[1]
        self.assertIn("lastPositionForecastTarget = enemy;\n                ForecastPosition(m, actor, target, now, area);", before_dispatch)
