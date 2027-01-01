import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/'src/DalamudPlugin'
class CooldownMedicineWiring(unittest.TestCase):
    def test_all_six_native_adapters_preserve_existing_safety(self):
        for job in ('Tank','Caster','Healer','Melee','Ranged','Machinist'):
            with self.subTest(job=job):
                p=(SRC/'PvE'/f'{job}AutoRotation.cs').read_text()
                self.assertIn('XaiverMachinistMedicine.CooldownDue(',p)
                self.assertIn('XaiverMachinistMedicine.TimedDue(',p)
                self.assertIn('XaiverMachinistMedicine.BurstMode(',p)
                self.assertEqual(p.count('XaiverMachinistMedicine.ClaimCooldownRequest('),1)
                claim=p.index('XaiverMachinistMedicine.ClaimCooldownRequest(')
                send=p.index('manager->UseAction(ActionType.Item, id,',claim)
                guard=p.rindex('TrainingBlocksSubmission(row, label,',0,claim)
                self.assertLess(guard,claim);self.assertLess(claim,send)
                self.assertLess(p.rindex('GetActionStatus(ActionType.Item',0,claim),claim)
                self.assertIn('IsRecastTimerActive(ActionType.Item',p)
    def test_cooldown_mode_and_ui(self):
        h=(SRC/'XaiverMachinistMedicine.cs').read_text()
        self.assertIn('!CooldownMode(job,config)&&!window.Cooldown.CooldownAtActivation',h)
        self.assertIn('window.Cooldown.Activate(fresh,resuming,scope',h)
        for gate in ('IsLoggedIn','IsPvP','Transitioning','ViewingCutscene','IsTraining','IsTeachingProbe','ConditionFlag.InCombat','ConditionFlag.Unconscious','CurrentHp:>0','local.IsCasting','IsAutomaticEnabled','AvailableRows(job)','InventoryItemCount','IsRecastTimerActive(ActionType.Item,previous)','GetActionStatus(ActionType.Item,id','manager->ActionQueued','AnimationLock==0','WaitingForActionConfirmation','ObservedCombatElapsed','window.Cooldown.Claim(now,nativeItem)'):
            self.assertIn(gate,h)
        ui=(SRC/'SettingsWindow.cs').read_text()
        self.assertIn('XaiverMedicineTiming.CooldownReady=>"冷卻完成就使用"',ui)
        self.assertIn('configuration.SetMedicineTiming(previewJob,option);configuration.Save()',ui)
        self.assertIn('BeginDisabled(Plugin.Condition[ConditionFlag.InCombat])',ui)
        tank=(SRC/'PvE/TankAutoRotation.cs').read_text()
        self.assertIn('if(laterSlot!=0 && delirium.IsValid && teamBurstMode &&',tank)
        self.assertIn('if(teamSlot!=0 && teamBurstMode &&',tank)
        self.assertIn('XaiverMachinistMedicine.BurstMode(jobRow,teamConfig,medicineWindow)',tank)
        self.assertIn('AvailableRows(jobRow,timelineItem)',tank)
        self.assertIn('ClaimCooldownRequest(jobRow,medicineWindow,now,id,timelineItem)',tank)
        self.assertIn('if(timelineItem is uint explicitRow)',h)
        self.assertIn('BurstMode(job,config,window)&&explicitRow is >0 and <1_000_000',h)
        self.assertIn('nativeItem%1_000_000u==explicitRow',h)
if __name__=='__main__':unittest.main()
