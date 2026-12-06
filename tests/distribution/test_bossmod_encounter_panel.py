import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModEncounterPanelTests(unittest.TestCase):
    def test_mechanics_has_its_own_tab_and_reads_only_public_endpoints(self):
        window = (SRC / "XaiverBossModAiWindow.cs").read_text()
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        self.assertIn('ImGui.BeginTabItem("副本機制")', window)
        self.assertIn("encounterPanel.Draw(bossMod.Installed)", window)
        self.assertIn("BossMod.Timeline.{key}", panel)
        for endpoint in ("NextRaidwideIn", "NextTankbusterIn", "NextKnockbackIn", "NextDowntimeIn",
                         "NextDowntimeEndIn", "NextVulnerableIn", "NextVulnerableEndIn"):
            self.assertIn(endpoint, panel)
        for prohibited in ("InvokeAction", "ProcessCommand", "UseAction", "SetTarget", "TimelinePlayback."):
            self.assertNotIn(prohibited, panel)

    def test_native_cast_works_without_the_optional_provider(self):
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        self.assertLess(panel.index("XaiverEncounterTiming.ReadTargetCast"),
                        panel.index("if (!providerInstalled"))
        self.assertIn("if (territory != currentTerritory)", panel)
        self.assertIn("ReadCountdown(seconds, observedAt, now)", panel)
