import unittest
from pathlib import Path


ROOT = Path(__file__).parents[2]


class FfLogsTimelineWiring(unittest.TestCase):
    def test_editor_only_applies_preview_after_explicit_confirmation(self):
        panel = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
        self.assertIn('if (tab == "FF Logs 戰鬥紀錄")', panel)
        self.assertIn('DrawFfLogsImport(dialogs);', panel)
        self.assertIn('ImGui.CollapsingHeader("固定時間文字匯入")', panel)
        importer = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.FfLogsImport.cs").read_text(encoding="utf-8")
        self.assertLess(importer.index("XaiverFfLogsTimelineImport.CreatePreview"), importer.index('ImGui.Button("確認取代")'))
        self.assertLess(importer.index('ImGui.Button("確認取代")'), importer.index("Reset(converted)"))
        self.assertIn('selectedTab = EditorTab', importer)
        self.assertNotIn("ImGui.BeginPopupModal", importer)
        self.assertIn("ReferenceEquals(ffLogsPendingReplace, preview)", importer)
        self.assertIn("FfLogsActorLabel(actor)", importer)
        self.assertIn("FfLogsLocalActionName", importer)
        self.assertIn("sameJob && ffLogsConfirmDuty", importer)
        self.assertIn("XaiverTimelineExecutor.CanBindLiveRaidAction", importer)
        self.assertNotIn("string.Equals(actor.Name, player.Name.ToString()", importer)
        self.assertIn("actor.JobCode, XaiverRoleLab.Find(context.Job).Code", importer)
        self.assertIn("所選合法技能套用至本人施放", importer)
        self.assertIn("DrawPhaseOverview(anchors);", panel)
        self.assertIn('dialogs.OpenFileDialog("選擇 FF Logs 或 PR 戰鬥紀錄"', importer)
        for side_effect in (".Arm(", ".Start(", ".Load(", ".Submit(", "HttpClient", "ProcessCommand"):
            self.assertNotIn(side_effect, importer)

    def test_all_phase_view_uses_true_anchor_time_not_just_first_segment(self):
        editor = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text()
        source = (ROOT / "src/RotationEngine/XaiverFfLogsTimelineImport.cs").read_text()
        self.assertIn("indexed.FindLastIndex(a => a.Ms <= row.OffsetMs)", source)
        self.assertIn("XaiverTimelineDraft.AbsoluteEntries(anchors, entries)", editor)
        self.assertIn("absolute.Where(x => x.Time >= start && x.Time < end)", editor)
        self.assertIn("keepPhase: true", editor)
        self.assertIn('Region("全場錨點"', editor)
        self.assertIn('Region("已安排技能"', editor)

    def test_skill_picker_requires_explicit_selection(self):
        importer = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.FfLogsImport.cs").read_text()
        self.assertIn("private readonly HashSet<uint> ffLogsSelectedSkills = [];", importer)
        self.assertIn("SkillsFor(report, fight.Id, item.Id)", importer)
        self.assertIn("ImGui.BeginDisabled(ffLogsSelectedSkills.Count == 0)", importer)
        self.assertIn("new HashSet<uint>(ffLogsSelectedSkills)", importer)
        self.assertIn("if (fight.Id != ffLogsFightId || actor.Id == 0 || actor.Id != ffLogsSourceId) return;", importer)
        self.assertIn("ffLogsSelectedSkills.Clear();", importer)
        self.assertIn("ffLogsPendingReplace = null;", importer)
        self.assertNotIn("留空匯入", importer)
        self.assertIn("GroupBy(s => FfLogsSkillCategory(s.ActionId))", importer)
        self.assertIn("全選本類", importer)
        self.assertIn("清除本類", importer)
        self.assertIn("CollapsingHeader", importer)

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
