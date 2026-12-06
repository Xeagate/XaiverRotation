import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()


class ViperNativeTiming(unittest.TestCase):
    def test_faster_polling_preserves_native_queue_and_lock(self):
        clock = SOURCE.index("var viperTiming = job == 41;")
        queue = SOURCE.index("m->ActionQueued", clock)
        lock = SOURCE.index("m->AnimationLock > 0", queue)
        decision = SOURCE.index("case 41: // Viper", lock)
        self.assertIn("viperTiming ? XaiverViperTiming.CandidatePollMilliseconds :", SOURCE[clock:queue])
        self.assertLess(lock, decision)
        self.assertIn("nativeWeave ? XaiverViperTiming.AfterAcceptedWeaveMilliseconds : XaiverViperTiming.AfterAcceptedMilliseconds", SOURCE)
        self.assertIn("viperTiming && XaiverViperTiming.UseSingleWeave(", SOURCE)

    def test_checks_only_native_expected_generation_for_ready_action(self):
        viper = SOURCE.split("case 41: // Viper", 1)[1]
        generation = viper.index("XaiverViperTiming.GenerationRoots(expected)")
        adjust = viper.index("m->GetAdjustedActionId(row) != expectedId", generation)
        native = viper.index("m->GetActionStatus(ActionType.Action, expectedId, enemy)", adjust)
        self.assertLess(generation, adjust)
        self.assertLess(adjust, native)
        self.assertIn("ConfirmGeneration(roots.Alternate)", viper)
