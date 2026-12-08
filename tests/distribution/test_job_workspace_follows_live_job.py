from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'


class JobWorkspaceLiveJob(unittest.TestCase):
    def test_observes_job_before_switching_tabs_and_preserves_manual_browsing(self):
        status = (PLUGIN / 'StatusWindow.cs').read_text()
        defaults = (PLUGIN / 'XaiverJobDefaultsPanel.cs').read_text()
        drawing = status.split('private void DrawJobWorkspace()', 1)[1].split('private static readonly string[]', 1)[0]
        self.assertLess(drawing.index('jobDefaults.FollowCurrentJob();'), drawing.index('var job = jobDefaults.SelectedJob;'))
        self.assertIn('jobOpeners.Draw(job)', drawing)
        self.assertIn('skillPanel.Draw(configuration, job, quickToggle: true)', drawing)
        self.assertIn('override void OnOpen() => jobDefaults.FollowOnNextView()', status)
        self.assertIn('if (index == JobWorkspacePage && page != index) jobDefaults.FollowOnNextView();', status)
        self.assertIn('selection.Browse(job.Row)', defaults)
        self.assertNotIn('SmallButton("跳至目前職業")', defaults)
