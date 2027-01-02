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


    def test_saw_uses_same_ordinary_gcd_readiness_as_other_tools(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        saw = text.split("private unsafe bool TrySawTool", 1)[1].split("private unsafe bool IsSawReadyForNextGcd", 1)[0]
        self.assertIn("ReadSawForm(manager, level) != wanted", saw)
        self.assertIn("(!XaiverTeachingForecast.Ready(manager, row, targetId) &&", saw)
        self.assertIn("manager->GetActionStatus(ActionType.Action, row, targetId) != 0)", saw)
        self.assertLess(saw.index("!Plugin.AllowsSkill(ChainSawRow, row)"), saw.index("XaiverTeachingForecast.Ready("))
        self.assertLess(saw.index("XaiverTeachingForecast.Ready("), saw.index("!SubmitAction("))
        ready = text.split("private unsafe uint GetReadyAction", 1)[1].split("private uint SkillRow", 1)[0]
        self.assertIn("XaiverTeachingForecast.Ready(manager, action, target)", ready)
        self.assertIn("XaiverNativeHostileRange.OrdinaryGcdAllows(action,target)", ready)
        submit = text.split("private unsafe bool SubmitAction", 1)[1].split("private unsafe uint GetReadyAction", 1)[0]
        self.assertIn("XaiverOrdinaryGcdQueue.TrySubmit(manager, action, target)", submit)
        self.assertIn("manager->UseAction(ActionType.Action, action, target)", submit)

    def test_committed_gcd_reservation_and_battery_deadlock_require_exact_positive_proof(self):
        source = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        reservation = source.split("if (ordinaryEarly && XaiverMachinistLivePolicy.ReserveCommittedGcdForNativeReady",1)[1].split("if (!ordinaryEarly)",1)[0]
        for gate in ("ReadSawForm(manager, level) == XaiverMachinistSawForm.Excavator",
                     "ExcavatorSurvivesToGcd", "IsSawReadyForNextGcd(manager, level, XaiverMachinistSawForm.Excavator, 0)",
                     "fullMetalSeconds > nextGcd", "CanUseFullMetal", "IsToolReady"):
            self.assertIn(gate,reservation)
        self.assertIn("return;",reservation)
        self.assertNotIn("UseAction(",reservation)
        submit = source.split("private unsafe bool SubmitAction",1)[1].split("private unsafe uint GetReadyAction",1)[0]
        for gate in ("WouldOverflowBattery(observedGauge.Battery", "pendingQueenReceipt.AcceptedAt", "now < queenPendingUntil",
                     "observedGauge.IsRobotActive", "SkillRow(\"Rook Autoturret\") == RookRow", "EffectiveSkill",
                     "ShouldBlockBatteryProducer(observedGauge.Battery", "robotUnavailable,robotPending",
                     "XaiverOrdinaryGcdQueue.TrySubmit"):
            self.assertIn(gate,submit)
        self.assertIn("!Plugin.AllowsSkill(action)",submit)

    def test_explicit_native_chain_and_proc(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("private const uint ChainSawRow = 25788;", text)
        self.assertIn("private const uint ExcavatorRow = 36981;", text)
        self.assertIn("private const uint ExcavatorReadyStatus = 3865;", text)
        self.assertIn("ReadOwnStatus(player, player.EntityId, ExcavatorReadyStatus)", text)
        self.assertIn("!Plugin.AllowsSkill(ChainSawRow, row)", text)
        self.assertIn('(!XaiverTeachingForecast.Ready(manager, row, targetId) &&', text)
        self.assertNotIn('TryUse(manager, "Chain Saw", "Excavator"', text)

def test_mch_battery_gate_blocks_native_submission_and_preserves_existing_fallbacks(self):
        source = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        submit = source.split("private unsafe bool SubmitAction", 1)[1].split("private unsafe uint GetReadyAction", 1)[0]
        self.assertIn("WouldOverflowBattery(observedGauge.Battery,", submit)
        self.assertIn("action, manager->Combo.Timer, manager->Combo.Action))", submit)
        guard = submit.split("WouldOverflowBattery", 1)[1].split("UseAction(", 1)[0]
        self.assertIn("return false;", guard)
        self.assertIn("queenPendingUntil", submit)
        self.assertEqual(source.count("UseAction(ActionType.Action"), 1)
        self.assertIn("return action != 0 && SubmitAction(manager, action,", source)
        damage = source.split("private unsafe bool TryDamageTool", 1)[1].split("private unsafe XaiverMachinistSawForm", 1)[0]
        self.assertLess(damage.index('TryUse(manager, "Hot Shot", "Air Anchor"'),
                        damage.index('TryUse(manager, "Drill", "Drill"'))
        filler = source.split("var filler = XaiverMachinistFiller.Next", 1)[1].split("private unsafe bool TryHeatBridge", 1)[0]
        self.assertIn("if (!XaiverMachinistFiller.CanRestartAfterRejection", filler)
