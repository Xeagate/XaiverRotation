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
