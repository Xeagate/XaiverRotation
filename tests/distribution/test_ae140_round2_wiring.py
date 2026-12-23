import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class Ae140Round2WiringTests(unittest.TestCase):
    def test_verified_scholar_release_is_opt_in_and_preserves_triage(self):
        text = (ROOT / "PvE" / "HealerAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn('AutoDissolveScholarUnion != true', text)
        self.assertLess(text.index("if (need.Target != 0)"), text.index("ChooseDissolveUnion() is { Valid: true }"))
        self.assertIn("fairy.OwnerId == actor.EntityId", text)
        self.assertIn("fairy.SubKind == (byte)BattleNpcSubKind.Pet", text)
        self.assertIn('manager->GetAdjustedActionId(unionRow) != XaiverHealerLivePolicy.DissolveUnionRow', text)
        self.assertIn('MayDissolveOwnFeyUnion', text)
        self.assertIn('Plugin.ScholarTankbusterSoon(actor.Position)', text)
        self.assertNotIn('Ready("Aetherpact"', text)
        cfg = (ROOT / "Configuration.cs").read_text(encoding="utf-8")
        self.assertIn("public bool AutoDissolveScholarUnion { get; set; }", cfg)
        panel = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn('if (row == 28)\n                Add("自動融光解除", DrawScholarUnionRelease);', panel)

    def test_live_ninja_utility_does_not_interrupt_or_complete_pending_cue(self):
        text = (ROOT / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        method = text.split("internal unsafe bool TryLiveSkill", 1)[1].split("private static bool CanApplyScopedReprisal", 1)[0]
        gate = method.split("if (cue.Job == 30 && action.IsRoleAction &&", 1)[1].split("var step", 1)[0]
        self.assertIn("XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(player)", gate)
        self.assertIn("return false;", gate)
        self.assertNotIn("FinishLiveSkill", gate)
