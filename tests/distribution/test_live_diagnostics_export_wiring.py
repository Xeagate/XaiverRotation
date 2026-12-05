from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class LiveDiagnosticsExportWiringTests(unittest.TestCase):
    def test_all_role_adapters_record_native_results_only_on_the_existing_route(self):
        for name in ("Tank", "Melee", "Ranged", "Machinist", "Caster", "Healer"):
            src = (SRC / "PvE" / f"{name}AutoRotation.cs").read_text(encoding="utf-8")
            self.assertIn("XaiverLiveDiagnostics.SubmissionResult(", src, name)
            self.assertLess(src.index("Plugin.TrainingBlocksSubmission("), src.index("->UseAction"), name)
        driver = (SRC / "PvE" / "CombatAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverDecisionReason.SkillData, status", driver)
        self.assertIn("XaiverLiveDiagnostics.Begin(armed.Job, actor)", driver)
        ui = (SRC / "XaiverDecisionPanel.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverLiveDiagnostics.Recent.Snapshot(job)", ui)
        self.assertNotIn("UseAction(", ui)

    def test_timeline_export_is_user_triggered_and_non_overwriting(self):
        window = (SRC / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        section = window.split("private void DrawExecutionJournal()", 1)[1].split("private static string JournalLabel", 1)[0]
        self.assertLess(section.index("ImGui.Button("), section.index("XaiverTimelineExport.Serialize("))
        self.assertLess(section.index("if (!accepted) return;"), section.index("WriteNewDraftFile(path, json)"))
        storage = (SRC / "XaiverTimelineEditorData.cs").read_text(encoding="utf-8")
        self.assertIn("FileMode.CreateNew", storage)
        self.assertIn("File.Move(temporary, path, overwrite: false)", storage)
        self.assertNotIn("UseAction(", section)
        self.assertNotIn('BeginTabItem("離線預演")', window)
