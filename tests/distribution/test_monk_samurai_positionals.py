import unittest
from pathlib import Path

SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
MONK = SOURCE.split("case 20: // Monk:", 1)[1].split("case 22: // Dragoon:", 1)[0]
SAM = SOURCE.split("case 34: // Samurai:", 1)[1].split("case 39: // Reaper:", 1)[0]


class MonkSamuraiPositionals(unittest.TestCase):
    def test_monk_ai_only_uses_live_balance_candidate_on_preceding_weave(self):
        weave = MONK.split("var previewPosition", 1)[1]
        self.assertIn("Plugin.WantsPositionalForecast(job)", weave)
        self.assertNotIn("MonkOption(XaiverMeleeQuickOption.Position)", weave)
        self.assertIn("SelectMonkGcd(out blockedPosition)", weave)
        self.assertIn("PreviewPosition(mnkNext, blocked: blockedPosition)", weave)

    def test_samurai_lookahead_and_execution_share_positional_choices(self):
        selector = SAM.split("ActionChoice SelectSamuraiGcd", 1)[1]
        self.assertIn("SelectSamuraiGcd(preview: false, out var waitingOnRepeat)", selector)
        self.assertIn("SelectSamuraiGcd(preview: true, out blockedPosition)", selector)
        self.assertIn("PreviewPosition(samNext, blocked: blockedPosition)", selector)
        self.assertIn("GetActionStatus(ActionType.Action, candidate.Id, on, false) == 0", selector)
        self.assertLess(selector.index("CanDelayRepeatForCombo"), selector.index("if (pendingRepeat && !planned.IsValid)"))
        self.assertIn('Prev("Jinpu") ? To("Gekko") : To("Kasha")', selector)
        self.assertIn("if (!preview && samuraiRepeatWaitAt < 0) samuraiRepeatWaitAt = now;", selector)

    def test_samurai_blocked_repeat_disarms_movement_not_a_fabricated_finisher(self):
        dispatch = SAM.split("action = SelectSamuraiGcd(preview: false", 1)[1]
        self.assertIn("PreviewPosition(default, blocked: true);", dispatch)
        self.assertNotIn("samIaijutsuAhead", SAM)
        self.assertIn("return planned;", SAM)

    def test_out_of_reach_cancels_verified_job_before_lock_or_repeat_can_return(self):
        update = SOURCE.split("public unsafe void Update(IPlayerCharacter actor, IBattleNpc target)", 1)[1]
        self.assertIn("job is 20 or 34 ? ReadDistance()", update)
        invalidate = update.index("!XaiverMonkSamuraiPositionals.InReach(observedDistance)")
        self.assertLess(invalidate, update.index("if (now < nextAttempt"))
        self.assertLess(invalidate, update.index("m->ActionQueued"))
        self.assertIn("Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now);", update)

    def test_samurai_can_spend_true_north_in_legal_last_weave_not_after_ready_gcd(self):
        self.assertIn("job is not (20 or 22 or 34 or 39) || !XaiverDragoonPolicy.MayWeaveMovementTrueNorth(remaining)", SOURCE)
        self.assertIn("if (job is not (20 or 22 or 34 or 39) && XaiverBossModPositionalPolicy.UseTrueNorthFallback(", SOURCE)
        self.assertIn("WithinSamuraiGcdHandoff(enemy == samuraiLastWeaponskillTarget,", SOURCE)
        self.assertIn("samuraiLastWeaponskillTarget = 0;", SOURCE)
        self.assertIn("if (job == 34) samuraiLastWeaponskillTarget = enemy;", SOURCE)
        self.assertEqual(SOURCE.count("samuraiLastWeaponskillTarget ="), 2)

    def test_accepted_state_changing_weave_withdraws_pre_weave_positional(self):
        accepted = SOURCE.split("if (action.IsValid && (gcd || nativeWeave && actionFitsWeave)", 1)[1]
        self.assertIn("if (nativeWeave && XaiverMonkSamuraiPositionals.Supersedes(job, actor.Level, action.Name))", accepted)
        self.assertIn("PreviewPosition(default, blocked: true);", accepted)

    def test_manual_movement_uses_exact_enabled_native_action_without_expanding_manual_hints(self):
        plugin_path = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/Plugin.cs"
        bridge = plugin_path.read_text(encoding="utf-8").split("private void UpdateBossModPosition", 1)[1]
        self.assertIn("if (!autoRotation.IsEnabled && job != 22)\n                    need = XaiverPositional.ForAction(job is (20 or 34)", bridge)
        self.assertIn("XaiverVerifiedMonkSamuraiPositionals.Read(actor, target)", bridge)
        manual_path = plugin_path.parent / "PvE/XaiverManualPositionalPreview.cs"
        self.assertNotIn("Plugin.AllowsSkill", manual_path.read_text(encoding="utf-8"))
        native = (plugin_path.parent / "PvE/XaiverVerifiedMonkSamuraiPositionals.cs").read_text(encoding="utf-8")
        self.assertIn("m->GetAdjustedActionId(root)", native)
        self.assertIn("Plugin.AllowsSkill(root, adjusted)", native)
        self.assertIn("GetActionStatus(ActionType.Action, adjusted, target.GameObjectId, false) == 0", native)
        self.assertIn("VerifyCoeurl(coeurl)", native)
        self.assertIn('"Demolish" => (66u, 66u)', native)
        self.assertIn("VerifyCoeurl(flank)", native)
        self.assertIn('"Pouncing Coeurl" => (56u, 36947u)', native)
        self.assertIn("Plugin.AllowsSkill(root, exact)", native)
        self.assertIn("sam.HasGetsu, sam.HasKa, sam.HasSetsu", native)
        self.assertIn("if (!VerifyAvailable(finisher, SamuraiRoot(finisher))) continue;", native)
        self.assertIn("XaiverPositionalNeed.None ? null : finisher", native)
        for forbidden in ("UseAction", "SetTarget", "Teleport", "Position ="):
            self.assertNotIn(forbidden, native)
