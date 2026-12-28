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
