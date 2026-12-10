from pathlib import Path
import unittest


class MachinistCountdownRouting(unittest.TestCase):
    def test_only_owned_countdown_is_reserved(self):
        root = Path(__file__).parents[2] / "src/DalamudPlugin"
        rotation = (root / "PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")
        timeline = (root / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        path = rotation.split("if (alive && armed.Job == 31 && !Plugin.IsTraining)", 1)[1]
        gate = path.index("if (timelineOwnsActions || Plugin.TimelineExecutor.ReservesCountdownReassemble)")
        send = path.index("else if (TryMachinistCountdownReassemble(actor, now, countdown))")
        self.assertLess(gate, send)
        self.assertIn("step.At < 0 && step.Self", timeline)
        self.assertIn("step.Row == 2876", timeline)

    def test_machinist_readout_shares_only_confirmed_native_countdown_and_actual_self(self):
        root = Path(__file__).parents[2] / "src/DalamudPlugin"
        rotation = (root / "PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")
        timeline = (root / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        self.assertIn("ReadMachinistCountdown(out var nativeSource)", rotation)
        self.assertIn("agent->PrevTimeRemaining", timeline)
        self.assertIn("SubmitCountdownReassemble(manager, self)", rotation)
        self.assertIn("var self = actor.GameObjectId;", rotation)
        self.assertIn("player.ClassJob.RowId == 31 && HasOwnStatus(player, 851)", timeline)
