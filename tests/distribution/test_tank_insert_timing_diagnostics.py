from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'


class TankInsertDiagnostics(unittest.TestCase):
    def test_separate_queue_confirmation_native_lock_and_plugin_weave_budget(self):
        source = (ROOT / 'PvE/TankAutoRotation.cs').read_text()
        gate = source.split('var m = ActionManager.Instance();', 1)[1].split('var singleTarget', 1)[0]
        for fragment in (
            'm->ActionQueued ?', 'Plugin.WaitingForActionConfirmation(m, now) ?',
            'm->AnimationLock > 0 && !XaiverTeachingForecast.Active',
            'XaiverWeaveBudget.Check(', 'XaiverWeaveCheck.WouldClipGcd',
            'XaiverLiveDiagnostics.RotationWait(',
        ):
            self.assertIn(fragment, gate)
        self.assertNotIn('m->AnimationLock =', gate)
        self.assertNotIn('m->UseAction(', gate)

    def test_specific_wait_reason_is_sampled_before_generic_idle(self):
        source = (ROOT / 'XaiverLiveDiagnostics.cs').read_text()
        self.assertIn('if (!sampleGate || observedGate || currentJob == 0) return;', source)
        self.assertIn('if (sample && !observedSubmission && !observedGate) ObserveIdle(job, actor);', source)
