from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src"


class TimelineInspectionWiring(unittest.TestCase):
    def test_execution_journal_is_retained_without_the_offline_preview(self):
        window = (ROOT / "DalamudPlugin/ActionTimelineWindow.cs").read_text(encoding="utf-8")
        self.assertIn('editor.BeginReadableEditorTab("自訂起手", selectOpener ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)', window)
        for tab in ("時間軸規劃", "執行對照"):
            self.assertIn(f'editor.BeginReadableEditorTab("{tab}", ImGuiTabItemFlags.None)', window)
        workspace = (ROOT / "DalamudPlugin/StatusWindow.cs").read_text(encoding="utf-8")
        self.assertIn('DrawJobTab("戰鬥紀錄", combatRecord.Draw)', workspace)
        self.assertNotIn('BeginTabItem("戰鬥紀錄")', window)
        self.assertNotIn('BeginTabItem("離線預演")', window)
        for tab in ("戰鬥紀錄", "離線預演"):
            self.assertNotIn(f'editor.BeginReadableEditorTab("{tab}",', window)
        self.assertNotIn("XaiverOpenerPreview", window)
        self.assertNotIn("UseAction", window)
        engine = (ROOT / "RotationEngine/XaiverTimelinePlayback.cs").read_text(encoding="utf-8")
        self.assertIn("Plan.Evaluate(Elapsed, casts, Journal.Record, resolvedAnchors, index => phase = index)", engine)
        executor = (ROOT / "DalamudPlugin/XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        line = executor.index("XaiverTimelineJournalState.Accepted")
        self.assertLess(executor.index("if (Submit(player, target, action, fighting, countdown))"), line)
        self.assertIn("逾時略過", window)
