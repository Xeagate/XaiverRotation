import re
import unittest
from pathlib import Path


PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class TrainingMode(unittest.TestCase):
    def test_all_native_outbound_submission_paths_have_a_training_stop(self):
        expected = {"LimitedJobCombatPilot.cs": 1, "CombatAutoRotation.cs": 1, "CasterAutoRotation.cs": 3, "HealerAutoRotation.cs": 2, "TankAutoRotation.cs": 2,
                    "MeleeAutoRotation.cs": 2, "MonkPreparation.cs": 1, "ReaperPreparation.cs": 1, "RangedAutoRotation.cs": 2, "MachinistAutoRotation.cs": 2, "XaiverTimelineExecutor.cs": 1,
                    "XaiverEmergencyInvulnerability.cs": 1, "XaiverPartyMitigationWeave.cs": 2, "XaiverTargetlessInterruptRecovery.cs": 1}
        observed = {}
        for path in [*PLUGIN.glob("*.cs"), *PLUGIN.glob("PvE/*.cs"), *PLUGIN.glob("PvP/*.cs")]:
            source = path.read_text()
            native = list(re.finditer(r"->UseAction(?:Location)?\(", source))
            if not native:
                continue
            observed[path.name] = len(native)
            if path.name in {"MachinistAutoRotation.cs", "RangedAutoRotation.cs", "MeleeAutoRotation.cs", "TankAutoRotation.cs", "HealerAutoRotation.cs"}:
                for i, item in enumerate(native):
                    prior = native[i - 1].end() if i else 0
                    following = native[i + 1].start() if i + 1 < len(native) else len(source)
                    guard = source.rfind("Plugin.TrainingBlocksSubmission(", prior, item.start())
                    self.assertTrue(0 <= guard < item.start() < guard + 780, path.name)
                    self.assertIn("Plugin.Trace.Accepted(", source[item.end():following])
            elif path.name == "CasterAutoRotation.cs":
                # Ground and ordinary spell dispatch share one guard; item dispatch has its own.
                spell_guard = source.index("Plugin.TrainingBlocksSubmission(")
                self.assertTrue(all(spell_guard < item.start() < spell_guard + 960 for item in native[:2]))
                self.assertIn("XaiverOrdinaryGcdQueue.TrySubmit", source[spell_guard:native[0].start()])
                self.assertIn("Plugin.Trace.Accepted(", source[native[1].end():native[2].start()])
                medicine_guard = source.rfind("Plugin.TrainingBlocksSubmission(", native[1].end(), native[2].start())
                self.assertTrue(native[1].end() < medicine_guard < native[2].start() < medicine_guard + 780)
                self.assertIn("Plugin.Trace.Accepted(", source[native[2].end():])
                self.assertIn("!Plugin.IsTraining", source.split("TryObservedMedicine(m,", 1)[0].rsplit("if (medicineEffect", 1)[1])
            elif path.name == "XaiverEmergencyInvulnerability.cs":
                # Emergency is purposely independent of external mechanic/rotation gates; training never sends.
                guard = source.rfind("if (Plugin.IsTraining || Plugin.IsTeachingProbe) return false;", 0, native[0].start())
                self.assertTrue(0 <= guard < native[0].start() < guard + 300)
                self.assertIn("Plugin.Trace.Accepted(", source[native[0].end():])
            else:
                guard = source.index("Plugin.TrainingBlocksSubmission(")
                self.assertTrue(all(guard < item.start() < guard + 780 for item in native), path.name)
                self.assertGreater(source.index("Plugin.Trace.Accepted(", guard), native[-1].start())
        self.assertEqual(observed, expected)

    def test_mode_change_stops_sessions_before_reenabling_submissions(self):
        source = (PLUGIN / "Plugin.cs").read_text()
        setter = source.split("private void SetTrainingMode", 1)[1].split("private void SetFloating", 1)[0]
        self.assertLess(setter.index("autoRotation.Stop("), setter.index("Configuration.TrainingMode = enabled"))
        self.assertLess(setter.index("limitedJobPilot.Stop("), setter.index("Configuration.TrainingMode = enabled"))
        blockers = source.split("internal static unsafe bool TrainingBlocksSubmission", 1)[1].split("internal static bool Shows", 1)[0]
        self.assertIn("if (!IsTraining) return false;", blockers)
        self.assertNotIn("Trace.Accepted", blockers)
        self.assertIn("TrainingHint.Observe", blockers)
