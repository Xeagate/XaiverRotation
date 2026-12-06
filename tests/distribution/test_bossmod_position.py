import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModPositionTests(unittest.TestCase):
    def test_bridge_only_owns_one_temporary_bossmod_setting(self):
        bridge = (SRC / "PvE/XaiverBossModPositionBridge.cs").read_text()
        for endpoint in ("BossMod.Configuration.SetTransient", "BossMod.AI.IsNavigating", "BossMod.AI.GetPreset",
                         "BossMod.Hints.IsPositionSafe", "BossMod.AI.NaviTargetPos"):
            self.assertIn(endpoint, bridge)
        self.assertIn('["AIConfig", "DesiredPositional", value]', bridge)
        self.assertIn('Read("MovementMode") != "PositionalOnly"', bridge)
        self.assertIn("MayRestore(current, owned)", bridge)
        self.assertIn("!isSafe.InvokeFunc(actorPosition)", bridge)
        self.assertIn("!isSafe.InvokeFunc(next)", bridge)
        self.assertLess(bridge.index("!isSafe.InvokeFunc(actorPosition)"), bridge.index("Set(goal)"))
        for forbidden in ("AI.SetPreset", "ClearTransient", "ProcessCommand", "SetPosition", "UseAction"):
            self.assertNotIn(forbidden + '"' if forbidden == "ClearTransient" else forbidden, bridge)

    def test_rotation_wait_then_native_true_north_are_separate_from_prediction(self):
        source = (SRC / "PvE/MeleeAutoRotation.cs").read_text()
        gate = source.split("if (gcd) PreviewPosition(action);", 1)[1].split("// Jump-style", 1)[0]
        self.assertLess(gate.index("if (stillWaiting) return;"), gate.index('Around("True North")'))
        self.assertIn("Plugin.UseTrueNorthForPositionals", gate)
        self.assertIn("north.Id == XaiverPositional.TrueNorthAction && Submit", gate)
        plugin = (SRC / "Plugin.cs").read_text()
        self.assertIn("UpdateBossModPosition(now);", plugin)
        self.assertIn("autoRotation.SelectedEncounterTarget == targetId", plugin)
        self.assertIn("TeachingPreviewSuggestion.Read(now)", plugin)
        self.assertIn("XaiverBossModPositionalPolicy.MayRequest(sameTarget, facing, need)", plugin)
        ui = (SRC / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn('BossModPosition, "AI身位"', ui)
        self.assertIn('Plugin.ToggleBossModAiWindow()', ui)
        self.assertIn('CommandManager.ProcessCommand("/bmrai ui")', plugin)
        self.assertIn("bossModPosition.Dispose()", plugin)
