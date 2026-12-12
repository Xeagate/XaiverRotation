from pathlib import Path
import unittest


class DmuStayDispatch(unittest.TestCase):
    root = Path(__file__).resolve().parents[2]

    def text(self, filename):
        return (self.root / filename).read_text(encoding="utf-8")

    def test_observation_is_before_all_automatic_senders(self):
        plugin = self.text("src/DalamudPlugin/Plugin.cs")
        playback = self.text("src/RotationEngine/XaiverTimelinePlayback.cs")
        observation = self.text("src/DalamudPlugin/XaiverTimelineObservation.cs")
        framework = plugin.split("private void OnFrameworkUpdate", 1)[1].split("private void UpdateRuntime", 1)[0]
        self.assertLess(framework.index("!TimelinePlayback.DmuStaySuppressesXaiver"),
                        framework.index("reaperPreparation.TryPrepare"))
        flow = plugin.split("private void UpdateRuntime", 1)[1]
        hold = flow.index("if (TimelinePlayback.DmuStaySuppressesXaiver) return;")
        for sender in ("TimelineExecutor.ObserveWipeRetry(", "TimelineExecutor.Tick(",
                       "TimelineExecutor.TryLiveSkill(", "autoRotation.Update("):
            self.assertLess(hold, flow.index(sender))
        movement = plugin.split("private void UpdateBossModPosition", 1)[1]
        self.assertLess(movement.index("bossModPosition.Offer(null"), movement.index("EnsureAutoMovement("))
        self.assertIn("playback.UpdateDmuStaySuppression(context, now)", observation)
        self.assertNotIn("ObserveDmuOrderedEvent(", plugin)
        self.assertNotIn("ObserveDmuOrderedEvent(", observation)
        self.assertIn("receipt.VerifiedResolvedSerial == dmuStaySerial", playback)


if __name__ == "__main__":
    unittest.main()
