import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class LiveSessionRecovery(unittest.TestCase):
    def test_only_healers_continue_without_a_hostile_target(self):
        body = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        self.assertIn('first == null && PickRotation(armed.Job)?.AllowsTargetless != true', body)
        self.assertIn("if (supportSession) activeRotation?.Update(actor, null);", body)
        self.assertIn("supportSession = executor.AllowsTargetless;", body)
        self.assertIn("supportSession = false;", body)
        self.assertIn("first?.GameObjectId ?? 0", body)

    def test_target_exceptions_do_not_admit_unengaged_non_dummy_targets(self):
        target = (PLUGIN / "PvE/XaiverTargetSelector.cs").read_text()
        self.assertIn("!IsFighting(enemy) || !engagedTargets.Contains(enemy.TargetObjectId)", target)
        self.assertIn("if (best is null && Plugin.TargetManager.Target is IBattleNpc selected", target)
        self.assertIn("if (XaiverTargetRanking.IsNoTarget(attacked)) return IsSelectedEngagedDummy(enemy)", target)
        self.assertIn("RangeBand(toHitbox, ordinaryRange, hasMeleeAreaBand, dragonLine)", target)
        self.assertIn("21 or 32 or 37 => 20", target)
        self.assertIn("rangeBand > bestRangeBand", target)


    def test_action_stall_is_reported_without_restarting_or_changing_modes(self):
        body = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        read = body.split("public string Status", 1)[1].split("internal static string? StartBlockedReason", 1)[0]
        self.assertIn("Plugin.IsTraining", read)
        self.assertIn("Math.Max(targetReadyAt, Plugin.Trace.LatestAcceptedAt)", read)
        self.assertIn("8 秒未送出技能", read)
        self.assertNotIn("Stop(", read)
        self.assertNotIn("Start(", read)

    def test_wipe_event_is_framework_owned_and_resets_context(self):
        source = (PLUGIN / "Plugin.cs").read_text()
        self.assertIn("DutyState.DutyWiped += dutyWipeHandler", source)
        self.assertIn("DutyState.DutyWiped -= dutyWipeHandler", source)
        self.assertLess(source.index("autoRotation.OnDutyWipe(preserveDrkContinuousSession:retainDrk);"), source.index("TimelineExecutor.Tick("))
        self.assertLess(source.index('TimelinePlayback.Stop("團滅'), source.index("autoRotation.Update(suppress);"))
        self.assertIn('Timeline.ObserveCombat(0, 0, false, 0);', source)
        self.assertIn('TimelinePlayback.Stop("團滅', source)

    def test_resurrection_uses_real_executor_and_never_restarts_opener(self):
        body = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        mch = (PLUGIN / "PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("private IRotation? activeRotation;", body)
        self.assertIn("activation.Resuming", mch)
        self.assertIn("openerStep = resumedEncounter ? XaiverMachinistOpener.Done", mch)
        self.assertIn("enemy.GameObjectId == enemyId", body)
        self.assertIn("session.Target != 0 ? session.Target : timelineEnemy;", body)
        self.assertIn("suspendedEnemy = encounteredEnemy;", body)
        self.assertIn("timelineEnemy = timelineTarget.GameObjectId;", body)
        self.assertLess(body.index("case XaiverRecoveryDecision.Suspend:"), body.index("executor.Update(actor, target)"))
