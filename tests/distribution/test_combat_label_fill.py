import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2] / "src"
WINDOW = (ROOT / "DalamudPlugin" / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
FIT = (ROOT / "RotationEngine" / "PvE" / "XaiverJobCombatWindowFit.cs").read_text(encoding="utf-8")

class CombatLabelFill(unittest.TestCase):
    def test_measured_label_not_global_or_geometry_scale(self):
        self.assertIn("LabelScale(Vector2 measured, Vector2 button, float em)", FIT)
        self.assertIn(".78f * button.X", FIT)
        self.assertIn("ButtonHeightEm = 1.7f", FIT)
        button = WINDOW.split("private bool DrawButton(", 1)[1].split("private void ExplainOption(", 1)[0]
        self.assertIn('ImGui.Button($"{label}##JobCombat{id}", new Vector2(-1, ButtonHeightEm * ImGui.GetFontSize()))', button)
        self.assertIn('DrawAdaptiveButtonLabel(label, textColor)', button)
        self.assertIn('var textColor = ImGui.GetColorU32(ImGuiCol.Text)', button)
        self.assertIn('ImGui.PushStyleColor(ImGuiCol.Text, 0u)', button)
        self.assertIn('ImGui.GetItemRectMin()', button)
        self.assertIn('ImGui.GetItemRectMax()', button)
        self.assertIn('XaiverJobCombatWindowFit.LabelScale(measured, size, em)', button)
        self.assertIn('draw.AddText(ImGui.GetFont(), em * scale', button)
        self.assertIn('draw.PushClipRect(', button)
        self.assertNotIn('SetWindowFontScale', button)
        self.assertIn('ImGui.Checkbox($"{label}##JobCombat{id}"', button)
        self.assertIn('ExplainButton();', button)

if __name__ == '__main__': unittest.main()
