from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class PresentationOptionsWiringTests(unittest.TestCase):
    def read(self, name):
        return (SRC / name).read_text(encoding="utf-8")

    def test_layout_controls_preserve_original_font_and_scope(self):
        settings = self.read("SettingsWindow.cs")
        plugin = self.read("Plugin.cs")
        for key in ("UiTextScale", "UiControlScale", "UiSpacingScale", "UiCompactLayout"):
            self.assertNotIn(f"configuration.{key}", settings)
            self.assertIn(f"Configuration.{key}", plugin)
        self.assertNotIn("介面尺寸", settings)
        self.assertNotIn("液態玻璃風格（半透明）", settings)
        self.assertIn("UsesNativeGlass => true;", plugin)
        self.assertIn("pendingUiFont is { Available: true } ready", plugin)
        self.assertIn("NotoSansCjkRegular", plugin)
        self.assertIn("ImGui.PopStyleVar(5)", plugin)

    def test_installed_chinese_face_is_preferred_in_both_ui_sizes(self):
        resolver = self.read("XaiverWindowsUiFont.cs")
        plugin = self.read("Plugin.cs")
        self.assertIn('"FZZhunYuan-M02"', resolver)
        self.assertIn('"方正准圓繁體"', resolver)
        self.assertIn("IFontFamilyId.ListSystemFonts(true)", resolver)
        self.assertIn("Registry.CurrentUser", resolver)
        self.assertIn("Registry.LocalMachine", resolver)
        self.assertIn("OpenSubKey(FontsKey, writable: false)", resolver)
        font = plugin.split("private IFontHandle CreateUiFont", 1)[1].split("private void RefreshUiFont", 1)[0]
        self.assertLess(font.index("AddFontFromFile(preferred.Path"), font.index("MergeFont = primary"))
        self.assertIn("toolkit.Font = toolkit.AddDalamudAssetFont", font)
        self.assertIn("combatOptionsFont = CreateUiFont(requestedTextScale, XaiverJobCombatWindowFit.FontScale)", plugin)
        self.assertIn("using (uiFont.Push())", plugin)
        self.assertIn("windowSystem.Draw()", plugin)
        self.assertIn("jobCombatOptionsWindow.OverlayFont = combatOptionsFont", plugin)
        self.assertNotIn("FZZhunYuan", self.read("XaiverRotation.Dalamud.csproj"))

    def test_status_render_does_not_implicitly_start_rotation(self):
        plugin = self.read("Plugin.cs")
        status = self.read("XaiverSystemStatus.cs")
        text = plugin.split("private void UpdateSystemIndicator(bool pvp)", 1)[1].split("private void OnCommand", 1)[0]
        self.assertIn("XaiverPresentationOptions.Notify", text)
        self.assertIn("Notifications.AddNotification", text)
        self.assertNotIn("rotation.Start(", text)
        self.assertIn('compact ? "X" : "Xaiver"', status)
        self.assertIn('builder.AddText($": {state}")', status)

    def test_record_filters_never_gate_planning_or_submission(self):
        timeline = self.read("ActionTimelineWindow.cs")
        self.assertNotIn("ShowRecord(", timeline)
        record = self.read("XaiverCombatRecordPanel.cs")
        self.assertIn("XaiverPresentationOptions.ShowRecord", record)
        self.assertNotIn("Submit(", record)
        self.assertNotIn("rotation.Start(", record)
        self.assertIn("XaiverPresentationOptions.IncludeRecordRow", record)
        self.assertNotIn("playback.Stop(", record)
        self.assertIn("Configuration.TimelineLocked", self.read("Plugin.cs"))
        self.assertNotIn("TimelineRecord", self.read("XaiverTimelineExecutor.cs"))
