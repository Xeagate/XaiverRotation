from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src"


class OtherManualPositionals(unittest.TestCase):
    def test_manual_movement_verifies_native_skill_for_the_remaining_four_jobs(self):
        plugin = (ROOT / "DalamudPlugin/Plugin.cs").read_text()
        self.assertIn(": XaiverVerifiedOtherMeleePositionals.Read(actor, target)", plugin)
        native = (ROOT / "DalamudPlugin/PvE/XaiverVerifiedOtherMeleePositionals.cs").read_text()
        self.assertIn("ReadVerifiedDragoonPositional(actor, target, out var exact)", native)
        self.assertIn("DragoonPositionalParentRow(exact), exact", native)
        self.assertIn("Key(exact) == candidate && Plugin.AllowsSkill(root, exact)", native)
        self.assertIn("GetActionStatus(ActionType.Action, exact, target", native)
        self.assertIn("IsNativeUsable(job, XaiverPveActionIdentity.Key(rearRow), targetId)", plugin)

    def test_viper_manual_and_dummy_recovery_do_not_override_an_active_twin_or_tail(self):
        manual = (ROOT / "DalamudPlugin/PvE/XaiverManualPositionalPreview.cs").read_text()
        case = manual.split("case 41:", 1)[1].split("default:", 1)[0]
        self.assertLess(case.index("if (viper.SerpentCombo != 0"), case.index("DreadCombo.HuntersCoil"))
        self.assertIn("ViperRearPositionalRow(Read(actor, target))", manual)

    def test_ninja_legacy_rear_burst_requires_actual_personal_cooldown(self):
        policy = (ROOT / "RotationEngine/PvE/XaiverOtherMeleePositionalPolicy.cs").read_text()
        native = (ROOT / "DalamudPlugin/PvE/XaiverVerifiedOtherMeleePositionals.cs").read_text()
        self.assertIn('RequiresOwnRecast(string? action) => action == "Trick Attack"', policy)
        self.assertIn("RequiresOwnRecast(candidate)) == 0", native)
