from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
P=ROOT/'src/DalamudPlugin'
class TeachingPendingAndSixty(unittest.TestCase):
    def test_shared_control_right_of_teaching(self):
        status=(P/'StatusWindow.cs').read_text()
        self.assertIn('DrawJobTab("教學模式", DrawTeachingSettings);\n            DrawJobTab("GCD 提前送技", () => DrawGcdQueueSettings?.Invoke());',status)
        self.assertIn('statusWindow.DrawGcdQueueSettings = settingsWindow.DrawGcdQueueSettings;', (P/'Plugin.cs').read_text())
        self.assertIn('configuration.GcdQueueAheadSeconds = ahead', (P/'SettingsWindow.cs').read_text())
    def test_pending_only_controls_draw_and_reset(self):
        host=(P/'Plugin.cs').read_text()
        trace=host.split('internal static XaiverActionTrace Trace',1)[1].split('internal static XaiverTrainingHint TrainingHint',1)[0]
        self.assertIn('CaptureTeachingAccepted(entry)',trace)
        draw=host.split('private void DrawTeachingHotbars()',1)[1].split('private void SetTrainingMode',1)[0]
        for token in ('native->ActionQueued','native->QueuedActionType == ActionType.Action','player.CastActionType == (byte)ActionType.Action',
                      'native->LastUsedActionSequence','native->LastHandledActionSequence','TeachingPending.Resolve','TeachingPending.Clear'):
            self.assertIn(token,draw)
        self.assertLess(draw.index('TeachingPending.Resolve'),draw.index('XaiverTeachingHotbars.Draw'))
        self.assertNotIn('UseAction(',draw)
        self.assertIn('native->GetAdjustedActionId(queued)',draw)
        self.assertIn('XaiverHotbarTeachingPolicy.ChooseRecommendation(controllerOwns, authoritative, candidate)',draw)
        preview=host.split('private void UpdateTeachingPreview',1)[1].split('private static unsafe bool CanShowDragoonTeachingPreview',1)[0]
        self.assertIn('Configuration.TeachingHotbarEnabled && !controllerOwns',preview)
        self.assertIn('teachingPreview.Reset()',preview)
        self.assertIn('TeachingPending.Clear()',host.split('internal static void ClearActionHints()',1)[1].split('internal static bool ShowsSkillPressFeedback')[0])
    def test_sixty_final_gate_and_independent_120(self):
        host=(P/'Plugin.cs').read_text()
        gate=host.split('internal static bool AllowsSkill(',1)[1].split('internal static bool RotationEnabledFor',1)[0]
        for token in ('SixtyBurstEnabled(job)',
                      'allowed && automaticBurst && XaiverTankBurstPreparation.HoldsSixtySecondAction',
                      'XaiverJobCombatOptions.HoldsBurst(job, CombatOptionsFor(job)'):
            self.assertIn(token,gate)
        self.assertIn('!MeleeQuickOptions(job).Has(XaiverMeleeQuickOption.No60) : TankAlign60For(job)',host)
        for name in ['TankAutoRotation','MeleeAutoRotation']:
            src=(P/'PvE'/f'{name}.cs').read_text()
            submit=src.split('private unsafe bool Submit(',1)[1]
            self.assertLess(submit.index('Plugin.AllowsSkill(action.Id)'),submit.index('UseAction('))

if __name__ == "__main__":
    unittest.main()
