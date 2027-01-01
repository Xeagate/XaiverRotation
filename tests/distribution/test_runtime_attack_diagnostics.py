from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'

class RuntimeAttackDiagnostics(unittest.TestCase):
    def test_frame_actual_senders_and_ownership_gates(self):
        plugin = (ROOT / 'Plugin.cs').read_text()
        scope = plugin.split('private void UpdateRuntime(long now)', 1)[1].split('private bool HasEffectivePositionalAreaRoute',1)[0]
        for token in ('FrameGate(reason);', 'FrameGate("循環模式未啟用', 'FrameGate("團滅重置', 'FrameGate("所有主要控制窗已關閉', 'FrameGate("已達離戰停止', 'FrameGate("原生已確認凝視窗口', 'FrameGate("時間軸提交異常', 'FrameGate(suppress ?'):
            self.assertIn(token, scope)
        self.assertLess(scope.index('FrameGate(suppress ?'), scope.index('autoRotation.Update(suppress);'))
        self.assertLess(scope.index('FrameGate("所有主要控制窗已關閉'), scope.index('autoRotation.Stop("所有 Xaiver 控制視窗都已關閉'))
        # The diagnostic output never reinterprets visibility as an offense grant.
        self.assertIn('statusWindow.IsOpen || controlWindow.IsOpen || floatingControl.IsOpen;', plugin)

    def test_controller_actual_stop_and_selected_target_execution(self):
        ctrl = (ROOT / 'PvE/CombatAutoRotation.cs').read_text()
        self.assertLess(ctrl.index('XaiverDecisionReason.RotationStopped'), ctrl.index('mode.Select(XaiverFloatingMode.Off);'))
        self.assertIn('ControllerGate("共用選敵後無有效攻擊目標', ctrl)
        self.assertLess(ctrl.index('ControllerGate("已確認有效目標'), ctrl.index('executor.Update(actor, target);'))
        diag = (ROOT / 'XaiverLiveDiagnostics.cs').read_text()
        self.assertIn('journal.ShouldRecord(state, now)', diag)
        self.assertIn('accepted ? XaiverDecisionReason.Accepted : XaiverDecisionReason.NativeRejected', diag)
        self.assertIn('XaiverDecisionReason.NativeNotReady, row, initialNativeStatus', diag)
        self.assertNotIn('GameObjectId', diag)
        for name in ('XaiverDecisionPanel.cs','XaiverQueuePanel.cs','StatusWindow.Diagnostics.cs'):
            self.assertIn('XaiverDecisionReason.RuntimeCheckpoint', (ROOT / name).read_text())

    def test_existing_action_guards_export_precise_typed_waits_without_new_sender(self):
        plugin = (ROOT / 'Plugin.cs').read_text()
        native = (ROOT / 'PvE/XaiverNativeHostileRange.cs').read_text()
        diag = (ROOT / 'XaiverLiveDiagnostics.cs').read_text()
        bmr = plugin.split('private static bool BmrMechanicBlocksSubmission',1)[1].split('private static bool OwnNativeStatusBlocksSubmission',1)[0]
        self.assertIn('if (detail == null) return false;', bmr)
        self.assertIn('XaiverDiagnosticReasonPolicy.FromBossMod(reason)',bmr)
        self.assertIn('XaiverLiveDiagnostics.SubmissionGate(diagnostic, effective)',bmr)
        self.assertNotIn('UseAction', bmr)
        for reason in ('EncounterTargetImmune', 'EncounterOwnStatusStop', 'NativeOwnStatusRestricted'):
            self.assertIn('XaiverDecisionReason.'+reason,plugin)
        original=native.split('internal static unsafe bool Allows(uint row, ulong target)',1)[1]
        self.assertEqual(original.count('ActionManager.GetActionInRangeOrLoS('),1)
        self.assertIn('return nativeRange == 0;',native)
        self.assertIn('XaiverDecisionReason.NativeRangeOrSightRejected, row, (uint)nativeRange',native)
        self.assertNotIn('->UseAction(',native)
        self.assertIn('ActionManager.CanUseActionOnTarget',native)
        self.assertIn('candidateSamples <= 0',diag)
        self.assertIn('XaiverDecisionReason.NativeConfirmationPending',diag)
        for name in ('XaiverDecisionPanel.cs','XaiverQueuePanel.cs','StatusWindow.Diagnostics.cs'):
            self.assertIn('XaiverLiveDiagnostics.ExtendedReasonLabel(reason)',(ROOT/name).read_text())
        for name in ('TankAutoRotation.cs','HealerAutoRotation.cs','CasterAutoRotation.cs','MachinistAutoRotation.cs','MeleeAutoRotation.cs'):
            self.assertIn('XaiverLiveDiagnostics.Readiness(', (ROOT/'PvE'/name).read_text())

    def test_target_relation_diagnostic_does_not_change_targeting(self):
        ctrl = (ROOT / 'PvE/CombatAutoRotation.cs').read_text()
        diag = (ROOT / 'XaiverLiveDiagnostics.cs').read_text()
        reader = (ROOT / 'PvE/XaiverNativeTargetRelationReader.cs').read_text()
        self.assertIn('XaiverLiveDiagnostics.ObserveTargetRelation(actor,visibleSelection,',ctrl)
        self.assertIn('canObserveTarget ? eligibleSelection : null,now);',ctrl)
        self.assertIn('nextRelationSample=now+300;',diag)
        self.assertIn('now-relationRecordedAt<5000',diag)
        self.assertIn('Relation(enemy.TargetObjectId)',reader)
        self.assertIn('Relation(enemy.CastTargetObjectId)',reader)
        self.assertNotIn('TargetManager',reader)
        self.assertNotIn('UseAction',reader)
        self.assertNotIn('GameObjectId',diag)
