import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/"src/DalamudPlugin"
class TimedMedicineWiring(unittest.TestCase):
    def test_all_supported_adapters(self):
        for job in ("Tank","Caster","Healer","Melee","Ranged","Machinist"):
            with self.subTest(job=job):
                p=(SRC/"PvE"/f"{job}AutoRotation.cs").read_text()
                self.assertIn("XaiverMachinistMedicine.ActivateTimed(medicineWindow,activation,",p)
                self.assertIn("XaiverMachinistMedicine.TimedDue(",p)
                self.assertIn("XaiverMachinistMedicine.BurstMode(",p)
                self.assertIn("IsRecastTimerActive(ActionType.Item",p)
                self.assertIn("GetActionStatus(ActionType.Item",p)
                self.assertIn("AvailableRows(",p)
                self.assertRegex(p,r"TrainingBlocksSubmission\(row, label, (?:target|actor), itemProposal: true\)")
    def test_critical_safety(self):
        tank=(SRC/"PvE/TankAutoRotation.cs").read_text()
        timed=tank.split("// User elapsed-time mode",1)[1].split("var previous =",1)[0]
        for gate in ("near && weave && !continuationPending","!Plugin.IsTraining","ConditionFlag.InCombat","MayUseBurstMedicine","TryObservedMedicine","Timed.Accepted"):
            self.assertIn(gate,timed)
        healer=(SRC/"PvE/HealerAutoRotation.cs").read_text()
        self.assertIn("var prepare = safety && (XaiverMachinistMedicine.TimedDue(",healer)
        melee=(SRC/"PvE/MeleeAutoRotation.cs").read_text()
        self.assertIn("near && !medicineTransformed",melee)
        mch=(SRC/"PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("!preparingFullMetal&&!waitingForBarrel&&!preserveForBurst",mch)
        ranged=(SRC/"PvE/RangedAutoRotation.cs").read_text()
        self.assertIn("(job != 38 || !Plugin.JobGauges.Get<DNCGauge>().IsDancing)",ranged)
    def test_native_pull_and_ui(self):
        source=(SRC/"XaiverMachinistMedicine.cs").read_text()
        for guard in ("activation.ObservedPull&&!activation.Resuming","activation.Resuming","ObservedCombatElapsed","TimedItem(job,config)","IsAutomaticEnabled"):
            self.assertIn(guard,source)
        plugin=(SRC/"Plugin.cs").read_text()
        self.assertIn("if (!itemProposal && skillConfiguration?.TeachingHotbarEnabled == true)",plugin)
        self.assertIn("if (!itemProposal && (!positionProbe",plugin)
        self.assertIn("if (entry.IsItem || Transitioning",plugin)
        ui=(SRC/"SettingsWindow.cs").read_text()
        self.assertIn("自訂戰鬥時間",ui)
        self.assertIn("依實際爆發",ui)
        self.assertIn("第三次（-1 停用）",ui)
        self.assertIn("時點後四秒內",ui)
        self.assertIn("BeginDisabled(Plugin.Condition",ui)
if __name__=="__main__":unittest.main()
