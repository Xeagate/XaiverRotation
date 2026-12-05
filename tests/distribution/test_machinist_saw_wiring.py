from pathlib import Path
import unittest

class MachinistSawWiring(unittest.TestCase):
    def test_first_saw_uses_native_checks_and_does_not_skip_air_anchor(self):
        source = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        opener = source.split("private unsafe bool TryOpeningTool", 1)[1].split("private unsafe bool TryBatteryToolBeforeQueen", 1)[0]
        self.assertLess(opener.index("ShouldTryPriorityOpeningSaw"), opener.index("openerStep switch"))
        self.assertLess(opener.index("TrySawTool(manager, level, XaiverMachinistSawForm.ChainSaw)"), opener.index("openingSawUsed = true;"))
        self.assertIn("AdvanceOpener(openerStep, accepted, openingSawUsed)", opener)
        self.assertIn("prioritizeOpeningSaw || preferQuickSaw", source)


    def test_explicit_native_chain_and_proc(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("private const uint ChainSawRow = 25788;", text)
        self.assertIn("private const uint ExcavatorRow = 36981;", text)
        self.assertIn("private const uint ExcavatorReadyStatus = 3865;", text)
        self.assertIn("ReadOwnStatus(player, player.EntityId, ExcavatorReadyStatus)", text)
        self.assertIn("!Plugin.AllowsSkill(ChainSawRow, row)", text)
        self.assertIn("GetActionStatus(ActionType.Action, row, targetId) != 0", text)
        self.assertNotIn('TryUse(manager, "Chain Saw", "Excavator"', text)
