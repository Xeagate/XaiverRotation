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
        self.assertIn('if (weave && !continuationPending && TryPrepareStance(actor, now, weave: true, weaveReference: gcdReference))', tank)
        self.assertIn('if (mitigationOnly) return;', tank)
        for gate in ('(!standalone && !Plugin.RotationEnabledFor(row))', 'Plugin.IsTraining', 'Plugin.IsTeachingProbe',
            'Plugin.ClientState.IsPvP', 'Plugin.TimelineExecutor.Active', 'Plugin.TimelineExecutor.RetryPending',
            'action.CanTargetSelf', 'action.CanTargetHostile', 'XaiverLocalActionRows.Key(action)',
            'ui->IsUnlockLinkUnlockedOrQuestCompleted(unlock)',
            'manager->ActionQueued', 'Plugin.WaitingForActionConfirmation', 'manager->AnimationLock != 0',
            'adjusted == stance.Action', 'manager->GetActionStatus(ActionType.Action, stance.Action, Self)',
            'stanceReceipt.Pending(actor.GameObjectId, row)', 'Submit(manager, new(stance.Action, Self, stance.Key)',
            'stanceReceipt.Accepted(actor.GameObjectId, row)'):
            self.assertIn(gate, prep)
        self.assertNotIn('stanceReceipt.Reset', tank)
        self.assertNotIn('32065', prep)
        self.assertNotIn('Plugin.TimelinePlayback.IsArmed', prep)
        self.assertNotIn('Plugin.TimelinePlayback.IsAutoFollowEnabled', prep)
        active = tank.split('private static bool HasTankStance', 1)[1].split('internal void ObserveStance',1)[0]
        self.assertIn('status.StatusId == stance.Status', active)
        self.assertNotIn('RemainingTime', active)

    def test_rotation_off_tick_is_separate_self_only_and_never_clips_manual_gcd(self):
        plugin = (PLUGIN / "Plugin.cs").read_text()
        host = (PLUGIN / "PvE/CombatAutoRotation.cs").read_text()
        tank = (PLUGIN / "PvE/TankAutoRotation.cs").read_text()
        standalone_tick = plugin.split('if (!autoRotation.IsEnabled)\n        {', 1)[1].split('if (!pvp && !dutyDone && !Transitioning', 1)[0]
        self.assertLess(standalone_tick.index('if (TimelineExecutor.TryLiveSkill(TimelinePlayback, now))'),
                        standalone_tick.index('autoRotation.TryStandaloneStance(actor, now)'))
        self.assertIn('return; // A live mitigation has submitted', standalone_tick)
        self.assertIn('!pvp && !dutyDone && !wiped && !Transitioning && !ViewingCutscene && ClientState.IsLoggedIn', standalone_tick)
        self.assertIn('!isLocalPlayerDead', standalone_tick)
        self.assertIn('!IsTraining', standalone_tick)
        self.assertIn('XaiverTankStancePolicy.Enabled(actor.ClassJob.RowId, Configuration.AutoTankStanceJobs)', standalone_tick)
        self.assertIn('autoRotation.TryStandaloneStance(actor, now)', standalone_tick)
        self.assertIn('return; // A separate self-only action may have submitted this frame.', standalone_tick)
        independent = host.split('internal bool TryStandaloneStance',1)[1].split('internal bool TryStandaloneMonkPreparation',1)[0]
        self.assertIn('XaiverTankStancePolicy.MayRunStandalone(IsEnabled', independent)
        self.assertIn('Plugin.TimelineExecutor.RetryPending', independent)
        self.assertNotIn('Plugin.TimelinePlayback.IsArmed', independent)
        self.assertNotIn('Plugin.TimelinePlayback.IsAutoFollowEnabled', independent)
        self.assertIn('tank.TryPrepareStance(actor, now, standalone: true)', independent)
        for prohibited in ('Start(', 'Stop(', 'TargetManager', 'SetArea', 'session ='):
            self.assertNotIn(prohibited, independent)
        prep = tank.split('internal unsafe bool TryPrepareStance',1)[1].split('private static int CountEngagedSplash',1)[0]
        self.assertIn('(!standalone && !Plugin.RotationEnabledFor(row))', prep)
        self.assertIn('(!weave && !standalone && Plugin.Condition[ConditionFlag.InCombat])', prep)
        self.assertIn('XaiverTankStancePolicy.StandaloneGcdRow(row)', prep)
        self.assertIn('XaiverLocalActionRows.Key(clockAction) != expectedStarter', prep)
        self.assertIn('manager->IsRecastTimerActive(ActionType.Action, clock)', prep)
        self.assertIn('onAccepted: () => stanceReceipt.Accepted(actor.GameObjectId, row)', prep)
        submit = tank.split('private unsafe bool Submit(',1)[1]
        self.assertLess(submit.index('Plugin.TrainingBlocksSubmission'), submit.index('manager->UseAction'))
        self.assertLess(submit.index('manager->UseAction'), submit.index('onAccepted?.Invoke()'))
        self.assertLess(submit.index('onAccepted?.Invoke()'), submit.index('Plugin.Trace.Accepted'))
