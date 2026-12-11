from pathlib import Path
import unittest

PICKER = (Path(__file__).resolve().parents[2] /
          'src/DalamudPlugin/XaiverTimelineEditorPanel.SkillPicker.cs').read_text(encoding='utf-8')


class OpenerGcdIconGrid(unittest.TestCase):
    def test_gcd_weave_and_countdown_share_the_direct_icon_grid(self):
        self.assertIn('slot == XaiverOpenerSkillSlot.Gcd && !skill.UsesGcd', PICKER)
        self.assertIn('DrawOpenerSkillGrid(candidates, current, key, slot)', PICKER)
        self.assertIn('slot == XaiverOpenerSkillSlot.Weave && skill.UsesGcd', PICKER)
        grid = PICKER.split('internal static XaiverSkillPanel.Skill? DrawOpenerSkillGrid', 1)[1]
        self.assertIn('!skill.UsesGcd', grid)
        self.assertIn('ImGui.Selectable(', grid)
        self.assertIn('new GameIconLookup(skill.Icon)', grid)
        self.assertIn('draw.AddImage(', grid)
        self.assertIn('draw.AddText(', grid)
        self.assertIn('ImGui.SetTooltip(', grid)
        self.assertNotIn('UseAction(', grid)
        self.assertIn('ApplySkillSelection(row, slot, skill.Id, skill.Label)', PICKER)
