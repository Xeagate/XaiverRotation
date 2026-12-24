from pathlib import Path
import unittest

root = Path(__file__).parents[2] / "src/DalamudPlugin"

class BmrLinkControlsTests(unittest.TestCase):
    def test_lead_controls_are_local_and_connected_to_real_candidate(self):
        ui = (root / "XaiverBossModAiWindow.cs").read_text()
        tank = (root / "PvE/XaiverTankDefenseWeave.cs").read_text()
        control = ui.split("private void DrawMitigationLeadControls()", 1)[1].split("private void DrawWindowsDirectory()", 1)[0]
        for name in ("BmrRaidwideLeadSeconds", "NativeSelfBusterLeadSeconds"):
            self.assertIn(name, control)
            self.assertIn(name, tank)
        self.assertIn("remaining <= busterLeadSeconds", tank)
        self.assertIn("remaining <= raidwideLeadSeconds", tank)
        self.assertIn("InWindow(bmrRaidwide, raidwideLeadSeconds)", tank)
        self.assertIn("ConditionFlag.InCombat", control)
        self.assertNotIn("Send(", control)
        self.assertNotIn("TryWritePanelField", control)
    def test_public_hint_summary_is_read_only_and_unknown_is_visible(self):
        panel = (root / "XaiverBossModEncounterPanel.cs").read_text()
        for endpoint in ("Movement.IsMoving","Hints.ForceCancelCastMechanic","Hints.ForceCancelCastMechanicAI",
                         "Hints.MaxCastTime","Hints.ForbiddenDirectionsCount","Hints.ShouldCleansePlayers"):
            self.assertIn(f'"BossMod.{endpoint}"', panel)
        self.assertIn("hintState = default", panel)
        self.assertIn("Call(activeModule) == true", panel)
        self.assertIn("未知／未支援", panel)
        self.assertNotIn("InvokeAction(", panel)
