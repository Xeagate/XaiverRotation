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
        self.assertIn("戰鬥紀錄", plan)
        self.assertIn("預備下一場戰鬥", plan)
        self.assertIn("useBardSettings", plan)
        self.assertIn("TimelinePlayback.SongOverride ?? skillConfiguration", plugin)

    def test_early_system_stop_clears_timeline_even_without_rotation(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        block = plugin.split("if (stop != XaiverSystemStop.None)", 1)[1].split("if (dtrModeCycle", 1)[0]
        self.assertIn("TimelinePlayback.Stop(reason);", block)
        self.assertIn("XaiverTimelineObservation.Update(TimelinePlayback, now, isPlayerDead: isLocalPlayerDead);", block)
        self.assertEqual(plugin.count("XaiverTimelineObservation.Update(TimelinePlayback, now, isPlayerDead: isLocalPlayerDead)"), 2)
        self.assertIn("var isLocalPlayerDead = actor is { CurrentHp: 0 } || Condition[ConditionFlag.Unconscious];", plugin)
        observer = (PLUGIN / "XaiverTimelineObservation.cs").read_text()
        self.assertIn("Context(requireAlive: false)", observer)
        self.assertGreater(block.index("TimelinePlayback.Stop(reason);"), block.index("if (stop == XaiverSystemStop.Death)"))
        self.assertIn('TimelinePlayback.Stop("團滅：', plugin)
