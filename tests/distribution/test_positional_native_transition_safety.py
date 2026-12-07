from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[2]
PVE = ROOT / "src/DalamudPlugin/PvE"


class PositionalNativeTransitionSafetyTests(unittest.TestCase):
    def test_native_mudra_transformation_cancels_goal_before_status_is_seen(self):
        plug = (PVE.parent / "Plugin.cs").read_text()
        guard = plug.split("if (XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))", 1)[1]
        early = guard.split("var job = actor.ClassJob.RowId;", 1)[0]
        self.assertIn("Offer(null, 0, default, now", early)
        self.assertIn("return;", early)
        native = (PVE / "XaiverManualPositionalPreview.cs").read_text()
        sensor = native.split("bool HasActiveNinjaMudraOrTenChiJin", 1)[1].split("ReadVerifiedDummyRearRow", 1)[0]
        self.assertIn("status.SourceId == actor.EntityId", sensor)
        self.assertIn("XaiverNinjaBurstPolicy.HasNativeSequenceMorph", sensor)
        self.assertIn("manager->GetAdjustedActionId(XaiverNinjaTenChiJin.Jin)", sensor)
        self.assertIn("if (HasActiveNinjaMudraOrTenChiJin(actor)) return null;", native)

    def test_dragoon_checks_action_root_and_upgrade_before_offering_movement(self):
        native = (PVE / "XaiverManualPositionalPreview.cs").read_text()
        gate = native.split("ReadVerifiedDragoonPositional", 1)[1].split("string? Read(", 1)[0]
        order = ["Plugin.AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(exact), exact)",
                 "GetActionStatus(ActionType.Action, exact, target.GameObjectId, false)", "row = exact;"]
        self.assertEqual(sorted(gate.index(item) for item in order), [gate.index(item) for item in order])
