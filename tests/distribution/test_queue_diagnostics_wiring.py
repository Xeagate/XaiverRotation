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


    def test_dashboard_has_three_independent_cards_and_no_fake_idle_weave_count(self):
        panel = (SRC / "DalamudPlugin/XaiverQueuePanel.cs").read_text()
        for card in ("XaiverQueueDecisionCard", "XaiverPendingQueueCard", "XaiverWeaveWindowCard"):
            self.assertIn(f'Card(palette, "{card}"', panel)
        self.assertIn('BeginTable("##XaiverDecisionMetrics", 2', panel)
        self.assertIn("if (!sideBySide) { Left(); Right(); }", panel)
        self.assertIn("draw.AddRectFilled(pos, pos + slotSize", panel)
        self.assertIn("var cycleActive = timing.Cycle is { } && timing.GcdRemaining is > .05f;", panel)
        self.assertIn('DrawLayout(null,', panel)
        self.assertNotIn('"0 / 2"', panel)


    def test_dashboard_resolves_active_theme_each_draw(self):
        panel = (SRC / "DalamudPlugin/XaiverQueuePanel.cs").read_text()
        status = (SRC / "DalamudPlugin/StatusWindow.cs").read_text()
        self.assertIn("XaiverQueuePalette.Resolve(appearance.Look", panel)
        self.assertIn("XaiverQueuePanel.Draw(autoRotation, appearance)", status)
        self.assertNotIn("private const uint", panel)
        for field in ("CardFill", "Border", "TileFill", "Label", "Value", "Attention", "UsedSlot"):
            self.assertIn(f"palette.{field}", panel)
