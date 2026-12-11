import unittest
from pathlib import Path

class MachinistWildfireGcd(unittest.TestCase):
    def test_pending_wildfire_defers_full_metal_but_not_other_gcds(self):
        source = (Path(__file__).resolve().parents[2] /
                  "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        gate = source.split("var fullMetalNow =", 1)[1].split(";", 1)[0]
        for required in ("!waitForWildfireConfirmation", "!waitForNextWildfireBeforeFullMetal",
                         "!waitForPartyBeforeFullMetal", "XaiverMachinistLivePolicy.MayUseFullMetalInWindow("):
            self.assertIn(required, gate)
        self.assertIn("XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.BurstHeldByJob, FullMetalFieldRow", source)
        gcd = source.split("if (TryOpeningTool(manager, level, now))", 1)[1].split(
            "private unsafe bool TryOpeningTool", 1)[0]
        self.assertNotIn("fullMetalPending", gcd)
        self.assertIn("CanUseFullMetal(level, fullMetalNow", gcd)
        self.assertIn('TryUse(manager, "Split Shot", "Heated Split Shot", targetId)', gcd)
