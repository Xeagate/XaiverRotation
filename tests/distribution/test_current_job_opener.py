from pathlib import Path
import unittest


class CurrentJobOpener(unittest.TestCase):
    def test_opener_tab_follows_the_current_job_and_only_saves_explicitly(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin"
        window = (src / "ActionTimelineWindow.cs").read_text()
        draw = window.split("private void DrawOpener()", 1)[1].split("private void DrawExecutionJournal()", 1)[0]
        self.assertIn("Plugin.ObjectTable.LocalPlayer", draw)
        self.assertIn("jobOpeners.TryGetValue(job.Row", draw)
        self.assertIn("UiZhTw.Label(job.Code)", draw)
        self.assertNotIn("MachinistTitle", draw)
        self.assertNotIn("ApplyEditorDraft", draw)
