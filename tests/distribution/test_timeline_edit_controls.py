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

    def test_timeline_operator_layout(self):
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text()
        wide = editor.split('BeginTable("XaiverTimelineRegionColumnsV5", 4', 1)[1].split("finally", 1)[0]
        labels = ("錨點／區間／技能", "時間軸刻度", "行為組屬性", "節點屬性")
        positions = [wide.index(f'Region("{label}"') for label in labels]
        self.assertEqual(positions, sorted(positions))
        self.assertIn("ImGuiTableFlags.ScrollX", wide)
        self.assertIn("ImGuiTableColumnFlags.WidthFixed", wide)
        region = editor.split("private void Region(", 1)[1].split("private void DrawRuler", 1)[0]
        self.assertIn("TabSurface(normal, look.IsLight)", region)
        self.assertIn("ImGuiCol.ChildBg, surface", region)
        self.assertIn("ImGuiCol.Text, ink", region)
        self.assertIn("ImGuiStyleVar.ChildBorderSize, 1.5f", region)
        self.assertIn("ImGui.PopStyleColor(13)", region)
        territory = editor.split("private void DrawTerritoryChoices", 1)[1].split("private static string JobDisplayName", 1)[0]
        self.assertIn("XaiverUltimateTimelines.Encounters.Select", territory)
        self.assertNotIn("GetExcelSheet", territory)
        self.assertIn('?? $"自訂 #{current}"', editor)

    def test_timeline_default_window_fit_and_first_two_regions(self):
        window = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        editor = (PLUGIN / "XaiverTimelineEditorPanel.cs").read_text()
        self.assertIn("OnOpen() => fitOnOpen = true", window)
        self.assertIn("XaiverTimelineWindowFit.Measure(viewport.WorkSize, em, scale)", window)
        self.assertIn("Size = fitOnOpen ? fit : null", window)
        self.assertIn("ImGui.SetNextWindowPos(viewport.WorkPos + (viewport.WorkSize - fit * scale) * .5f", window)
        self.assertIn("ImGuiTableFlags.NoSavedSettings", editor)
        self.assertIn('=> $"01  {title}"', editor)
        for number in ('02', '03', '04'):
            self.assertIn(f'=> $"{number}  {{title}}"', editor)
        self.assertIn("major = tickMs % 1000 == 0", editor)
        ticks = editor.split("var major = tickMs % 1000 == 0", 1)[1].split("if (last < ruler.RowCount)", 1)[0]
        self.assertIn("major ? ink : Vector4.Lerp(ink, surface, .18f)", ticks)
        self.assertNotIn("AddRectFilled", ticks)
        self.assertIn("major ? .58f : .82f", ticks)
        self.assertIn("if (ImGui.IsItemHovered()) ImGui.SetTooltip(row)", editor)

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
        tabs = ui.split("internal bool BeginReadableEditorTab", 1)[1].split("private void DrawDocumentToolbar", 1)[0]
        outer = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        self.assertIn("editor.TabAppearance = appearance", outer)
        self.assertEqual(outer.count("editor.BeginReadableEditorTab("), 6)
        self.assertIn("BeginReadableEditorTab(tab, flags)", ui)
        self.assertIn("var look = TabAppearance.Look", tabs)
        self.assertEqual(tabs.count("TabSurface("), 3)
        self.assertIn("ImGuiCol.Text, ink", tabs)
        self.assertIn("AddRectFilled", tabs)
        self.assertEqual(tabs.count("PushStyleColor("), 6)
        self.assertIn("ImGui.PopStyleColor(6)", tabs)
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

        # Tab colours are now dynamic; NativeTimelineEditor.SmokeTests exercises TabSurface.
        self.assertNotIn("FromHex(", tabs)
        ink = re.search(r"var ink = on \? XaiverColor.FromHex\(0x([0-9A-F]{6})u\)", grid)[1]
        for line in tile.splitlines():
            on, off = re.findall(r"0x([0-9A-F]{6})u", line)
            check(on, ink)
            check(off, "FFFFFF")
            self.assertGreater(luminance(on), luminance(off))
