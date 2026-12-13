import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class EncounterListsTests(unittest.TestCase):
    def test_independent_of_bmr_and_no_automatic_action_path(self):
        ui = (SRC / "XaiverBossModAiWindow.cs").read_text()
        segment = ui.split('ImGui.BeginTabItem("副本機制"', 1)[1].split('finally { ImGui.EndTabItem(); }', 1)[0]
        self.assertIn("encounterPanel.Draw(bossMod.Installed);", segment)
        self.assertIn("encounterLists.Draw();", segment)
        self.assertNotIn("if (!bossMod.Installed)", segment)
        panel = (SRC / "XaiverEncounterListsPanel.cs").read_text()
        for expected in ('Tab("狀態", 0)', 'Tab("敵方技能", 4)', "ImGui.GetClipboardText()",
                         "ImGui.SetClipboardText(", "configuration.Save()", "XaiverEncounterLists.Merge(",
                         "player.StatusList", "enemy.CastActionId", "XaiverPveTarget.IsAttackable(enemy)",
                         "row.CanDispel", "!row.IsPvP", "!row.IsPlayerAction", "row.Cast100ms > 0"):
            self.assertIn(expected, panel)
        self.assertLess(panel.index('ImGui.Button("貼上合併")'), panel.index("ImGui.GetClipboardText()"))
        for block in ("ProcessCommand", "UseAction", "InvokeAction", "TimelinePlayback", "TargetManager.Target =",
                      "SetTarget", "File.", "HttpClient", "IpcSubscriber", "ActionManager"):
            self.assertNotIn(block, panel)
        for path in (SRC / "PvE").glob("*.cs"):
            self.assertNotIn("EncounterWatchLists", path.read_text(), path.name)
