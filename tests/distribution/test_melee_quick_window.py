from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class MeleeQuickWindow(unittest.TestCase):
    def test_each_job_shares_real_switches_between_surfaces(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        adapter = (ROOT / "PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        shared = ui.split("else if (row == Ninja)", 1)[1].split("void Add(string label", 1)[0]
        self.assertEqual(shared.count('Add("AOE", DrawArea)'), 4)
        self.assertEqual(shared.count('Add("真北", DrawTrueNorth)'), 4)
        for name in ("Bunshin", "Suiton", "Enshroud", "HarvestMoon", "DualDot", "Drakesbane", "NoBalance", "Pool"):
            key = f"XaiverMeleeQuickOption.{name}"
            self.assertIn(key, shared)
            self.assertIn(key, adapter)
        self.assertIn("configuration.MeleeQuickOptionsByJob[row] = XaiverMeleeQuickPolicy.Toggle", ui)
        self.assertIn("prior.Has(flag) != invert, !pvp", ui)
        self.assertIn("var lit = clickable && enabled;", ui)
        self.assertNotIn('"開啟"', ui)
        self.assertNotIn('"關閉"', ui)

    def test_auto_form_shift_is_shared_and_sent_only_as_self_preparation(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        runner = (ROOT / "PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")
        prep = (ROOT / "PvE/MonkPreparation.cs").read_text(encoding="utf-8")
        self.assertIn('XaiverMeleeQuickOption.FormShift, "自動演武"', ui)
        waiting = runner.split("== XaiverRotationPhase.WaitingForCombat", 1)[1].split("var dragonLine", 1)[0]
        for gate in ("!timelineOwnsActions", "!Plugin.TimelineExecutor.Active", "!Plugin.IsTraining",
                     "XaiverMeleeQuickOption.FormShift", "monkPreparation.TryFormShift"):
            self.assertIn(gate, waiting)
        self.assertIn("UseAction(ActionType.Action, row, Self)", prep)
        self.assertIn("!Plugin.AllowsSkill(row, automaticBurst: false)", prep)
        self.assertNotIn("TargetManager", prep)

    def test_positional_hint_is_visual_only(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        hint = ui.split("private static void DrawPositionalHint()", 1)[1].split("private void DrawTrueNorth()", 1)[0]
        self.assertIn("XaiverMeleeFacing.Read(actor, target)", hint)
        for forbidden in ("UseAction", "SetTarget", "Position =", "Teleport"):
            self.assertNotIn(forbidden, hint)
