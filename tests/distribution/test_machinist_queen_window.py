from pathlib import Path
import unittest


class MachinistQueenWindow(unittest.TestCase):
    def test_adapter_uses_live_gauges_and_separate_opener_and_repeating_lanes(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("ShouldDeployQueen(window, gauge.Battery,", text)
        self.assertIn("XaiverMachinistLivePolicy.IsOpeningQueen(gauge.Battery, opening", text)
        self.assertIn('ResolveAction(manager, "Rook Autoturret", "Automaton Queen", expected)', text)
        self.assertIn("GetActionStatus(ActionType.Action, row, NoExplicitTarget)", text)
        self.assertIn("ShouldReserveHypercharge(wildfire, gauge.Heat, freeHeatSeconds, nextHeat)", text)
        self.assertIn("MayUseFullMetalInWindow(", text)
        self.assertIn("XaiverBatteryPlanner.ForecastHorizon(refillInputs, elapsedCombat)", text)
        self.assertIn("XaiverBatteryPlanner.ForecastRefill(refillInputs)", text)
        self.assertIn("XaiverBatteryPlanner.ShouldDeferHypercharge(refillInputs)", text)

    def test_queen_precedes_short_charge_only_inside_the_same_legal_budget(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        start = text.index("var legalWeave = XaiverWeaveBudget.CanWeave")
        gate = text.index("QueenOwnsInitialWeave(legalWeave, openQueen,", start)
        queen = text.index("if ((queenFirst &&", gate)
        self.assertIn("TryDeployRobot(", text[queen:text.index("TryWeave(", queen)])
        charge = text.index("TryBestDamageCharge(", queen)
        used = text.index("weavesUsed++;", charge)
        self.assertLess(queen, charge)
        self.assertLess(charge, used)
        self.assertIn("!postponedBatteryTool", text)
        self.assertIn("先用不加電的技能", text)

    def test_opener_keeps_native_confirmation_in_the_live_path(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        slots = text.index("var legalWeave = XaiverWeaveBudget.CanWeave")
        self.assertLess(text.index("QueenOwnsInitialWeave(legalWeave, openQueen,", slots),
                        text.index("TryWeave(", slots))
        gcd = text.index("if (TryOpeningTool(manager, level, now))")
        full_metal = text.index("CanUseFullMetal(level, fullMetalNow", gcd)
        self.assertIn("var fullMetalNow = fullMetalReady && !reassembled && !waitForWildfireConfirmation", text)
        self.assertNotIn("if (fullMetalPending && !reassembled)", text[gcd:full_metal])
        self.assertGreater(text.index('TryUse(manager, "Split Shot", "Heated Split Shot", targetId)', full_metal), full_metal)
        self.assertIn("WaitForOpenerExcavator(openerStep", text)
        self.assertIn("ReadWeaponToolRecast(manager, ChainSawRow)", text)
        self.assertNotIn("shortCycle = gauge.IsOverheated ||", text)

    def test_nine_second_tool_guard_covers_all_automatic_hypercharge_paths(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("tools.Drill, tools.AirAnchor, tools.ChainSaw", text)
        self.assertIn("var canHypercharge = (!delayHyperchargeForTools || yieldOrdinaryToolsForSecond) &&", text)
        self.assertIn("var yieldOrdinaryToolsForSecond = firstRepeatSecond || recurringPairSlot", text)
        self.assertIn("doubleBurst.CanYieldOrdinaryToolsForObservedSecond(now, partyBuffSeconds, remaining, firstRepeatHardTool)", text)
        self.assertIn("(!delayHyperchargeForBattery || recurringPairSlot)", text)
        self.assertIn("doubleBurst.CanFitFullSequence(now, remaining)", text)
        self.assertIn("var canOpenWildfire = !delayHyperchargeForTools", text)
        self.assertIn("gauge.IsOverheated, remaining, canWildfire, canHypercharge,", text)
        self.assertIn("if (canHypercharge && TryStartHypercharge(manager, now))", text)

    def test_opening_and_forecast_share_enabled_overheat_shot_checks(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        rows = (Path(__file__).parents[2] / "src/RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistActionRows.cs").read_text()
        self.assertIn('[2864] = "Rook Autoturret"', rows)
        self.assertIn('[16501] = "Automaton Queen"', rows)
        self.assertIn("action.ClassJobCategory.RowId != XaiverMachinistActionRows.PlayerCategory", text)
        self.assertIn("hasOverheatShot && (!fullMetalReady || yieldFullMetalForSecond)", text)
        self.assertIn('hasOverheatShot ? ReadEnabledRecast(manager, "Hypercharge")', text)
        self.assertIn("IsDamageToolReadyForNextGcd(manager, level, remaining)", text)

    def test_saw_priority_and_double_confirmation_share_the_live_dispatch(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        tool = text.split("private unsafe bool TryDamageTool", 1)[1].split("private unsafe XaiverMachinistSawForm", 1)[0]
        self.assertLess(tool.index("XaiverMachinistSawForm.ChainSaw"), tool.index('"Air Anchor"'))
        self.assertLess(tool.index('"Air Anchor"'), tool.index('"Drill"'))
        weave = text.split("private unsafe bool TryWeave(", 1)[1]
        self.assertLess(weave.index("avoidOvercapOnly: true"), weave.index("XaiverMachinistLivePolicy.SelectBurstWeave"))
        self.assertIn("doubleBurst.PreferSecond(now, remaining, canHypercharge) || canHypercharge && firstRepeatSecond", text)
        self.assertIn("doubleBurst.Observe(now, wildfireRemaining, repeatingBurst, gauge.IsOverheated, countCarryIn: repeatingBurst)", text)

    def test_both_live_queen_paths_observe_shared_burst_hold(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        self.assertIn("!holdQueenForRaidBuff &&", text.split("private bool IsLiveQueenPriority", 1)[1])
        deploy = text.split("private unsafe bool TryDeployRobot", 1)[1]
        self.assertLess(deploy.index("if (holdQueenForRaidBuff)"), deploy.index("ShouldDeployQueen"))

    def test_first_transition_queen_gates_both_priority_and_quick_resource_dump(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        priority = text.split("private bool IsLiveQueenPriority", 1)[1].split("private unsafe bool TryDeployRobot", 1)[0]
        deploy = text.split("private unsafe bool TryDeployRobot", 1)[1]
        self.assertIn("CanDeployForQueenSchedule(window, battery) &&", priority)
        self.assertLess(deploy.index("if (!transitionRefill.HasValue && !CanDeployForQueenSchedule(window, gauge.Battery))"),
                        deploy.index("CanDumpResources"))
        self.assertIn("queenSchedule.ConfirmQueenSpend(robotWindow.Phase, opening60);", text)
        self.assertIn("priorQueenBattery == 60", text)
        self.assertIn("queenOpening60PendingUntil", text)
        self.assertIn("XaiverBatteryPlanner.CanRefillAfterFirstTransitionCombo(", text)
        self.assertIn("queenSchedule = default;", text)
        self.assertIn("queenSchedule.ObserveWildfire(now, wildfireRecast", text)

    def test_transition_rescue_only_enters_initial_weave_and_preserves_native_gates(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        gate = text.split("int? transitionRefill = null;", 1)[1].split("transitionRefill = XaiverBatteryPlanner.", 1)[0]
        for requirement in ("legalWeave && !shortCycle", "useObservedQueenSchedule && imminentQueenOvercap",
                            "!reserveReadyWildfire", "!holdQueenForRaidBuff", "!CanDeployForQueenSchedule(",
                            "wildfire.Phase == XaiverBurstPhase.Building", "partyBuffSeconds <= 0",
                            "!gauge.IsRobotActive", "now >= queenPendingUntil", "now >= justSpentQueenUntil",
                            "!gauge.IsOverheated", "!reassembled", "!fullMetalReady", "now >= hyperchargePendingUntil",
                            "target.IsTargetable && target.CurrentHp > 0", "Plugin.Condition[ConditionFlag.InCombat]",
                            "Plugin.AllowsSkill(RookRow, QueenRow)"):
            self.assertIn(requirement, gate)
        self.assertEqual(text.count(", transitionRefill)"), 1)
        self.assertIn("fullMetalNow, transitionRefill)", text.split("if ((queenFirst &&", 1)[1].split("TryWeave(", 1)[0])
        deploy = text.split("private unsafe bool TryDeployRobot", 1)[1].split("return true;", 1)[0]
        guards = ["if (holdQueenForRaidBuff)", "if (gauge.IsRobotActive || now < queenPendingUntil)",
                  "if (!transitionRefill.HasValue && !CanDeployForQueenSchedule", "var priority",
                  "ResolveAction(", "Plugin.AllowsSkill(RookRow, QueenRow)", "manager->GetActionStatus(",
                  "if (nativeStatus != 0)", "if (!SubmitAction(", "queenPendingUntil = now +"]
        positions = [deploy.index(s) for s in guards]
        self.assertEqual(positions, sorted(positions))
        self.assertNotIn("ConfirmQueenSpend", deploy)

    def test_recurring_wildfire_keeps_its_reserved_legal_weave(self):
        text = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        policy = (Path(__file__).parents[2] / "src/RotationEngine/Jobs/PhysicalRanged/MCH/XaiverMachinistLivePolicy.cs").read_text()
        gate = text.split("var queenFirst =", 1)[1].split(";", 1)[0]
        self.assertIn("QueenOwnsInitialWeave(legalWeave, openQueen,", gate)
        self.assertIn("IsLiveQueenPriority(robotWindow, gauge.Battery, opening), reserveReadyWildfire)", gate)
        self.assertIn("legalWeave && (openerQueen || livePriority && !readyWildfireReserved)",
                      policy.split("public static bool QueenOwnsInitialWeave", 1)[1].split(";", 1)[0])
        self.assertIn("TraceQueenHold(level, gauge.Battery, XaiverDecisionReason.NativeNotReady", text)
        weave = text.split("private unsafe bool TryWeave(", 1)[1]
        self.assertLess(weave.index("if (recurringWindow && decision == XaiverMachinistBurstDecision.ApplyWildfire)"),
                        weave.index("if (!shortCycle && weavesUsed == 0"))
        self.assertIn('GetReadyAction(manager, "Wildfire", "Wildfire", targetId, false)', weave)

    def test_anchor90_native_probe_is_bounded_and_read_only(self):
        src = (Path(__file__).parents[2] / "src/DalamudPlugin/PvE/MachinistAutoRotation.cs").read_text()
        scope = src.split("var anchorRisk =", 1)[1].split(";", 1)[0]
        for guard in ("!Plugin.IsTraining", "gauge.Battery == 90", "!gauge.IsRobotActive",
                      "anchorCd <= nextGcd + gcdSeconds", "ConditionFlag.InCombat"):
            self.assertIn(guard, scope)
        self.assertIn("legalWeave && now >= nextAnchorWeaveSample && anchorRisk", src)
        self.assertIn("now >= nextAnchorGcdSample && anchorRisk", src)
        for lane in ("Gcd", "Weave"):
            self.assertEqual(src.count(f"nextAnchor{lane}Sample = now + 1000;"), 1)
        probe = src.split("private unsafe void TraceAnchorWindow(", 1)[1].split("private readonly record struct BatteryTools", 1)[0]
        for field in ("GetActionStatus", "tools.DrillCharges", "manager->Combo.Timer", "CanCleanShot",
                      "manager->AnimationLock", "doubleBurst.Confirmed", "wildfire.SecondsToWindow"):
            self.assertIn(field, probe)
        for command in ("SubmitAction(", "TryUse(", "TryDeployRobot(", "->UseAction(", "GameObjectId", "player.Name"):
            self.assertNotIn(command, probe)
