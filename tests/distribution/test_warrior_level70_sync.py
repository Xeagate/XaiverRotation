import pathlib
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
WAR = SOURCE.split("case XaiverTankJob.Warrior:", 1)[1].split("case XaiverTankJob.DarkKnight:", 1)[0]


class WarriorLevel70SyncTests(unittest.TestCase):
    def test_lv70_keeps_basic_spenders_and_does_not_admit_later_transforms(self):
        self.assertRegex(WAR, r'actor.Level >= 80 \? \["Fell Cleave", "Inner Chaos"\]\s*:\s*actor.Level >= 54 \? \["Fell Cleave"\]')
        self.assertRegex(WAR, r'actor.Level >= 72 \? \["Decimate", "Chaotic Cyclone"\]\s*:\s*actor.Level >= 60 \? \["Decimate"\]')
        self.assertIn('actor.Level >= 70 ? ["Inner Release"]', WAR)
        self.assertIn('actor.Level >= 72 && Own(1897)', WAR)
        self.assertIn('actor.Level >= 64 ? Ready("Upheaval", singleTarget)', WAR)
        self.assertIn('var orogeny = area && actor.Level >= 86', WAR)
        self.assertIn('Own(WarriorWrathfulStatus) && actor.Level >= 96', WAR)
        self.assertIn('Own(WarriorRuinationReadyStatus) && actor.Level >= 100', WAR)

    def test_native_free_spender_is_not_blocked_by_absent_tempest(self):
        self.assertIn("free = actor.Level >= 70 && Own(1177);", WAR)
        self.assertIn("if ((free || canBeginWarriorBurst || gauge >= 90) && !refreshBeforePaidSpender)", WAR)
        self.assertIn("MayActivateWarriorBurst(canEstablishTempest, tempest)", WAR)
        self.assertIn("MaySpendInfuriate(gauge, charges, max,", WAR)
        self.assertIn("XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level)", SOURCE)

    def test_sync_charge_and_tempest_priority_use_real_native_data(self):
        self.assertIn("SyncedWarriorInfuriateChargeAtRisk", WAR)
        self.assertIn("(int)m->GetCurrentCharges(infuriate.Id)", WAR)
        self.assertIn("GetRecastTimeElapsed(ActionType.Action, infuriate.Id)", WAR)
        self.assertIn("PreferSyncedWarriorTempestRefresh", WAR)
        self.assertIn("refreshCombo.IsValid", WAR)
        self.assertIn("|| capSoon", WAR)

    def test_tempest_plan_only_depends_on_unlocked_combo_finishers(self):
        for skill in ("Storm's Eye", "Mythril Tempest"):
            self.assertIn(f'UnlockedQuestAction(rows.GetValueOrDefault("{skill}"))', WAR)
        self.assertIn('tempest <= 12 && eyeAvailable', WAR)
        self.assertIn('Prior("Overpower") && mythrilAvailable', WAR)


if __name__ == "__main__":
    unittest.main()
