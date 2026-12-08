from pathlib import Path
import unittest


class PrecombatModeWiring(unittest.TestCase):
    def test_only_live_session_activates_after_both_combat_and_target(self):
        d = Path(__file__).parents[2] / "src/DalamudPlugin"
        src = (d / "PvE/CombatAutoRotation.cs").read_text()
        start = src.split("public void Start(bool areaMode, bool automatic = false, bool allowInitialSelection = true)", 1)[1].split("private bool ActivateSession", 1)[0]
        self.assertIn("var nextMode = automatic ? XaiverFloatingMode.Auto : XaiverFloatingMode.Manual", start)
        self.assertIn("mode.Select(nextMode)", start)
        self.assertNotIn("ActivateSession(", start)
        self.assertNotIn("ConditionFlag.InCombat", start.replace(
            "observedPeaceBeforePull = !Plugin.Condition[ConditionFlag.InCombat];", ""))
        update = src.split("public void Update(bool timelineOwnsActions = false)", 1)[1]
        self.assertLess(update.index("XaiverRotationPhase.WaitingForCombat"), update.index("ActivateSession(next, first)"))
        self.assertLess(update.index("if (first == null &&"), update.index("ActivateSession(next, first)"))
        self.assertLess(update.index("if (timelineOwnsActions)"), update.index("ActivateSession(next, first)"))
        self.assertIn("mode.Select(XaiverFloatingMode.Off)", src)
        self.assertIn("if (!autoRotation.IsEnabled)", (d / "Plugin.cs").read_text())
