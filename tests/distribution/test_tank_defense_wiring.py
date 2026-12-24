from pathlib import Path
import unittest

ROOT = Path(__file__).parents[2] / "src/DalamudPlugin"

class TankDefenseWiring(unittest.TestCase):
    def test_native_entry_uses_existing_weave_and_timeline_gate(self):
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        gate = tank.split("now >= nextDefenseAttempt",1)[1].split("if (medicineEffect is",1)[0]
        for required in ("AutoTankDefenseJobs", "Plugin.IsTraining", "Plugin.IsTeachingProbe",
                         "TimelinePlayback.IsArmed", "TimelinePlayback.IsAutoFollowEnabled",
                         "TimelineExecutor.Active", "weave, continuationPending",
                         "XaiverTankDefenseWeave.Find", "Submit(m, new(defense.Move.Row",
                         "nextDefenseAttempt = now + 5000"):
            self.assertIn(required, gate)
        self.assertIn("public HashSet<uint> AutoTankDefenseJobs { get; set; } = new();",
                      (ROOT / "Configuration.cs").read_text())

    def test_native_defense_never_guesses_buster_target(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        for required in ("enemy.CastTargetObjectId", "XaiverTankDefensePolicy.SelfTankbuster",
                         "XaiverTankDefensePolicy.RaidwideCast", "enemy.TargetObjectId == actor.GameObjectId",
                         "Plugin.DutyState.ContentFinderCondition", "XaiverPveTarget.IsAttackable",
                         "Protected(ActiveStatuses", "GroupProtected(ActiveStatuses",
                         "GetAdjustedActionId(action.Parent)", "GetActionStatus(ActionType.Action, action.Row, target)",
                         "IsUnlockLinkUnlockedOrQuestCompleted", "Resources(action", "TankDefenseRaidwideIn"):
            self.assertIn(required, source)
        self.assertNotIn("UseAction(", source)
        self.assertNotIn("TankbusterSoon", source)

    def test_native_mitigation_never_targets_party_member(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        self.assertIn("enemy.CastTargetObjectId, actor.GameObjectId, job", source)
        self.assertIn("action.ExplicitSelf ? actor.GameObjectId : Self", source)
        self.assertNotIn("AllyBuster", source)
        self.assertNotIn("party.FirstOrDefault", source)
        self.assertNotIn("recipient.GameObjectId", source)

    def test_independent_reprisal_uses_only_exact_caster_and_shared_receipt(self):
        source = (ROOT / "PvE/XaiverTankDefenseWeave.cs").read_text()
        tank = (ROOT / "PvE/TankAutoRotation.cs").read_text()
        config = (ROOT / "Configuration.cs").read_text()
        plugin = (ROOT / "Plugin.cs").read_text()
        self.assertIn("AutoReprisalJobs { get; set; } = new();", config)
        migration = config.split("internal void MigrateReprisalSettings()", 1)[1].split("public ", 1)[0]
        self.assertIn("if (ReprisalSettingsMigrated) return;", migration)
        self.assertIn("MigrateReprisalJobs(AutoTankDefenseJobs, AutoReprisalJobs)", migration)
        self.assertIn("ReprisalSettingsMigrated = true;", migration)
        self.assertIn("Configuration.MigrateReprisalSettings();", plugin)
        self.assertIn("AutoReprisalFor(jobRow) == true", tank)
        self.assertIn("defenseReceipt.Accepted(accepted)", tank)
        self.assertIn("if (defenseEnabled && busterEvent is not null", source)
        self.assertIn("if (defenseEnabled && XaiverTankDefensePolicy.TrashPressure", source)
        reprisal = source.split("if (raidCaster is not null && XaiverTankDefensePolicy.MayUseReprisal",1)[1].split("// Shake It Off",1)[0]
        self.assertIn("reprisalEnabled", reprisal)
        self.assertIn("raidEvent is not null, Within(actor, raidCaster, 5)", reprisal)
        self.assertIn("Contains(1193u)", reprisal)
        self.assertIn('Ready(new(7535,7535,22,"Reprisal"))', reprisal)
        self.assertIn("return new(reprisal,raidEvent)", reprisal)
        self.assertIn("if (defenseEnabled && (job != 21",source)
        self.assertLess(source.index("return new(reprisal,raidEvent)"),source.index("TryKind(XaiverTankDefenseKind.Raidwide)"))
