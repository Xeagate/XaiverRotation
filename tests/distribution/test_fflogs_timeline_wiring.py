import unittest
from pathlib import Path


ROOT = Path(__file__).parents[2]


class FfLogsTimelineWiring(unittest.TestCase):
    def test_editor_only_applies_preview_after_explicit_confirmation(self):
        panel = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        self.assertIn('if (tab == "FF Logs 戰鬥紀錄") { DrawFfLogsImport(dialogs); return; }', panel)
        importer = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.FfLogsImport.cs").read_text(encoding="utf-8")
        self.assertLess(importer.index("XaiverFfLogsTimelineImport.CreatePreview"), importer.index('ImGui.Button("確認取代")'))
        self.assertLess(importer.index('ImGui.Button("確認取代")'), importer.index("Reset(preview.Draft)"))
        self.assertIn('selectedTab = EditorTab', importer)
        self.assertIn('dialogs.OpenFileDialog("選擇 FF Logs 或 PR 戰鬥紀錄"', importer)
        for side_effect in ("TimelineExecutor", ".Arm(", ".Start(", ".Load(", ".Submit(", "HttpClient", "ProcessCommand"):
            self.assertNotIn(side_effect, importer)


if __name__ == "__main__":
    unittest.main()
