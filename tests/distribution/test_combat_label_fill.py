import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2] / "src"
WINDOW = (ROOT / "DalamudPlugin" / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
FIT = (ROOT / "RotationEngine" / "PvE" / "XaiverJobCombatWindowFit.cs").read_text(encoding="utf-8")

class CombatLabelFill(unittest.TestCase):
    def test_measured_label_not_global_or_geometry_scale(self):
        self.assertIn("UniformLabelScale(IEnumerable<(Vector2 Measured, Vector2 Button)> labels, float em, float allJobWidth = 0)", FIT)
        self.assertIn("TankLabelScale = 1.10f", FIT)
        self.assertIn("var common = TankLabelScale", FIT)
        self.assertIn("MathF.Max(measured.X, allJobWidth)", FIT)
        self.assertIn("CommonCaptionWidth(em)", WINDOW)
        self.assertIn("registry.BuildButtons(describeOnly: true)", WINDOW)
        self.assertNotIn(".78f * button.X", FIT)
        self.assertIn("ButtonHeightEm = 1.7f", FIT)
        button = WINDOW.split("private bool DrawButton(", 1)[1].split("private void ExplainOption(", 1)[0]
        self.assertIn('ImGui.Button($"{label}##JobCombat{id}", new Vector2(-1, ButtonHeightEm * ImGui.GetFontSize()))', button)
        self.assertIn('frameLabels.Add((caption, textColor', button)
        self.assertIn('var caption = XaiverJobCombatWindowFit.OverlayCaption(label)', button)
        self.assertIn('if (caption != label) description = $"{label}：{description}";', button)
        self.assertIn('captions.Select(XaiverJobCombatWindowFit.OverlayCaption)', WINDOW)
        self.assertIn('if (XaiverPartyMitigationPolicy.SplitSupported(job.Row))', WINDOW)
        self.assertIn('var textColor = ImGui.GetColorU32(ImGuiCol.Text)', button)
        self.assertIn('ImGui.PushStyleColor(ImGuiCol.Text, 0u)', button)
        self.assertIn('ImGui.GetItemRectMin()', button)
        self.assertIn('ImGui.GetItemRectMax()', button)
        self.assertIn('XaiverJobCombatWindowFit.UniformLabelScale(', button)
        self.assertIn('draw.AddText(ImGui.GetFont(), em * scale', button)
        self.assertIn('if (!asCheckboxes) DrawUniformButtonLabels();', WINDOW)
        self.assertIn('frameLabels.Select(x => (x.Measured, x.Max - x.Min))', button)
        self.assertIn('draw.PushClipRect(', button)
        self.assertNotIn('SetWindowFontScale', button)
        self.assertIn('ImGui.Checkbox($"{label}##JobCombat{id}"', button)
        self.assertIn('ExplainButton();', button)

if __name__ == '__main__': unittest.main()
