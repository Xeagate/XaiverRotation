import re
import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class TimelineEditControls(unittest.TestCase):
    def test_both_editors_share_floating_window_option_grid_without_a_job_dropdown(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text()
        action = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        picker = (PLUGIN / "XaiverTimelineEditorPanel.SkillPicker.cs").read_text()
        grid = (PLUGIN / "XaiverTimelineJobControls.cs").read_text()
        for source in (editor, action):
            self.assertIn("XaiverTimelineJobControls.DrawOptionGrid", source)
            self.assertIn('RadioButton("單一選項"', source)
            self.assertIn('RadioButton("批次選項"', source)
            self.assertNotIn('BeginCombo("套用職業"', source)
        self.assertIn("LocalPlayer?.ClassJob.RowId", picker)
        self.assertNotIn("TimelineSkillJob{", picker)
        self.assertIn("XaiverTimelineEditorPanel.DrawOpenerSkillGrid", action)
        self.assertIn("batch ? XaiverJobCombatControls.Columns : 1", grid)
        self.assertNotIn("TryGetFromGameIcon", grid)
        self.assertIn("var on = configured ?? saved", grid)
        self.assertIn('var state = on ? "開" : "關"', grid)
        self.assertIn("if (clear) write(descriptor.Key, null)", grid)
        self.assertIn("else if (pressed) write(descriptor.Key, !on)", grid)
        self.assertIn("descriptor.ReadSaved?.Invoke(config)", grid)

    def test_local_delete_popup_still_requires_confirmation(self):
        action = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        popup = action.split("private void DrawRecentDeleteDialog()", 1)[1].split("private bool RunPreflight", 1)[0]
        self.assertIn("ImGui.BeginPopup(", popup)
        self.assertNotIn("BeginPopupModal", popup)
        self.assertLess(popup.index('ImGui.Button(origin is null ? "確認移除"'), popup.index("DeleteIfUnchanged()"))
        self.assertIn('ImGui.Button("取消")', popup)

    def test_text_on_tab_and_option_surfaces_has_at_least_four_point_five_contrast(self):
        ui = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text()
        grid = (PLUGIN / "XaiverTimelineJobControls.cs").read_text()
        tabs = ui.split("private static bool BeginReadableEditorTab", 1)[1].split("ImGuiCol.Text", 1)[0]
        tile = "\n".join(line for line in grid.splitlines() if "var fill =" in line or "var hover =" in line)

        def linear(c):
            c /= 255
            return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

        def luminance(rgb):
            return sum(weight * linear(int(rgb[i:i+2], 16))
                       for i, weight in ((0, .2126), (2, .7152), (4, .0722)))

        def check(rgb, fg):
            light, dark = sorted((luminance(rgb), luminance(fg)), reverse=True)
            self.assertGreaterEqual((light + .05) / (dark + .05), 4.5, rgb)

        for rgb in re.findall(r"0x([0-9A-F]{6})u", tabs):
            check(rgb, "FFFFFF")
        ink = re.search(r"var ink = on \? XaiverColor.FromHex\(0x([0-9A-F]{6})u\)", grid)[1]
        for line in tile.splitlines():
            on, off = re.findall(r"0x([0-9A-F]{6})u", line)
            check(on, ink)
            check(off, "FFFFFF")
            self.assertGreater(luminance(on), luminance(off))
