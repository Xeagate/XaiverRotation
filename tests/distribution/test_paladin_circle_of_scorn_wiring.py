from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class PaladinCircleOfScornWiring(unittest.TestCase):
    def test_circle_exception_is_only_in_paladin_tank_adapter(self):
        tank = (PLUGIN / "PvE/TankAutoRotation.cs").read_text()
        guard = (PLUGIN / "PvE/XaiverOffensiveAoeGuard.cs").read_text()
        timeline = (PLUGIN / "XaiverTimelineExecutor.cs").read_text()
        self.assertIn('job == XaiverTankJob.Paladin', tank)
        self.assertIn('XaiverOffensiveAoeGuard.Begin(actor, target, paladinRotation: true)', tank)
        self.assertIn('near && actor.Level >= 50 ? Ready("Circle of Scorn", Self)', tank)
        self.assertIn('bool paladinRotation = false', guard)
        self.assertIn('paladinRotation && actor.ClassJob.RowId == 19', guard)
        self.assertIn('frame.Allows(row, frame.Target)', guard)
        self.assertIn('SubmissionAllowed(uint row, ulong target)', guard)
        self.assertIn('XaiverOffensiveAoeGuard.Begin(player, enemy)', timeline)
        self.assertNotIn('paladinRotation: true', timeline)
