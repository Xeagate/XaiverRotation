from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]/'src/DalamudPlugin/PvE'
class PaladinQuestRankRecovery(unittest.TestCase):
    def test_actual_tank_combo_recovers_only_quest_locked_royal(self):
        tank=(ROOT/'TankAutoRotation.cs').read_text()
        source=(ROOT/'XaiverTankQuestSyncNative.cs').read_text()
        block=tank.split('case XaiverTankJob.Paladin:',1)[1].split('case XaiverTankJob.Warrior:',1)[0]
        self.assertIn('gcd && !single.IsValid && Prior("Riot Blade")',block)
        self.assertIn('XaiverTankQuestSyncNative.ReadyRageAfterLockedRoyal',block)
        self.assertIn('single = Ready("Rage of Halone", singleTarget);',block)
        self.assertIn('royal.UnlockLink.RowId == 0',source)
        self.assertIn('ui->IsUnlockLinkUnlockedOrQuestCompleted(royal.UnlockLink.RowId)',source)
        self.assertIn('manager->GetAdjustedActionId(RageOfHalone) == RageOfHalone',source)
        self.assertIn('Plugin.AllowsSkill(RageOfHalone, RoyalAuthority)',source)
        self.assertIn('manager->GetActionStatus(ActionType.Action, RageOfHalone, target.GameObjectId) == 0',source)
        self.assertNotIn('UseAction(',source)
