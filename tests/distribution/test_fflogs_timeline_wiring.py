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
        self.assertNotIn("ImGui.BeginPopupModal", importer)
        self.assertIn("ReferenceEquals(ffLogsPendingReplace, preview)", importer)
        self.assertIn("FfLogsActorLabel(actor)", importer)
        self.assertIn("FfLogsLocalActionName", importer)
        self.assertIn("DrawPhaseOverview(anchors);", panel)
        self.assertIn('dialogs.OpenFileDialog("選擇 FF Logs 或 PR 戰鬥紀錄"', importer)
        for side_effect in ("TimelineExecutor", ".Arm(", ".Start(", ".Load(", ".Submit(", "HttpClient", "ProcessCommand"):
            self.assertNotIn(side_effect, importer)

    def test_api_settings_are_masked_and_verified_before_persisting(self):
        plugin = ROOT / "src/DalamudPlugin"
        importer = (plugin / "XaiverTimelineEditorPanel.FfLogsImport.cs").read_text()
        settings = (plugin / "XaiverTimelineEditorPanel.FfLogsApi.cs").read_text()
        vault = (plugin / "XaiverFfLogsCredentialStore.cs").read_text()
        self.assertIn('ImGui.Button("設定FFLogs API")', importer)
        self.assertIn('ReadFfLogsConfigured(requestedLink)', importer)
        self.assertIn('ImGuiInputTextFlags.Password', settings)
        self.assertLess(settings.index('await XaiverFfLogsPublicClient.TestAsync(id, secret)'), settings.index('XaiverFfLogsCredentialStore.Write(id, secret)'))
        self.assertIn('CredWriteW', vault)
        self.assertIn('CredReadW', vault)
        self.assertNotIn('File.WriteAllText', vault)
        self.assertIn('刷新額度', settings)

    def test_api_settings_are_inline_and_explicitly_collapsed(self):
        plugin = ROOT / "src/DalamudPlugin"
        importer = (plugin / "XaiverTimelineEditorPanel.FfLogsImport.cs").read_text(encoding="utf-8")
        settings = (plugin / "XaiverTimelineEditorPanel.FfLogsApi.cs").read_text(encoding="utf-8")
        self.assertLess(importer.index('ImGui.Button("設定FFLogs API")'), importer.index("DrawFfLogsApi();"))
        self.assertIn("ffApiExpanded = true;", settings)
        self.assertIn("if (!ffApiExpanded) return;", settings)
        self.assertIn('ImGui.PushID("XaiverFfLogsInlineApi")', settings)
        self.assertIn("finally { ImGui.PopID(); }", settings)
        self.assertIn('ImGui.Button("收合 API 設定")', settings)
        self.assertIn("ffApiExpanded = false;", settings)
        for separate_window in ("OpenPopup", "BeginPopup", "EndPopup", "CloseCurrentPopup", "SetNextWindowSize", "ImGui.Begin("):
            self.assertNotIn(separate_window, settings)



if __name__ == "__main__":
    unittest.main()
