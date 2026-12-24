import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"

def source(name):
    return (PLUGIN / name).read_text(encoding="utf-8")

class BurstMedicineLayoutTests(unittest.TestCase):
    def test_settings_live_beside_job_configuration_and_not_under_target_controls(self):
        status = source("StatusWindow.cs")
        settings = source("SettingsWindow.cs")
        workspace = status.split("private void DrawJobWorkspace()", 1)[1].split("private void DrawBurstMedicineTab()", 1)[0]
        for config in workspace.split('DrawJobTab("職業配置",')[1:]:
            self.assertIn("DrawBurstMedicineTab();", config)
            self.assertEqual(config.splitlines()[1].strip(), "DrawBurstMedicineTab();")
        self.assertIn('DrawJobTab("爆發藥",', status)
        self.assertNotIn("DrawBurstMedicineSettings();", settings)
        self.assertIn("internal void DrawBurstMedicineSettings()", settings)

    def test_overlay_shortcut_opens_the_new_tab_instead_of_settings_window(self):
        status = source("StatusWindow.cs")
        plugin = source("Plugin.cs")
        opener = status.split("internal void OpenBurstMedicineSettings()", 1)[1].split("private void", 1)[0]
        self.assertIn("OpenJobs();", opener)
        self.assertIn("focusBurstMedicineTab = true;", opener)
        self.assertIn("FollowCurrentBurstMedicineJob?.Invoke();", opener)
        self.assertLess(opener.index("IsOpen = false;"), opener.index("FollowCurrentBurstMedicineJob?.Invoke();"))
        self.assertIn("statusWindow.FollowCurrentBurstMedicineJob = settingsWindow.FollowCurrentBurstMedicineJob;", plugin)
        self.assertIn("FollowCurrentBurstMedicineJob() => burstMedicinePreviewJob = 0;", source("SettingsWindow.cs"))
        self.assertIn("IsOpen && page == JobWorkspacePage && (burstMedicineTabVisible || focusBurstMedicineTab)", opener)
        self.assertIn("IsOpen = false;", opener)
        self.assertIn('burstMedicineTabVisible = DrawJobTab("爆發藥"', status)
        self.assertIn("右鍵開啟／關閉爆發藥設定。", source("JobCombatOptionsWindow.cs"))
        self.assertIn("statusWindow.DrawBurstMedicineSettings = settingsWindow.DrawBurstMedicineSettings;", plugin)
        self.assertIn("SetOpenBurstMedicineSettings(statusWindow.OpenBurstMedicineSettings)", plugin)
        self.assertNotIn("SetOpenBurstMedicineSettings(settingsWindow.", plugin)

    def test_limited_job_tiles_are_read_only_and_in_the_requested_categories(self):
        picker = source("XaiverJobDefaultsPanel.cs")
        status = source("StatusWindow.cs")
        self.assertIn('(43, "BST", "馴獸師", "Melee")', picker)
        self.assertIn('(36, "BLU", "青魔導士", "Caster")', picker)
        limited_tiles = picker.split("foreach (var job in LimitedJobs)", 1)[1].split("private void SetEnabled", 1)[0]
        self.assertIn("limitedPreviewJob = job.Row;", limited_tiles)
        self.assertIn("new GameIconLookup(62100 + job.Row)", limited_tiles)
        self.assertIn("draw.AddImage(icon.Handle", limited_tiles)
        self.assertIn('text, "限定"', limited_tiles)
        self.assertIn('icon is null ? $"{job.Code}\\n限定##Job"', limited_tiles)
        self.assertNotIn("RotationEnabledFor", limited_tiles)
        self.assertNotIn("SetEnabled", limited_tiles)
        limited_view = status.split("if (jobDefaults.IsLimitedJobPreview)", 1)[1].split("var job = jobDefaults.SelectedJob;", 1)[0]
        self.assertIn("return;", limited_view)
        self.assertNotIn("DrawPreset(", limited_view)

class AllJobMedicineOverlayTests(unittest.TestCase):
    def test_unverified_jobs_get_navigation_only_without_timeline_descriptor_or_toggle(self):
        overlay = (PLUGIN / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        preview = overlay.split("if (floatingOverlay && !describeOnly && XaiverBurstMedicineChoice.JobProfiles.Contains(row)", 1)[1]
        preview = preview.split("void Add(string label, Action action)", 1)[0]
        self.assertIn("!XaiverBurstMedicineChoice.HasAutomaticTiming(row)", preview)
        self.assertIn('"BurstMedicinePreview", "爆發藥", false, false,', preview)
        self.assertIn("XaiverBurstMedicineChoice.AutomaticTimingBlockReason(row)", preview)
        self.assertNotIn("timelineOptions", preview)
        self.assertIn('!pvp && XaiverBurstMedicineChoice.JobProfiles.Contains(row) && label == "爆發藥"', overlay)
