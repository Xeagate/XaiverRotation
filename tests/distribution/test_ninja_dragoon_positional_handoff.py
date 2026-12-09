from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[2]
PVE = ROOT / "src/DalamudPlugin/PvE"


class NinjaDragoonPositionalHandoffTests(unittest.TestCase):
    def test_legacy_trick_is_bounded_to_an_admitted_weave_and_not_clobbered(self):
        melee = (PVE / "MeleeAutoRotation.cs").read_text()
        handoff = melee.split("var steerForRearTrick =", 1)[1].split("var dream =", 1)[0]
        self.assertIn("strikeNow.Id, actor.Level, shadowForTarget, strikeNow.Target == enemy", handoff)
        self.assertIn("!kassatsu.IsValid && !canLead", handoff)
        self.assertIn("PreviewPosition(strikeNow)", handoff)
        self.assertIn("!Plugin.IsTeachingProbe && now >= trueNorthPendingUntil", handoff)
        self.assertIn("MayWaitForRearTrick(remaining, shadowWalker)", handoff)
        self.assertIn("ShouldWaitForBossModPosition(job, target, XaiverPositionalNeed.Rear", handoff)
        self.assertIn("steerForRearTrick ? default : TrueNorthFor(ninjaComboNext)", handoff)
        self.assertIn("if (action.Id == XaiverNinjaBurstPolicy.RearTrickAction) BlockNinjaPosition();", melee)
        self.assertLess(melee.index("Remaining(XaiverNinjaTenChiJin.ActiveStatus) > 0"),
                        melee.index("var steerForRearTrick ="))

    def test_dragoon_mixed_mode_reads_native_combo_not_provisional_forecast(self):
        plugin = (PVE.parent / "Plugin.cs").read_text()
        recover = plugin.split("if (sameTarget && job == 22", 1)[1].split("var facing =", 1)[0]
        dragoon = recover.split("// As with DRG", 1)[0]
        self.assertIn("need == XaiverPositionalNeed.None", dragoon)
        self.assertNotIn("ReadDragoonDisplay", dragoon)
        self.assertIn("ReadVerifiedDragoonPositional(actor, target, out var comboRow, forPosition: true)", dragoon)
        self.assertIn("AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(comboRow), comboRow)", dragoon)
        self.assertNotIn("HasEffectivePositionalAreaRoute", dragoon)
        native = (PVE / "XaiverManualPositionalPreview.cs").read_text()
        reader = native.split("string? ReadVerifiedDragoonPositional", 1)[1].split("string? Read(", 1)[0]
        self.assertIn("DragoonCurrentPositional(actor.Level, nativePrevious, acceptedPrevious)", reader)
        self.assertIn("GetActionStatus(ActionType.Action, exact, target.GameObjectId, checkRecast)", reader)
        self.assertIn("GetAdjustedActionId(XaiverPositionalForecast.DragoonPositionalParentRow(exact))", reader)
        self.assertIn("!checkRecast && forPosition && XaiverPositionalForecast.IsDragoonClawOrWheel(exact)", reader)
        self.assertIn("canPreview || manager->GetActionStatus", reader)
        self.assertIn("ReadVerifiedDragoonPositional(actor, target, out _, forPosition: true)", native)
        melee = (PVE / "MeleeAutoRotation.cs").read_text()
        self.assertIn("committedDragoonStep, forPosition: true", melee)
        self.assertIn("lastDragoonStep, checkRecast: gcd", melee)

    def test_dragoon_display_does_not_replace_live_rotation_or_movement(self):
        plugin = (PVE.parent / "Plugin.cs").read_text()
        display = plugin.split("private void UpdatePositionalDisplayFallback", 1)[1].split("private void UpdateBossModPosition", 1)[0]
        movement = plugin.split("private void UpdateBossModPosition", 1)[1].split("var facing =", 1)[0]
        teaching = plugin.split("private void DrawTeachingHotbars()", 1)[1]
        self.assertIn("ReadDragoonDisplay", display)
        self.assertNotIn("ReadDragoonDisplay", movement)
        self.assertIn("? ready : actualDragoon ? null : candidate", teaching)
        melee = (PVE / "MeleeAutoRotation.cs").read_text()
        self.assertIn("Plugin.IsTeachingProbe && XaiverTeachingForecast.Active && gcd", melee)

