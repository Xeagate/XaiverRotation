import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EDITOR = (ROOT / "src/DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text(encoding="utf-8")
PLAN = (ROOT / "src/RotationEngine/XaiverTimelinePlan.cs").read_text(encoding="utf-8")

class TimelineSkillModeWiringTests(unittest.TestCase):
    def test_node_actions_keep_both_skill_modes_and_add_hud(self):
        selector = re.search(r"ActionTypes\s*=\s*\[([^\]]+)\]", EDITOR)
        self.assertIsNotNone(selector)
        values = set(re.findall(r'"([^"]+)"', selector.group(1)))
        self.assertEqual({"showhint", "skillhint", "hudvisible", "queueskill", "forceskill"}, values)
        self.assertIn('Choice(action, "Type", "節點動作", ActionTypes)', EDITOR)
        self.assertIn('"forceskill" => "優先技能提示", "queueskill" => "依序技能提示"', EDITOR)
        self.assertIn('case "hudvisible":', EDITOR)
        self.assertIn('if (type == "hudvisible")', PLAN)
        self.assertIn('不會略過冷卻或自動施放', EDITOR)
        self.assertIn('case "bardsongduration":', EDITOR)
        self.assertIn('case "enqueueskillgroup":', EDITOR)
        self.assertIn('type is "action" or "skillhint" or "enqueueskill" or "forceskill" or "queueskill"', PLAN)
