import re
import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class TrainingMode(unittest.TestCase):
    def test_all_native_outbound_submission_paths_have_a_training_stop(self):
        expected = {"CasterAutoRotation.cs": 2, "HealerAutoRotation.cs": 1, "TankAutoRotation.cs": 1,
                    "MeleeAutoRotation.cs": 1, "MonkPreparation.cs": 1, "RangedAutoRotation.cs": 1, "MachinistAutoRotation.cs": 1, "XaiverTimelineExecutor.cs": 1}
        observed = {}
        for path in [*PLUGIN.glob("*.cs"), *PLUGIN.glob("PvE/*.cs"), *PLUGIN.glob("PvP/*.cs")]:
            source = path.read_text()
            native = list(re.finditer(r"->UseAction(?:Location)?\(", source))
            if not native:
                continue
            observed[path.name] = len(native)
            guard = source.index("Plugin.TrainingBlocksSubmission(")
            self.assertTrue(all(guard < item.start() < guard + 780 for item in native), path.name)
            self.assertGreater(source.index("Plugin.Trace.Accepted(", guard), native[-1].start())
        self.assertEqual(observed, expected)

    def test_mode_change_stops_sessions_before_reenabling_submissions(self):
        source = (PLUGIN / "Plugin.cs").read_text()
        setter = source.split("private void SetTrainingMode", 1)[1].split("private void SetFloating", 1)[0]
        self.assertLess(setter.index("autoRotation.Stop("), setter.index("Configuration.TrainingMode = enabled"))
        blockers = source.split("internal static bool TrainingBlocksSubmission", 1)[1].split("internal static bool Shows", 1)[0]
        self.assertIn("if (!IsTraining) return false;", blockers)
        self.assertNotIn("Trace.Accepted", blockers)
        self.assertIn("TrainingHint.Observe", blockers)
