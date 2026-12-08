import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EDITOR = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
PLAN = (ROOT / "src/RotationEngine/XaiverTimelinePlan.cs").read_text(encoding="utf-8")

class TimelineSkillModeWiringTests(unittest.TestCase):
    def test_explicit_two_mode_selector(self):
        self.assertIn('ActionTypes = ["forceskill", "queueskill"]', EDITOR)
        self.assertIn('Choice(action, "Type", "使用技能", ActionTypes)', EDITOR)
        self.assertIn('"forceskill" => "強制使用", "queueskill" => "加入佇列"', EDITOR)
        self.assertIn('不會略過冷卻或自動施放', EDITOR)
        self.assertIn('case "bardsongduration":', EDITOR)
        self.assertIn('case "enqueueskillgroup":', EDITOR)
        self.assertIn('type is "action" or "enqueueskill" or "forceskill" or "queueskill"', PLAN)
