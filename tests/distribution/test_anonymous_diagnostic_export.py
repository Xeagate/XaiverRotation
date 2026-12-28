from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'src'

class AnonymousDiagnosticExport(unittest.TestCase):
    def test_user_only_clipboard_and_no_free_text_serialization(self):
        panel = (ROOT / 'DalamudPlugin/XaiverDecisionPanel.cs').read_text()
        self.assertIn('if (ImGui.Button("複製匿名診斷 JSON"))', panel)
        self.assertIn('ImGui.SetClipboardText(XaiverAnonymousDiagnosticExport.Serialize(job, entries,', panel)
        self.assertIn('typeof(Plugin).Assembly.GetName().Version', panel)
        exporter = (ROOT / 'RotationEngine/XaiverAnonymousDiagnosticExport.cs').read_text()
        for forbidden in ('e.Detail', 'state.Gate.ToString()', 'File.Write', 'HttpClient', 'GameObjectId', 'CharacterName'):
            self.assertNotIn(forbidden, exporter)
        self.assertIn('XaiverAnonymousGate.Unknown', exporter)
        journal = (ROOT / 'DalamudPlugin/XaiverLiveDiagnostics.cs').read_text()
        self.assertIn('Checkpoint = XaiverAnonymousCheckpoint.From(state, controller)', journal)
        self.assertIn('journal.ShouldRecord(state, now)', journal)
