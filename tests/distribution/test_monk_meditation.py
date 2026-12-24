import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class MonkMeditationTests(unittest.TestCase):
    def test_monk_spends_a_free_gcd_only_after_ranged_checks(self):
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        handling = melee.split("case 20: // Monk:", 1)[1].split("ActionChoice SelectMonkGcd", 1)[0]
        self.assertLess(handling.index("var farFire = MonkFireReply()"), handling.index("XaiverMonkMeditation.CanMeditate"))
        self.assertIn('Around("Steeled Meditation", "Forbidden Meditation")', handling)
        self.assertIn("monk.Chakra, distance, area, action.IsValid", handling)
        self.assertIn("never record it as a form/weapon combo step", handling)

    def test_out_of_combat_preparation_has_no_target_and_keeps_receipt_boundaries(self):
        driver = (ROOT / "PvE/CombatAutoRotation.cs").read_text()
        prep = (ROOT / "PvE/MonkPreparation.cs").read_text()
        waiting = driver.split("== XaiverRotationPhase.WaitingForCombat", 1)[1].split("if (alive && armed.Job == 31", 1)[0]
        self.assertIn('!quick.Has(XaiverMeleeQuickOption.NoMeditation)', waiting)
        self.assertIn('!Plugin.TimelineExecutor.RetryPending', waiting)
        self.assertIn('monkPreparation.TryPrepare(actor, now', waiting)
        self.assertIn('return; // Do not submit a selected-pull action in the same frame.', waiting)
        self.assertIn('XaiverMonkMeditation.CanPrepare(meditationEnabled, actor.ClassJob.RowId', prep)
        self.assertIn('GetAdjustedActionId(root)', prep)
        self.assertIn('XaiverMonkMeditation.Steeled => "Steeled Meditation"', prep)
        self.assertIn('XaiverMonkMeditation.Forbidden => "Forbidden Meditation"', prep)
        self.assertIn('Plugin.WaitingForActionConfirmation(manager, now)', prep)
        self.assertIn('manager->GetActionStatus(ActionType.Action, row, Self)', prep)
        self.assertIn('manager->UseAction(ActionType.Action, row, Self)', prep)
        self.assertNotIn("TargetManager", prep)

    def test_standalone_monk_uses_same_self_only_sender(self):
        driver = (ROOT / "PvE/CombatAutoRotation.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        standalone = driver.split("internal bool TryStandaloneMonkPreparation", 1)[1].split("public void Update", 1)[0]
        self.assertIn("if (IsEnabled", standalone)
        self.assertIn("Plugin.TimelineExecutor.Active", standalone)
        self.assertIn("Plugin.TimelineExecutor.RetryPending", standalone)
        self.assertIn("quick.Has(XaiverMeleeQuickOption.FormShift) && HasMonkFormShiftTarget()", standalone)
        self.assertIn("!quick.Has(XaiverMeleeQuickOption.NoMeditation)", standalone)
        self.assertIn("Plugin.TargetManager.Target is IBattleNpc target && XaiverPveTarget.IsAttackable(target)", standalone)
        self.assertIn("if (autoRotation.TryStandaloneMonkPreparation(actor, now))", plugin)

    def test_auto_can_charge_on_selected_distant_hostile_without_retargeting(self):
        driver = (ROOT / "PvE/CombatAutoRotation.cs").read_text()
        fallback = driver.split("private IBattleNpc? SelectedDistantMonkTarget", 1)[1].split("public void Update", 1)[0]
        self.assertIn("Plugin.TargetManager.Target is not IBattleNpc target", fallback)
        self.assertIn("!XaiverPveTarget.IsAttackable(target)", fallback)
        self.assertIn("armed.Job != 20", fallback)
        self.assertIn("?? SelectedDistantMonkTarget(actor)", driver)
        self.assertIn("melee.Update(actor, distantMonkTarget); // No retarget", driver)
