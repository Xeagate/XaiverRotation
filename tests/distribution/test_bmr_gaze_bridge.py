from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"

class BossModGazeBridge(unittest.TestCase):
    def test_gaze_guard_precedes_ready_trace_and_preserves_training(self):
        source = (ROOT / "Plugin.cs").read_text(encoding="utf-8-sig")
        dispatch = source.split("bool TrainingBlocksSubmission(", 1)[1].split("private static bool BossModGazeBlocksSubmission", 1)[0]
        self.assertLess(dispatch.index("if (teachingProbeOnly)"), dispatch.index("BossModGazeBlocksSubmission(effective)"))
        self.assertLess(dispatch.index("BossModGazeBlocksSubmission(effective)"), dispatch.index("NextAction.Observe"))
        gate = source.split("private static bool BossModGazeBlocksSubmission", 1)[1].split("private static bool OwnNativeStatusBlocksSubmission", 1)[0]
        for required in ("ClientState.IsPvP", "Transitioning", "ViewingCutscene", "ContentFinderCondition.RowId == 0",
                         "ConditionFlag.InCombat", "CurrentHp: > 0", "ShouldHoldActionForGaze(actor.GameObjectId)"):
            self.assertIn(required, gate)
        for side_effect in ("UseAction(", "FaceDirection(", "EncounterWatchLists", "TargetManager."):
            self.assertNotIn(side_effect, gate)

    def test_missing_provider_is_not_a_block(self):
        bridge = (ROOT / "PvE/XaiverBossModPositionBridge.cs").read_text(encoding="utf-8-sig")
        self.assertIn("BossMod.Hints.ShouldHoldExternalActionForGaze", bridge)
        method = bridge.split("bool ShouldHoldActionForGaze(", 1)[1].split("bool ReadPanel", 1)[0]
        self.assertIn("!Installed", method)
        self.assertIn("holdForGaze.HasFunction && holdForGaze.InvokeFunc(actorId)", method)
        self.assertIn("catch { return false; }", method)
