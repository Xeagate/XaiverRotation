import pathlib
import unittest
ROOT = pathlib.Path(__file__).resolve().parents[2]
class DrkUnmendRejectionFallback(unittest.TestCase):
    def src(self,name): return (ROOT/name).read_text(encoding='utf-8')
    def test_actual_gcd_tail_preserves_original_sender(self):
        tank=self.src('src/DalamudPlugin/PvE/TankAutoRotation.cs')
        tail=tank.split('var plan = XaiverTankRotation.Evaluate',1)[1].split('private static bool HasTankStance',1)[0]
        self.assertIn('if (TryDrkRangedFallback()) return;',tail)
        self.assertIn('else if (!Submit(m, action, queueReference: earlyGcd ? gcdReference : 0, queueVisibleTarget: visibleAtEntry))',tail)
        self.assertIn('if (TryDrkRangedFallback(action)) return;',tail)
        self.assertIn('rejected.Id,rejected.Target,protectedSequence,rejectedActions,checkedAt',tail)
        self.assertIn('Submit(m,new(XaiverDrkUnmendFallback.Row,singleTarget,"Unmend"))',tail)
        self.assertIn("OrdinaryAreaFiller(rejected.Id,rejected.Target)",tail)
        self.assertIn("!XaiverOffensiveAoeGuard.SubmissionAllowed(rejected.Id,rejected.Target)",tail)
        self.assertIn("checkedAt,freshAreaLoss",tail)
        self.assertIn('job != XaiverTankJob.DarkKnight || target is null || !gcd',tail)
        self.assertIn('Plugin.TrainingBlocksSubmission(action.Id, action.Name, action.Target)',tank)
        self.assertIn('rejectedActions.Record(action.Id, action.Target, Environment.TickCount64)',tank)
        self.assertLess(tank.index('if (mitigationOnly) return;'),tank.index('TryDrkRangedFallback('))
    def test_native_guard_not_a_new_sender_or_targeter(self):
        guard=self.src('src/DalamudPlugin/PvE/XaiverDrkUnmendFallback.cs')
        for term in ['MayUseUnmend','NativeStarterRangeVeto(manager,actor,observed)','data.Range!=-1','protectedSequence || !receipt.IsBlocked(priorRow,priorTarget,now)','IsConfirmedNativeVeto(previousRange)',
                     'Plugin.WaitingForActionConfirmation(manager,now)','manager->ActionQueued','manager->AnimationLock != 0',
                     'Plugin.TargetManager.Target?.GameObjectId ?? 0','XaiverPveTarget.CanDamage(observed)',
                     'target.StatusFlags & StatusFlags.InCombat','!Engaged(actor,observed,visibleAtEntry)','observed.CurrentHp >= observed.MaxHp','target.GameObjectId != visibleAtEntry','observed.TargetObjectId','data.ActionCategory.RowId==2','data.Range==20',
                     'Plugin.AllowsSkill(Row)','XaiverNativeHostileRange.Allows(Row,observed.GameObjectId)',
                     'manager->GetActionStatus(ActionType.Action,Row,observed.GameObjectId)']:
            self.assertIn(term,guard)
        self.assertNotIn('UseAction(',guard)
        self.assertNotIn('TargetManager.Target =',guard)
