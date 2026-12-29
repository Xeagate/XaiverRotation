from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]/'src'
class SaltedEarthWiring(unittest.TestCase):
    def test_exact_scope_keeps_other_actions_and_timeline_aoe_unchanged(self):
        tank=(ROOT/'DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
        guard=(ROOT/'DalamudPlugin/PvE/XaiverOffensiveAoeGuard.cs').read_text()
        policy=(ROOT/'RotationEngine/XaiverOffensiveAoePolicy.cs').read_text()
        timeline=(ROOT/'DalamudPlugin/XaiverTimelineExecutor.cs').read_text()
        self.assertIn('job == XaiverTankJob.DarkKnight',tank)
        self.assertIn('XaiverOffensiveAoeGuard.Begin(actor, target, darkKnightRotation: true)',tank)
        self.assertIn('darkKnightRotation && actor.ClassJob.RowId == 32',guard)
        self.assertIn('darkKnightRotation && row == SaltedEarth',policy)
        self.assertIn('near && !saltReady && (saltSettled || Plugin.IsTeachingProbe || Plugin.IsTraining) ? Ready("Salted Earth", Self)',tank)
        self.assertNotIn('darkKnightRotation: true',timeline)

        self.assertIn('action.Id == XaiverDrkSaltStability.Action',tank)
        self.assertIn('saltStability.Observe(Plugin.ObjectTable.LocalPlayer, saltTarget, Environment.TickCount64)',tank)
        self.assertIn('XaiverDrkSaltStability.IsPlacement(step.Row, manager->GetAdjustedActionId(step.Row))',timeline)
        self.assertIn('XaiverDrkSaltStability.IsPlacement(id, manager->GetAdjustedActionId(id))',timeline)
        self.assertIn('saltReady && actor.Level >= 86 ? Ready("Salt and Darkness", Self)',tank)
