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

    def test_death_observation_tracks_real_player_state_before_cast_poll_without_stopping_the_plan(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        observer = (PLUGIN / "XaiverTimelineObservation.cs").read_text()
        death = plugin.split("if (stop == XaiverSystemStop.Death)", 1)[1].split("// Stop regular recovery", 1)[0]
        self.assertIn("isPlayerDead: isLocalPlayerDead", death)
        self.assertNotIn("TimelineExecutor.Tick", death)
        self.assertGreaterEqual(plugin.count("isPlayerDead: isLocalPlayerDead"), 2)
        self.assertLess(observer.index("Context(requireAlive: false)"), observer.index("if (now < nextPoll) return"))
        self.assertIn("ResetCastSamples()", observer)

    def test_death_keeps_read_only_timeline_when_an_opener_was_armed(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        rotation = (PLUGIN / "PvE" / "CombatAutoRotation.cs").read_text()
        branch = plugin.split("if (stop == XaiverSystemStop.Death)", 1)[1].split("if (dtrModeCycle", 1)[0]
        stop_method = rotation.split("public void Stop(", 1)[1].split("private void ResetSession", 1)[0]
        self.assertIn("preserveTimelinePlayback: true", branch)
        self.assertIn("if (!preserveTimelinePlayback && Plugin.TimelinePlayback.Plan?.ExecutesOpener", stop_method)
        self.assertIn("TimelineExecutor.SuspendWipeAuthorization", stop_method)
        self.assertIn('TimelinePlayback.Stop("團滅', plugin)


    def test_scoped_drk_cutscene_retains_only_existing_mode_and_waits_before_senders(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        driver = (PLUGIN / "PvE" / "CombatAutoRotation.cs").read_text()
        branch = plugin.split("else if (stop == XaiverSystemStop.Cutscene && !Transitioning && !dutyDone &&",1)[1].split("if (dtrModeCycle",1)[0]
        self.assertIn("autoRotation.SuspendDrkIntermission(drkScope,true,RotationControlsVisible)",branch)
        self.assertIn("FrameGate(reason);",branch)
        self.assertIn("return;",branch)
        pause = plugin.split("var drkIntermissionRotation=autoRotation.ObserveDrkIntermission",1)[1].split("if (limitedJobPilot.IsArmed)",1)[0]
        self.assertIn("XaiverDrkIntermissionRotationDecision.Wait)",pause)
        self.assertIn("XaiverDrkIntermissionRotationDecision.Stop)",pause)
        self.assertLess(pause.index("XaiverDrkIntermissionRotationDecision.Stop)"),pause.index("emergencyInvulnerability.TryUse("))
        self.assertLess(pause.index("emergencyInvulnerability.TryUse("),pause.index("XaiverDrkIntermissionRotationDecision.Wait)"))
        self.assertIn("return;",pause.split("XaiverDrkIntermissionRotationDecision.Wait)",1)[1])
        self.assertLess(plugin.index("XaiverDrkIntermissionRotationDecision.Wait)"),plugin.index("TimelineExecutor.Tick("))
        resume = driver.split("internal XaiverDrkIntermissionRotationDecision ObserveDrkIntermission",1)[1].split("public void Stop(",1)[0]
        self.assertIn("XaiverTargetSelector.CanContinueAuto",resume)
        self.assertNotIn("Plugin.TargetManager.Target =",resume)
        self.assertNotIn("Start(",resume)
        stop = driver.split("public void Stop(",1)[1].split("private void ResetSession(",1)[0]
        self.assertIn("drkIntermissionRotation.Reset();",stop)

    def test_ucob_cutscene_observation_cannot_reach_skill_submission(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        observer = (PLUGIN / "XaiverTimelineObservation.cs").read_text()
        branch = plugin.split("else if (stop == XaiverSystemStop.Cutscene && !Transitioning && !dutyDone &&", 1)[1].split("if (dtrModeCycle", 1)[0]
        self.assertIn("TimelinePlayback.MayObserveUcobCutscene", branch)
        self.assertIn("ucobCutscene: true", branch)
        self.assertIn("autoRotation.Stop(reason, preserveTimelinePlayback: true,", branch)
        self.assertNotIn("TimelineExecutor.Tick", branch)
        self.assertNotIn("TryLiveSkill", branch)
        self.assertLess(plugin.index('TimelinePlayback.Stop("團滅'), plugin.index("else if (stop == XaiverSystemStop.Cutscene"))
        self.assertIn("Plugin.ClientState.TerritoryType == XaiverUcobRaidPreview.Territory", observer)
        self.assertNotIn("UseAction", observer)
