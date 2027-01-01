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
        self.assertIn("XaiverDecisionPanel.DrawAnonymousExport(job)", panel)
        self.assertIn("r.Tick >= diagnosticsLiveSince", panel)
        self.assertIn("2 or 3 => DiagnosticLane.Gcd", panel)
        self.assertIn("4 => DiagnosticLane.OffGcd", panel)
        self.assertIn("rows.Count(r => r.Report.Reason == XaiverDecisionReason.Accepted)", panel)
        self.assertIn("沒有觀測到判定", panel)
        self.assertNotIn("SubmitAction(", panel)
        self.assertNotIn("SendAction(", panel)

    def test_live_board_styles_real_decisions_and_preserves_empty_state(self):
        panel = (ROOT / "src/DalamudPlugin/StatusWindow.Diagnostics.cs").read_text()
        self.assertIn("var canRead = inCombat && job.Row != 0 && current == job.Row;", panel)
        self.assertIn("canRead ? ReadLiveDiagnosticRows(job, now) : Array.Empty<DiagnosticRow>()", panel)
        self.assertIn('DiagnosticMetric("本窗已觀測", hasSamples ? rows.Length.ToString() : "—")', panel)
        self.assertIn('ImGui.TextUnformatted("尚無本場判定")', panel)
        self.assertIn("var latest = rows[0];", panel)
        self.assertLess(panel.index('ImGui.TextUnformatted("尚無本場判定")'), panel.index("var latest = rows[0];"))
        self.assertIn("r.Report.Reason == XaiverDecisionReason.NativeRejected", panel)
        self.assertIn("ImGui.GetContentRegionAvail().X >= minWidth * preferred ? preferred : 1", panel)
        self.assertIn("ImGuiTableBgTarget.CellBg", panel)
        self.assertIn("new DiagnosticRow(r, skill.ActionCategory.RowId switch", panel)

    def test_waiting_conditions_use_observed_waits_and_keep_raw_reason(self):
        panel = (ROOT / "src/DalamudPlugin/StatusWindow.Diagnostics.cs").read_text()
        waits = panel.split("private static bool IsDiagnosticWait", 1)[1].split("private void DrawDiagnosticResult", 1)[0]
        self.assertIn("XaiverDecisionReason.BurstHeldByJob", waits)
        self.assertIn("XaiverDecisionReason.NativeNotReady", waits)
        for reason in ("NativeRejected", "Accepted", "Training"):
            self.assertNotIn("XaiverDecisionReason." + reason, waits)
        self.assertIn("rows.Where(r => IsDiagnosticWait(r.Report.Reason))", waits)
        self.assertIn("DrawDiagnosticResult(row);", waits)
        self.assertIn("row.Report.Detail", panel)
        self.assertIn("row.Report.NativeStatus", panel)
