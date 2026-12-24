from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src/DalamudPlugin"

class TankStanceTests(unittest.TestCase):
    def test_four_native_rows_and_default_off_per_job(self):
        policy = (ROOT / "src/RotationEngine/PvE/XaiverTankStancePolicy.cs").read_text()
        identity = (ROOT / "src/RotationEngine/PvE/XaiverPveActionIdentity.cs").read_text()
        for job, action, status, key, basejob, cat in (
            (19, 28, 79, "Iron Will", 1, 38), (21,48,91,"Defiance",3,44),
            (32,3629,743,"Grit",32,98), (37,16142,1833,"Royal Guard",37,149)):
            self.assertIn(f'{job} => new({action}, {status}, "{key}", 10)', policy)
            self.assertIn(f'[{action}] = ({basejob}, {cat}, false, "{key}")', identity)
        config = (PLUGIN / "Configuration.cs").read_text()
        self.assertIn('public HashSet<uint> AutoTankStanceJobs { get; set; } = new();', config)
        overlay = (PLUGIN / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn('if (XaiverTankStancePolicy.For(row) is not null) Add("自動坦姿", DrawTankStance);', overlay)
        own = overlay.split('private void DrawTankStance()', 1)[1].split('private void DrawTankDefense()', 1)[0]
        self.assertIn('configuration.AutoTankStanceJobs.Remove(row)', own)
        self.assertIn('configuration.AutoTankStanceJobs.Add(row)', own)
        self.assertIn('!pvp', own)

    def test_armed_preparation_and_safe_in_combat_dispatch(self):
        host = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        tank = (PLUGIN / "PvE/TankAutoRotation.cs").read_text()
        prep = tank.split('internal unsafe bool TryPrepareStance', 1)[1].split('private static int CountEngagedSplash', 1)[0]
        self.assertIn('if (alive) tank.ObserveStance(actor);', host)
        peaceful = host.split('== XaiverRotationPhase.WaitingForCombat)',1)[1].split('if (timelineOwnsActions)', 1)[0]
        self.assertIn('if (alive && !timelineOwnsActions && XaiverTankStancePolicy.For(armed.Job) is not null)', peaceful)
        self.assertIn('tank.TryPrepareStance(actor, now)', peaceful)
        self.assertIn('if (weave && !continuationPending && TryPrepareStance(actor, now, weave: true))', tank)
        self.assertIn('if (mitigationOnly) return;', tank)
        for gate in ('!Plugin.RotationEnabledFor(row)', 'Plugin.IsTraining', 'Plugin.IsTeachingProbe',
            'Plugin.ClientState.IsPvP', 'Plugin.TimelinePlayback.IsArmed', 'Plugin.TimelineExecutor.Active',
            'action.CanTargetSelf', 'action.CanTargetHostile', 'XaiverLocalActionRows.Key(action)',
            'ui->IsUnlockLinkUnlockedOrQuestCompleted(unlock)',
            'manager->ActionQueued', 'Plugin.WaitingForActionConfirmation', 'manager->AnimationLock != 0',
            'adjusted == stance.Action', 'manager->GetActionStatus(ActionType.Action, stance.Action, Self)',
            'stanceReceipt.Pending(actor.GameObjectId, row)', 'Submit(manager, new(stance.Action, Self, stance.Key)',
            'stanceReceipt.Accepted(actor.GameObjectId, row)'):
            self.assertIn(gate, prep)
        self.assertNotIn('stanceReceipt.Reset', tank)
        self.assertNotIn('32065', prep)
        active = tank.split('private static bool HasTankStance', 1)[1].split('internal void ObserveStance',1)[0]
        self.assertIn('status.StatusId == stance.Status', active)
        self.assertNotIn('RemainingTime', active)
