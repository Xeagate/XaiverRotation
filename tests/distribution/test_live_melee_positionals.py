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
        self.assertIn('!weave || !near || shortGcd || now < trueNorthPendingUntil', SOURCE)
        self.assertIn('Enabled("True North") || !XaiverPositional.NeedsTrueNorth(EnemyArc(), requiredPosition)', SOURCE)
        self.assertIn('Resolve(m, "True North", [])', SOURCE)
        self.assertIn("m->GetCurrentCharges(north.Id) == 0", SOURCE)
        self.assertIn("var checkRecast = !m->IsRecastTimerActive(ActionType.Action, north.Id)", SOURCE)
        self.assertIn("m->GetActionStatus(ActionType.Action, north.Id, Self, checkRecast) == 0", SOURCE)
        self.assertIn("if (action.Id == XaiverPositional.TrueNorthAction)", SOURCE)
        self.assertNotIn("UseAction", FACING)

    def test_positional_selection_does_not_override_buffs_forms_or_combo(self):
        self.assertIn("TrueNorthFor(nextDragoonGcd.Name)", SOURCE)
        self.assertIn("TrueNorthFor(mnkNext.Name)", SOURCE)
        self.assertIn("TrueNorthFor(samNext.Name)", SOURCE)
        self.assertIn("TrueNorthFor(upcomingSoul.Name)", SOURCE)
        self.assertIn("!sam.HasGetsu && !sam.HasKa && EnemyArc() == XaiverEnemyArc.Flank", SOURCE)
        self.assertIn('Remaining(XaiverReaperPolicy.EnhancedGibbet) > 0, ReaperFamilyEnabled("Gibbet", gibbet)', SOURCE)
        self.assertIn("EnemyArc() == XaiverEnemyArc.Rear ? rear : default, flank, rear);", SOURCE)
