from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'


class OpenerSkillPicker(unittest.TestCase):
    def test_job_opener_slots_use_scoped_picker(self):
        editor = (PLUGIN / 'XaiverTimelineEditorPanel.cs').read_text()
        quick = (PLUGIN / 'XaiverTimelineEditorPanel.JobOpener.cs').read_text()
        self.assertIn('DrawOpener(fixedJob: job)', quick)
        self.assertIn('DrawQuickCountdown(job, potion: false)', quick)
        for expected in ('DrawOpenerSkill(row, fixedJob, XaiverOpenerSkillSlot.Gcd',
                         'DrawOpenerSkill(w, fixedJob, XaiverOpenerSkillSlot.Weave',
                         'DrawOpenerSkill(row, fixedJob, XaiverOpenerSkillSlot.Countdown'):
            self.assertIn(expected, editor)
        self.assertIn('DrawOpenerSkill(row, job, XaiverOpenerSkillSlot.Countdown', quick)

    def test_picker_lists_only_current_job_and_writes_numeric_id(self):
        picker = (PLUGIN / 'XaiverTimelineEditorPanel.SkillPicker.cs').read_text()
        catalog = (PLUGIN / 'XaiverSkillPanel.cs').read_text()
        self.assertIn('XaiverRoleLab.Find(job)', picker)
        self.assertIn('XaiverSkillPanel.GetSkills(entry)', picker)
        self.assertIn('ImGui.Selectable(', picker)
        self.assertIn('ApplySkillSelection(row, slot, skill.Id, skill.Label)', picker)
        self.assertIn('!a.IsPvP', catalog)
        self.assertIn('roleField?.GetValue(a.ClassJobCategory.Value) is true', catalog)
        self.assertIn('a.ClassJob.RowId == job.Row || a.ClassJob.RowId == baseClass', catalog)
