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
        self.assertEqual({"showhint", "skillhint", "joboptions", "queueskill", "forceskill", "queueaction", "forceaction", "partyMitigationByJob", "bursthold", "burstrelease"}, values)
        self.assertIn('Choice(action, "Type", "節點動作", ActionTypes)', EDITOR)
        self.assertIn('"forceskill" => "優先技能提示", "queueskill" => "依序技能提示"', EDITOR)
        self.assertIn('case "hudvisible":', EDITOR)
        self.assertIn('if (type == "hudvisible")', PLAN)
        self.assertIn('不會略過冷卻或自動施放', EDITOR)
        self.assertIn('case "bardsongduration":', EDITOR)
        self.assertIn('case "enqueueskillgroup":', EDITOR)
        self.assertIn('type is "action" or "skillhint" or "enqueueskill" or "forceskill" or "queueskill"', PLAN)

    def test_new_actions_are_distinct_from_legacy_hints(self):
        root = ROOT / "src/DalamudPlugin"
        window = (root / "ActionTimelineWindow.cs").read_text(encoding="utf-8")
        executor = (root / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        host = (root / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('"queueaction" => "加入佇列", "forceaction" => "強制使用"', EDITOR)
        self.assertIn('if (type is "queueaction" or "forceaction")', PLAN)
        self.assertIn("useLiveSkills && rotation.IsEnabled && !Plugin.IsTraining", window)
        self.assertIn("if (!suppress && !TimelineExecutor.Active)", host)
        self.assertIn("if (!Submit(player, enemy, step, fighting: true, countdown: null, allyTicket: allyTicket,", executor)
        self.assertIn("finalProvokeGuard: provoke ?", executor)

    def test_observed_ally_tbn_is_not_a_global_retarget(self):
        executor = (ROOT / "src/DalamudPlugin/XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        self.assertIn("XaiverRaidMitigationTicket? allyTicket = null;", executor)
        self.assertIn("if (drk.Assignment.Recipient == XaiverRaidMitigationRecipient.CoTank)", executor)
        self.assertIn("!fighting || !step.Self || step.Row != XaiverUcobDrkMitigation.Tbn", executor)
        self.assertIn("RecheckDrkAllyTarget(player, ally)", executor)
        self.assertIn("caster.CastTargetObjectId != ticket.Recipient", executor)
        self.assertIn("ActionManager.GetActionInRangeOrLoS(XaiverUcobDrkMitigation.Tbn", executor)
        self.assertIn("targetId = legalAlly.GameObjectId;", executor)
        self.assertNotIn("Plugin.TargetManager.Target =", executor)
        self.assertNotIn("Plugin.TargetManager.SoftTarget =", executor)

    def test_timeline_options_update_the_real_combat_switches_not_window_visibility(self):
        root = ROOT / "src/DalamudPlugin"
        controls = (root / "XaiverTimelineJobControls.cs").read_text(encoding="utf-8")
        overlay = (root / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        host = (root / "Plugin.cs").read_text(encoding="utf-8")
        self.assertIn('if (type == "joboptions")', PLAN)
        self.assertIn("DrawTimelineJobOptions(action, skillJob)", EDITOR)
        self.assertIn("XaiverJobCombatControls.DescribeForTimeline(job)", controls)
        self.assertIn("timelineOptions.Add", overlay)
        self.assertIn("XaiverTimelineJobControls.EffectiveSkill(job, row", host)
        self.assertIn("XaiverTimelineJobControls.EffectiveFlags(31u", host)
        self.assertNotIn(".Save(", controls)
        self.assertNotIn("Window.IsOpen", controls)

        self.assertIn("XaiverTimelineJobOptionPolicy.EffectiveSkill", controls)
        self.assertIn("EffectiveSkill(row, id", overlay)
        self.assertIn("timelineControlled", overlay)
