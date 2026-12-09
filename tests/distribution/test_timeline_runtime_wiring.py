import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src" / "DalamudPlugin"


class TimelineRuntimeWiring(unittest.TestCase):
    def test_plan_native_observation_does_not_schedule_skill_submissions(self):
        observer = (PLUGIN / "XaiverTimelineObservation.cs").read_text()
        plan = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        self.assertIn("target is { IsCasting: true }", observer)
        self.assertIn("IBattleNpc { IsCasting: true, CurrentHp: > 0", observer)
        self.assertIn("plan.WatchedNpcCasts.Contains((npc.NameId, npc.CastActionId))", observer)
        self.assertIn("target.CastActionId", observer)
        self.assertIn("XaiverPveTarget.IsAttackable", observer)
        self.assertIn("playback.RecordCast", observer)
        self.assertIn("TextUnformatted(text)", plan)
        self.assertNotIn("UseAction", observer + plan)
        self.assertNotIn("CommandManager", observer + plan)

    def test_plan_interface_imports_only_local_and_retains_combat_records(self):
        plan = (PLUGIN / "ActionTimelineWindow.cs").read_text()
        plugin = (PLUGIN / "Plugin.cs").read_text()
        self.assertIn("dialogs.OpenFileDialog", plan)
        self.assertIn("ImGui.GetClipboardText()", plan)
        workspace = (PLUGIN / "StatusWindow.cs").read_text()
        panel = (PLUGIN / "XaiverCombatRecordPanel.cs").read_text()
        self.assertNotIn('BeginTabItem("戰鬥紀錄")', plan)
        self.assertLess(workspace.index('DrawJobTab("職業狀態"'), workspace.index('DrawJobTab("戰鬥紀錄"'))
        self.assertLess(workspace.index('DrawJobTab("戰鬥紀錄"'), workspace.index('DrawJobTab(SolverTab'))
        self.assertIn('DrawTab("文字列表"', panel)
        self.assertIn('DrawTab("圖示流程"', panel)
        self.assertEqual(panel.count("timeline.Snapshot()"), 1)
        self.assertIn("HorizontalScrollbar", panel)
        self.assertIn("TryGetFromGameIcon", panel)
        self.assertIn("ImGui.SetTooltip", panel)
        self.assertIn("預備下一場戰鬥", plan)
        self.assertIn("useBardSettings", plan)
        self.assertIn("TimelinePlayback.SongOverride ?? skillConfiguration", plugin)
