import re
import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class NextHudPostCombatTests(unittest.TestCase):
    def read(self, name):
        return (SRC / name).read_text(encoding="utf-8")

    def test_real_target_reaches_report_in_all_submitters(self):
        for path in [*SRC.glob("PvE/*AutoRotation.cs"), SRC / "XaiverTimelineExecutor.cs"]:
            code = path.read_text(encoding="utf-8")
            if "->UseAction(" not in code:
                continue
            guard = re.search(r"TrainingBlocksSubmission\([^,]+, [^,]+, ([^,)]+)(?:, itemProposal: true)?\)", code)
            self.assertIsNotNone(guard, path)
            self.assertIn(guard[1], {"action.Target", "choice.Target", "target"}, path)
        plugin = self.read("Plugin.cs")
        self.assertIn("NextAction.Accepted()", plugin)
        self.assertIn("NextAction.Observe(row, label, target", plugin)
        readout = self.read("ControlWidgets.cs").split("internal static unsafe void DrawNextAction", 1)[1].split("public static void DrawTrace", 1)[0]
        self.assertIn("ObjectTable.SearchById(target)", readout)
        for action in ("->UseAction(", "TargetManager.Target =", "Trace.Accepted"):
            self.assertNotIn(action, readout)

    def test_timer_is_opt_in_and_checked_before_native_timeline(self):
        plugin = self.read("Plugin.cs")
        rotation = self.read("PvE/CombatAutoRotation.cs")
        settings = self.read("SettingsWindow.cs")
        self.assertIn("public bool StopAfterCombat { get; set; }", self.read("Configuration.cs"))
        self.assertIn("configuration.PostCombatStopDelaySeconds = delay", settings)
        self.assertLess(plugin.index("autoRotation.OnDutyWipe(preserveDrkContinuousSession:retainDrk);"), plugin.index("autoRotation.ObservePostCombatStop("))
        self.assertLess(plugin.index("autoRotation.ObservePostCombatStop("), plugin.index("TimelineExecutor.Tick("))
        self.assertIn("!enabled || !IsEnabled || recovery.IsSuspended", rotation)
        self.assertIn("postCombatStop.Reset();", rotation.split("public void Stop(", 1)[1].split("private void ResetSession", 1)[0])
