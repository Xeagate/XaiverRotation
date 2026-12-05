import unittest
from pathlib import Path


SRC = Path(__file__).resolve().parents[2] / "src"


class QueueDiagnosticsWiringTests(unittest.TestCase):
    def test_queue_diagnostics_read_existing_runtime_without_submitting(self):
        panel = (SRC / "DalamudPlugin/XaiverQueuePanel.cs").read_text()
        for feature in (
            "Plugin.ClientState.IsPvP", "Plugin.NextAction.Read(now)",
            "XaiverLiveDiagnostics.Recent.Snapshot", "executor.PeekPending(i)",
            "manager->ActionQueued", "XaiverTimelineExecutor.ReadCountdown()",
            "XaiverWeaveBudget.Check(count, remaining, shortCycle, anim)",
        ):
            self.assertIn(feature, panel)
        for danger in ("UseAction(", ".Start(", ".Arm(", ".Next(", "->ActionQueued ="):
            self.assertNotIn(danger, panel)
