from pathlib import Path
import re
import unittest

ROOT = Path(__file__).parents[2]


class JobDiagnosticsBoardTests(unittest.TestCase):
    def test_all_playable_jobs_have_different_focus_and_use_own_fixture(self):
        panel = (ROOT / "src/DalamudPlugin/StatusWindow.Diagnostics.cs").read_text()
        registry = (ROOT / "src/RotationEngine/XaiverRoleLab.cs").read_text()
        jobs = {int(row) for row in re.findall(r'new\((\d+), "[A-Z]{3}", "[A-Za-z ]+", XaiverJobCapability.ManualStart\)', registry)}
        focuses = re.findall(r'^\s+(\d+) => "([^"]+)"', panel, re.M)
        self.assertEqual(21, len(jobs))
        self.assertEqual(jobs, {int(row) for row, _ in focuses})
        self.assertEqual(21, len({title for _, title in focuses}))
        self.assertIn("DrawJobLab(job.Row);", panel)
        self.assertIn("XaiverRoleLab.Jobs", panel)

    def test_live_diagnostics_do_not_treat_never_seen_checks_as_passes(self):
        panel = (ROOT / "src/DalamudPlugin/StatusWindow.Diagnostics.cs").read_text()
        self.assertIn("current != job.Row", panel)
        self.assertIn("Recent.Snapshot(job)", panel)
        self.assertIn("r.Tick >= diagnosticsLiveSince", panel)
        self.assertIn("2 or 3 => DiagnosticLane.Gcd", panel)
        self.assertIn("4 => DiagnosticLane.OffGcd", panel)
        self.assertIn("rows.Count(r => r.Report.Reason == XaiverDecisionReason.Accepted)", panel)
        self.assertIn("沒有觀測到判定", panel)
        self.assertNotIn("SubmitAction(", panel)
        self.assertNotIn("SendAction(", panel)
