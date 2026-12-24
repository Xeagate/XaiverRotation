from pathlib import Path
import unittest


class CurrentJobOpener(unittest.TestCase):
    def test_opener_tab_follows_the_current_job_and_only_saves_explicitly(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin"
        window = (src / "ActionTimelineWindow.cs").read_text()
        draw = window.split("private void DrawOpener()", 1)[1].split("private void DrawExecutionJournal()", 1)[0]
        self.assertIn("Plugin.ObjectTable.LocalPlayer", draw)
        self.assertIn("jobOpeners.Draw(job.Row)", draw)
        self.assertNotIn("MachinistTitle", draw)
        self.assertIn("editor.DrawImportedOpenerWorkspace(dialogs, loadedSource, ApplyEditorDraft)", draw)
        self.assertIn('BeginReadableEditorTab("自訂起手"', window)
        self.assertIn("editor.ConsumeOpenerRequest()", window)
        self.assertNotIn("rotation.Start(", draw)

    def test_both_entrances_share_one_workspace_and_offer_draft_controls(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin"
        plugin = (src / "Plugin.cs").read_text()
        status = (src / "StatusWindow.cs").read_text()
        panel = (src / "XaiverTimelineEditorPanel.JobOpener.cs").read_text() + (src / "XaiverJobOpenerWorkspace.cs").read_text()
        self.assertEqual(plugin.count("new XaiverJobOpenerWorkspace(Configuration)"), 1)
        self.assertIn('DrawJobTab("起手", () => jobOpeners.Draw(job))', status)
        for label in ("啟用起手", "起手方案", "預讀時間（ms）", "開場爆發藥", "倒數技能"):
            self.assertIn(label, panel)
        self.assertNotIn("100級標準起手", panel)
    def test_default_opener_selects_existing_rotation_without_loading_a_draft(self):
        src = Path(__file__).parents[2] / "src/DalamudPlugin"
        config = (src / "Configuration.cs").read_text()
        workspace = (src / "XaiverJobOpenerWorkspace.cs").read_text()
        label = "預設起手（沿用內建循環）"
        self.assertIn(label, workspace)
        self.assertLess(workspace.index(label), workspace.index("主要自訂起手"))
        self.assertIn("PreferredJobOpenerProfileByJob", config)
        self.assertNotIn("config.SelectedOpenerProfileByJob", workspace)
        self.assertLess(workspace.index("profile == XaiverJobOpenerProfile.BuiltIn"), workspace.index("panel.LoadJobOpener"))
