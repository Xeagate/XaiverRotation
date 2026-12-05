from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src/DalamudPlugin"

class Audit106(unittest.TestCase):
    def test_transforms_have_independent_skill_switches(self):
        panel = (PLUGIN / "XaiverSkillPanel.cs").read_text()
        self.assertIn("IsRotationTransformation(job.Row, a)", panel)
        self.assertIn("XaiverNinjaTenChiJin.VerifyVariant", panel)
        self.assertIn("XaiverTankActionRows.IsKnownTransformation", panel)
        self.assertIn("XaiverCasterActionBindings.MatchesMorph", panel)
        self.assertIn("XaiverMeleeActionRows.NativeException", panel)

    def test_timeline_arming_and_wipe_preserve_area(self):
        window = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        executor = (PLUGIN / "XaiverTimelineExecutor.cs").read_text()
        self.assertIn("rotation.IsEnabled ? rotation.AreaMode : Plugin.DefaultAreaFor(", window)
        self.assertIn("suspendedWipeMode?.Area ?? area", executor)
        self.assertIn("rotation.Start(areaMode: next.AreaMode", executor)

    def test_current_job_skill_edits_preserve_running_mode_and_wipe_retry(self):
        panel = (PLUGIN / "XaiverSkillPanel.cs").read_text()
        self.assertIn("if (job == live) Plugin.ClearActionHints();", panel)
        self.assertNotIn("rotation.Stop(", panel)
        self.assertNotIn("TimelineExecutor.Forget", panel)
        executor = (PLUGIN / "XaiverTimelineExecutor.cs").read_text()
        self.assertIn("step => step.Kind == XaiverOpenerActionKind.Item || AllowsActionForm", executor)
        self.assertIn("XaiverTimelineJournalState.SkillDisabled", executor)

    def test_skill_search_also_accepts_canonical_english_in_japanese_client(self):
        panel = (PLUGIN / "XaiverSkillPanel.cs").read_text()
        self.assertIn("s.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase)", panel)
        self.assertIn("var canonicalName = XaiverLocalActionRows.Key(a);", panel)
        self.assertIn("string.Join('\\n', label, name, canonicalName,", panel)

    def test_healer_transforms_share_runtime_identity_checks(self):
        panel = (PLUGIN / "XaiverSkillPanel.cs").read_text()
        healer = (PLUGIN / "PvE/HealerAutoRotation.cs").read_text()
        self.assertIn("HealerAutoRotation.IsKnownTransformation(job, id, category, key)", panel)
        self.assertIn("IsKnownTransformation(selectedJob, row.RowId, row.ClassJobCategory.RowId, name)", healer)
