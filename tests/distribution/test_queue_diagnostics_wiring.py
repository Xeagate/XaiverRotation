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

    def test_dashboard_distinguishes_native_queue_timeline_candidate_and_submitted_trace(self):
        panel = (SRC / "DalamudPlugin/XaiverQueuePanel.cs").read_text()
        for field in ("manager->QueuedActionId", "manager->QueuedActionType", "Plugin.Trace.NewestFirst()",
                      "XaiverQueueObservation.Weaves", "最近已送出", "下一招・遊戲佇列", "下一招・時間軸",
                      "下一招・循環候選", "draw.AddImage"):
            self.assertIn(field, panel)
        selection = panel.split("(string Label, DisplayAction? Skill) next =", 1)[1].split("var observed", 1)[0]
        self.assertLess(selection.index("timing.NativeQueued"), selection.index("upcoming is"))
        self.assertLess(selection.index("upcoming is"), selection.index("candidate is"))

    def test_press_visual_uses_submission_event_not_queue_or_hint(self):
        panel = (SRC / "DalamudPlugin/XaiverQueuePanel.cs").read_text()
        self.assertIn("with { SubmittedAt = entry.Tick };", panel)
        self.assertEqual(panel.count("with { SubmittedAt"), 1)
        self.assertIn("submittedAt is { } tick && Plugin.ShowsSkillPressFeedback", panel)
        self.assertIn("XaiverSkillPressFrame.Sample(Environment.TickCount64, tick)", panel)
