using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverBatteryPlannerTests
{
    internal static void Run()
    {
        var odd = XaiverBurstWindow.Forecast(62, 0);
        var active = XaiverBurstWindow.Forecast(118, 8);
        var safe = XaiverBatteryPlanner.Forecast(new(62, 2.5f, 0, 0, 0, 0, true, 0, true, 0, 90, 20));
        var unsafeShort = XaiverBatteryPlanner.Forecast(new(28, 2.5f, 0, 26, 25, 0, true, 0, false, 0, 100, 20));
        var unknown = XaiverBatteryPlanner.Forecast(new(null, 2.5f, 0, null, null, null, false, 0, false, 0, 100, 20));
        if (!safe.CanRebuild || safe.FirstOverflow != 10 ||
            !XaiverBatteryPlanner.IsOddMinuteQueen(odd, 90, safe) ||
            !XaiverBatteryPlanner.IsOddMinuteQueen(odd, 80, safe) ||
            XaiverBatteryPlanner.IsOddMinuteQueen(odd, 70, safe) ||
            !XaiverBatteryPlanner.IsOddMinuteQueen(XaiverBurstWindow.Forecast(75, 0), 85, safe) ||
            XaiverBatteryPlanner.IsOddMinuteQueen(XaiverBurstWindow.Forecast(81, 0), 85, safe) ||
            XaiverBatteryPlanner.IsOddMinuteQueen(odd, 85, default) ||
            XaiverBatteryPlanner.IsOddMinuteQueen(odd, 90, unsafeShort) ||
            XaiverBatteryPlanner.IsOddMinuteQueen(XaiverBurstWindow.Forecast(37, 0), 90, safe) ||
            unsafeShort.CanRebuild || unsafeShort.FirstOverflow != 20 ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(XaiverBurstWindow.Forecast(28, 0), 100, unsafeShort) ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(active, 100, unsafeShort) ||
            XaiverBatteryPlanner.QueenTakesNextLegalWeave(active, 90, unsafeShort with { FirstOverflow = 0 }) ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(XaiverBurstWindow.Forecast(null, 0), 100, unknown) ||
            !XaiverBatteryPlanner.ShouldFillBeforeQueen(XaiverBurstWindow.Forecast(10, 0), 90) ||
            XaiverBatteryPlanner.ShouldFillBeforeQueen(XaiverBurstWindow.Forecast(28, 0), 90) ||
            XaiverBatteryPlanner.ShouldFillBeforeQueen(XaiverBurstWindow.Forecast(10, 0), 100))
            throw new Exception("MCH 90/100 timing, overflow, or measured refill scenarios regressed.");
        CheckOverheatExitPressure();
        CheckTransitionOverflowRefill();
        CheckObservedQueenSchedule(safe, unsafeShort);
        CheckVariableQueenBattery();
        CheckLaterQueenRecordedTimeline();
        CheckLaterQueenRepeatsAfterEightMinuteBurst();
        CheckVariableTransitionSpendTimingMatrix();
        CheckQueenReceiptAcrossUntargetableFrames();
        // 2.50-GCD baseline: first odd = 90, later odds = 50 + 60/70/80.
        var earlyOdd = XaiverBurstWindow.Forecast(85, 0);
        if (XaiverBatteryPlanner.StandardOddCycle(58, odd) != 1 ||
            XaiverBatteryPlanner.StandardOddCycle(155, earlyOdd) != 2 ||
            XaiverBatteryPlanner.StandardOddCycle(570, odd) != 0 ||
            XaiverBatteryPlanner.StandardOddCycle(float.NaN, odd) != 0 ||
            XaiverBatteryPlanner.StandardOddQueenTarget(1, 0, odd) != 90 ||
            XaiverBatteryPlanner.StandardOddQueenTarget(1, 1, odd) != 0 ||
            !XaiverBatteryPlanner.CanUseStandardOddQueen(90, 90, safe) ||
            XaiverBatteryPlanner.CanUseStandardOddQueen(90, 80, safe) ||
            XaiverBatteryPlanner.CanUseStandardOddQueen(90, 90, unsafeShort))
            throw new Exception("Standard first odd summon needs verified alignment, exact 90 and safe refill.");
        foreach (var (cycle, expected) in new[] { (2, 60), (3, 70), (4, 80), (5, 60), (6, 70), (7, 80) })
            if (XaiverBatteryPlanner.StandardOddQueenTarget(cycle, 0, earlyOdd) != 50 ||
                XaiverBatteryPlanner.StandardOddQueenTarget(cycle, 0, odd) != 0 ||
                XaiverBatteryPlanner.StandardOddQueenTarget(cycle, 1, odd) != expected ||
                XaiverBatteryPlanner.StandardOddQueenTarget(cycle, 2, odd) != 0)
                throw new Exception("Standard odd-minute split must honor accepted spend count and cycle, not repeat 90.");
        var noOverflow = safe with { FirstOverflow = 0 };
        if (XaiverBatteryPlanner.QueenTakesNextLegalWeave(odd, 90, noOverflow, allowGenericOdd: false) ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(odd, 90, safe, allowGenericOdd: false) ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(active, 100, noOverflow, allowGenericOdd: false))
            throw new Exception("Standard plan replaces generic timing but never blocks known overflow or 100-battery burst.");

        // The optional resource-dump toggle must not empty the gauge on a false or late refill.
        var lateRefill = XaiverBatteryPlanner.Forecast(new(30, 2.5f, 0, 26, 25, 0, true, 0, false, 0, 90, 0));
        if (!XaiverBatteryPlanner.AllowsOptionalQueenSpend(60, safe) ||
            !XaiverBatteryPlanner.AllowsOptionalQueenSpend(90, safe) ||
            XaiverBatteryPlanner.AllowsOptionalQueenSpend(40, safe) ||
            XaiverBatteryPlanner.AllowsOptionalQueenSpend(90, lateRefill) ||
            XaiverBatteryPlanner.AllowsOptionalQueenSpend(90, unknown))
            throw new Exception("Optional Queen must leave enough forecasted battery to reach 100 before the next setup.");

        // Surplus must beat burst alignment in every phase, with or without a refill forecast.
        foreach (float? recast in new float?[] { null, 62, 28, 9, 3, 0 })
        {
            var window = XaiverBurstWindow.Forecast(recast, 0);
            var mk = new XaiverBatteryInputs(recast, 2.5f, 0, null, null, null, false, 0, false, 0, 90, 20);
            var ninetyPlusTwenty = XaiverBatteryPlanner.Forecast(mk);
            var ninetyPlusTen = XaiverBatteryPlanner.Forecast(mk with { NextGain = 10 });
            var fullPlusTen = XaiverBatteryPlanner.Forecast(mk with { Battery = 100, NextGain = 10 });
            if (ninetyPlusTwenty.CanRebuild ||
                !XaiverBatteryPlanner.QueenTakesNextLegalWeave(window, 90, ninetyPlusTwenty) ||
                !XaiverBatteryPlanner.QueenTakesNextLegalWeave(active, 90, ninetyPlusTwenty) ||
                XaiverBatteryPlanner.QueenTakesNextLegalWeave(window, 90, ninetyPlusTen) ||
                !XaiverBatteryPlanner.QueenTakesNextLegalWeave(window, 100, fullPlusTen))
                throw new Exception("90 +20 and 100 +10 must take the next weave in every phase; 90 +10 is not overflow.");
        }

        if (!XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(.6f, 1.1f) ||
            XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(1.2f, 1.1f) ||
            XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(float.NaN, 1.1f) ||
            XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(.1f, 0))
            throw new Exception("Only predict a tool when its real recast ends by the next GCD.");

        var nearBurst = XaiverBurstWindow.Forecast(6, 0);
        var readyCombo = new XaiverBatteryInputs(6, 2.5f, 0, 0, null, null, false, 0, true, 2, 90, 10,
            new(true, 50, 0, 0, 0, 0, false));
        if (!XaiverBatteryPlanner.PreferExactCombo(nearBurst, 90, true) ||
            XaiverBatteryPlanner.PreferExactCombo(nearBurst, 90, false) ||
            XaiverBatteryPlanner.PreferExactCombo(XaiverBurstWindow.Forecast(28, 0), 90, true) ||
            !XaiverBatteryPlanner.ShouldDeferHypercharge(readyCombo) ||
            XaiverBatteryPlanner.ShouldDeferHypercharge(readyCombo with { Battery = 100 }) ||
            XaiverBatteryPlanner.ShouldDeferHypercharge(readyCombo with { Heat = new(true, 0, 0, 0, 0, 0, false) }) ||
            !XaiverBatteryPlanner.ShouldDeferHypercharge(readyCombo with { Heat = new(true, 0, 0, 4, 0, 0, false) }))
            throw new Exception("Preserve an available exact 100 Battery path, spending either paid or observed free Hypercharge afterward.");
        // The observed report was 90 Battery at the two-GCD checkpoint: the
        // next combo would fill immediately, but five zero-Battery shots delay
        // it until 7.5s (after the 6s Queen deadline, before the 11s burst).
        var reported90 = readyCombo with { NextBurstSeconds = 11, AirAnchorReady = null };
        if (XaiverBatteryPlanner.Forecast(reported90).HoldBattery != 100 ||
            !XaiverBatteryPlanner.ShouldDeferHypercharge(reported90))
            throw new Exception("At 90 Battery, do not open Overheat if it misses the two-GCD Queen deadline.");
        var slowGcd = reported90 with { NextBurstSeconds = 10, GcdSeconds = 2.8f, FirstGcdSeconds = 4.39f,
            Heat = default };
        var slowerFill = slowGcd with { FirstGcdSeconds = 4.41f };
        if (XaiverBatteryPlanner.Forecast(slowGcd).HoldBattery != 100 ||
            XaiverBatteryPlanner.Forecast(slowerFill).HoldBattery != 90 ||
            XaiverBatteryPlanner.ForecastHorizon(slowGcd, 950).FullWindows != 1 ||
            XaiverBatteryPlanner.ForecastHorizon(slowerFill, 950).FullWindows != 0)
            throw new Exception("Forecasts are estimates and must both use two measured GCDs, not a fixed five seconds.");

        var overheat = readyCombo with { NextBurstSeconds = 11, NextGain = 0,
            Heat = new(false, 0, 0, 0, 10, 5, false) };
        var lastShot = overheat with { Heat = overheat.Heat with { RemainingShots = 1 } };
        if (XaiverBatteryPlanner.Forecast(overheat).HoldBattery != 90 ||
            XaiverBatteryPlanner.Forecast(lastShot).HoldBattery != 100)
            throw new Exception("The first legal battery slot depends on remaining zero-Battery Overheat shots, not a flat delay.");

        var toolDue = new XaiverBatteryInputs(11, 2.5f, 0, 3, null, null, false, 0, false, 0, 40, 0,
            new(true, 50, 0, 0, 0, 0, false));
        if (XaiverBatteryPlanner.Forecast(toolDue).HoldBattery != 60 ||
            XaiverBatteryPlanner.Forecast(toolDue with { Heat = new(true, 50, 0, 0, 10, 5, false) }).HoldBattery != 40)
            throw new Exception("The projected Hypercharge must wait for a near tool, without cancelling an already active Overheat.");

        var pendingFlywheel = new XaiverBatteryInputs(11, 2.5f, 0, null, null, null, true, 4, false, 0, 60, 20,
            new(true, 50, 0, 0, 0, 0, false));
        if (!XaiverMachinistLivePolicy.ShouldProtectExcavator(4, 1, true) ||
            XaiverMachinistLivePolicy.ShouldProtectExcavator(4, 1, false) ||
            XaiverMachinistLivePolicy.ShouldProtectExcavator(.9f, 1, true) ||
            XaiverMachinistLivePolicy.ShouldProtectExcavator(12, 1, true) ||
            XaiverMachinistLivePolicy.ShouldProtectExcavator(float.NaN, 1, true) ||
            XaiverBatteryPlanner.Forecast(pendingFlywheel).HoldBattery != 80 ||
            XaiverBatteryPlanner.Forecast(pendingFlywheel with { ExcavatorProcSeconds = 12 }).HoldBattery != 60 ||
            XaiverBatteryPlanner.Forecast(pendingFlywheel with { Heat = new(true, 50, 0, 0, 10, 5, false) }).HoldBattery != 80)
            throw new Exception("Protect an expiring Excavator before starting Overheat and account for a mid-Overheat save.");

        var expiring = new XaiverBatteryInputs(6, 2.5f, 0, 24, 50, 17, false, 1.75f, false, 0, 80, 20,
            new(false, 0, 0, 0, 7, 4, false), ObservedExcavatorReady: true);
        if (XaiverBatteryPlanner.Forecast(expiring).HoldBattery != 100 ||
            XaiverBatteryPlanner.Forecast(expiring with { ObservedExcavatorReady = false }).HoldBattery != 80 ||
            XaiverBatteryPlanner.Forecast(expiring with { ExcavatorProcSeconds = 1.76f }).HoldBattery != 80 ||
            XaiverBatteryPlanner.Forecast(expiring with { ExcavatorProcSeconds = 0 }).HoldBattery != 80 ||
            XaiverBatteryPlanner.Forecast(expiring with { Battery = 60, NextBurstSeconds = 15 }).HoldBattery != 80)
            throw new Exception("A confirmed Excavator at the live expiring threshold enters the forecast exactly once.");

        var sustained = new XaiverBatteryInputs(120, 2.5f, 0, 0, 0, 0, true, 0, true, 0, 0, 0);
        var eight = XaiverBatteryPlanner.ForecastHorizon(sustained, 0);
        if (!eight.Known || eight.Windows != 8 || eight.FullWindows != 8 ||
            eight.FirstWindowAt != 120 || eight.LastWindowAt != 960)
            throw new Exception("MCH horizon must cover all eight even bursts through 16 minutes.");

        // 120s and its 115s preparation deadline need not land on the GCD grid.
        var edge = new XaiverBatteryInputs(10, 2.5f, 5, 5, null, null, false, 0, false, 0, 80, 20);
        var atCutoff = XaiverBatteryPlanner.ForecastHorizon(edge, 950);
        var afterCutoff = XaiverBatteryPlanner.ForecastHorizon(edge with { FirstGcdSeconds = 5.01f }, 950);
        if (atCutoff.Windows != 1 || atCutoff.FullWindows != 1 || afterCutoff.Windows != 1 ||
            afterCutoff.FullWindows != 0 || XaiverBatteryPlanner.Forecast(edge).HoldBattery != 100)
            throw new Exception("A battery-producing GCD at the Queen deadline counts; one just after it does not.");

        var dueNow = edge with { FirstGcdSeconds = 0, AirAnchorReady = 0, NextBurstSeconds = 5 };
        var tooLate = dueNow with { NextBurstSeconds = 4.99f };
        if (XaiverBatteryPlanner.Forecast(dueNow).HoldBattery != 100 ||
            XaiverBatteryPlanner.ForecastHorizon(dueNow, 950).FullWindows != 1 ||
            XaiverBatteryPlanner.Forecast(tooLate).HoldBattery != 80 ||
            XaiverBatteryPlanner.ForecastHorizon(tooLate, 950).FullWindows != 0 ||
            XaiverBatteryPlanner.ForecastHorizon(tooLate with { Battery = 100 }, 950).FullWindows != 1)
            throw new Exception("A GCD at time zero cannot fill a Queen for a deadline that already passed.");

        var lateAirAnchor = new XaiverBatteryInputs(4.5f, 2.5f, 2.5f, 2.5f, null, null, false, 0,
            false, 0, 80, 0, new(true, 50, 0, 0, 0, 0, false));
        var fillsLate = XaiverBatteryPlanner.Forecast(lateAirAnchor);
        var fillsAtStart = lateAirAnchor with { AirAnchorReady = 4.5f, FirstGcdSeconds = 4.5f };
        if (fillsLate.HoldBattery != 80 || fillsLate.BatteryBeforeBurst != 100 || fillsLate.CanRebuild ||
            !XaiverBatteryPlanner.ShouldDeferHypercharge(lateAirAnchor) ||
            XaiverBatteryPlanner.Forecast(fillsAtStart).BatteryBeforeBurst != 80 ||
            XaiverBatteryPlanner.ShouldDeferHypercharge(fillsAtStart) ||
            XaiverBatteryPlanner.Forecast(lateAirAnchor with { NextBurstSeconds = null }).BatteryBeforeBurst.HasValue ||
            !XaiverBatteryPlanner.QueenTakesNextLegalWeave(
                XaiverBurstWindow.Forecast(4.5f, 0), 90,
                XaiverBatteryPlanner.Forecast(lateAirAnchor with { Battery = 90, NextGain = 20 })))
            throw new Exception("Count a confirmed available final pre-burst tool without weakening no-overcap or optional-spend guards.");

        // Same 70 Battery and burst recast; only verified remaining actions change the spend.
        var noTools = XaiverBatteryPlanner.Forecast(sustained with {
            NextBurstSeconds = 78, Battery = 70, AirAnchorReady = null, ChainSawReady = null,
            CanBuildCombo = false });
        var uptime = XaiverBatteryPlanner.Forecast(sustained with { NextBurstSeconds = 78, Battery = 70 });
        var build78 = XaiverBurstWindow.Forecast(78, 0);
        if (!XaiverBatteryPlanner.LiveOffWindowQueen(build78, 70, uptime) ||
            XaiverBatteryPlanner.LiveOffWindowQueen(build78, 70, noTools))
            throw new Exception("A live plan must recompute after recast/uptime changes, not repeat an odd-minute script.");

        var returned = lateAirAnchor with { NextBurstSeconds = 0, Battery = 90, Heat = default,
            AirAnchorReady = 18, FirstGcdSeconds = 1 };
        var realBurst = XaiverBurstWindow.Forecast(118, 8);
        var cappedAt90 = XaiverBatteryPlanner.Forecast(returned, observedActiveSeconds: 11);
        var hasLateTool = XaiverBatteryPlanner.Forecast(returned with { AirAnchorReady = 2 }, observedActiveSeconds: 11);
        if (cappedAt90.BatteryByActiveDeadline != 90 || hasLateTool.BatteryByActiveDeadline != 100 ||
            !XaiverBatteryPlanner.LivePartialBurstQueen(realBurst, 90, cappedAt90) ||
            XaiverBatteryPlanner.LivePartialBurstQueen(realBurst, 90, hasLateTool) ||
            XaiverBatteryPlanner.LivePartialBurstQueen(realBurst, 90, XaiverBatteryPlanner.Forecast(returned)) ||
            XaiverBatteryPlanner.LivePartialBurstQueen(nearBurst, 90, cappedAt90))
            throw new Exception("Resume from real recasts; use reachable Battery only inside a confirmed burst.");

        if (!XaiverBatteryPlanner.ObservedQueenSpend(100, 0, true, false) ||
            !XaiverBatteryPlanner.ObservedQueenSpend(80, 0, false, true) ||
            XaiverBatteryPlanner.ObservedQueenSpend(100, 100, true, true) ||
            XaiverBatteryPlanner.ObservedQueenSpend(80, 0, false, false))
            throw new Exception("Only an observed gauge spend with robot confirmation or pending native receipt should replan immediately.");
        var afterQueen = XaiverBatteryPlanner.NextCycleInputs(returned with {
            Battery = 0, FirstGcdSeconds = 1, AirAnchorReady = 1, ChainSawReady = 8, CanFollowWithExcavator = true },
            113, runningCurrentWindow: true, spendConfirmed: true);
        var afterDelay = afterQueen with { AirAnchorReady = 14 };
        if (afterQueen.NextBurstSeconds != 113 ||
            XaiverBatteryPlanner.NextCycleInputs(returned, 113, true, false).NextBurstSeconds != 0 ||
            XaiverBatteryPlanner.NextCycleInputs(returned, null, true, true).NextBurstSeconds != null ||
            XaiverBatteryPlanner.ForecastProducers(afterQueen).FirstOrDefault() != XaiverBatteryProducer.AirAnchor ||
            XaiverBatteryPlanner.ForecastProducers(afterDelay).FirstOrDefault() != XaiverBatteryProducer.ChainSaw)
            throw new Exception("The next-burst plan changes with current tool recasts after real Queen spend.");
        // Model later pulls with different observed clocks (6/8/10 minutes). A Queen
        // can reach 100 using a route longer than the old three-producer preview.
        var comboOnly = new XaiverBatteryInputs(0, 2.5f, 1, null, null, null, false, 0, true, 0, 0, 0);
        var sixth = XaiverBatteryPlanner.NextCycleInputs(comboOnly, 107, true, true);
        var eighth = XaiverBatteryPlanner.NextCycleInputs(comboOnly with { ComboStep = 2 }, 117, true, true);
        var tenth = XaiverBatteryPlanner.NextCycleInputs(comboOnly with { FirstGcdSeconds = 2 }, 57, true, true);
        var longRoute = XaiverBatteryPlanner.ForecastRefill(sixth);
        var eighthWindowRefill = XaiverBatteryPlanner.ForecastRefill(eighth);
        var notEnough = XaiverBatteryPlanner.ForecastRefill(tenth);
        if (sixth.NextBurstSeconds != 107 || eighth.NextBurstSeconds != 117 || tenth.NextBurstSeconds != 57 ||
            longRoute is not { BatteryBeforeBurst: 100, GcdsEvaluated: 30, SecondsToFull: 73.5f } ||
            longRoute.Value.Producers.Length != 10 ||
            eighthWindowRefill is not { BatteryBeforeBurst: 100, GcdsEvaluated: 28, SecondsToFull: 68.5f } ||
            notEnough is not { BatteryBeforeBurst: 70, GcdsEvaluated: 22, SecondsToFull: null })
            throw new Exception("Each observed Queen spend should replan all producers against the new live recast.");
        // Replay repeated active windows, including rounds beyond the optional 16-minute summary.
        // After each real spend, the robot can vanish while the active window is still open.
        bool spentInWindow = false;
        for (int round = 1; round <= 10; round++)
        {
            if (spentInWindow) throw new Exception("Do not carry a Queen spend into the next window.");
            var liveClock = round % 2 == 0 ? 109f : 115f;
            spentInWindow = XaiverBatteryPlanner.KeepActiveWindowSpend(true, spentInWindow,
                XaiverBatteryPlanner.ObservedQueenSpend(100, 0, true, false));
            var immediately = XaiverBatteryPlanner.NextCycleInputs(comboOnly, liveClock, true, spentInWindow);
            spentInWindow = XaiverBatteryPlanner.KeepActiveWindowSpend(true, spentInWindow, false);
            var afterRobotEnds = XaiverBatteryPlanner.NextCycleInputs(comboOnly with { ComboStep = 2 },
                liveClock - 13, true, spentInWindow);
            if (immediately.NextBurstSeconds != liveClock || afterRobotEnds.NextBurstSeconds != liveClock - 13 ||
                XaiverBatteryPlanner.ForecastRefill(afterRobotEnds) is not { BatteryBeforeBurst: 100 })
                throw new Exception("Replan the next observed window even after the robot expires.");
            spentInWindow = XaiverBatteryPlanner.KeepActiveWindowSpend(false, spentInWindow, false);
        }
        var drift = XaiverBatteryPlanner.ForecastHorizon(sustained with { NextBurstSeconds = 116 }, 12);
        if (!drift.Known || drift.FirstWindowAt != 128 || drift.Windows != 7 ||
            drift.LastWindowAt != 848 || drift.LastWindowAt > XaiverBatteryPlanner.MaxCombatHorizonSeconds)
            throw new Exception("Do not round the next observed cooldown to a nominal even minute.");

        var damageStops = XaiverBatteryPlanner.ForecastHorizon(sustained with {
            AirAnchorReady = null, ChainSawReady = null, CanBuildCombo = false }, 0);
        if (!damageStops.Known || damageStops.Windows != 8 || damageStops.FullWindows != 0 ||
            XaiverBatteryPlanner.ForecastHorizon(sustained, 960).Known ||
            XaiverBatteryPlanner.ForecastHorizon(sustained with { NextBurstSeconds = null }, 0).Known)
            throw new Exception("Do not promise a Queen through missing generators, or plan beyond 16 minutes.");
    }

    private static void CheckTransitionOverflowRefill()
    {
        // Cast milliseconds in each minute, starting with the capped Anchor, not per-frame
        // native state. The Clean Shots and following Anchor each spill.
        static void ReplayCap(int[] offsets, int summon, int held, int expectedLoss)
        {
            int battery = 90, loss = 0;
            for (var i = 0; i < offsets.Length; i++)
            {
                if (offsets[i] >= summon || i > 0 && offsets[i] <= offsets[i - 1])
                    throw new Exception("MCH: generator must precede the observed Queen.");
                var gain = i == 0 || i == offsets.Length - 1 ? 20 : 10;
                loss += Math.Max(0, battery + gain - 100);
                battery = Math.Min(100, battery + gain);
            }
            if (summon - offsets[0] != held || loss != expectedLoss ||
                XaiverBatteryPlanner.ObservedQueenSpend(battery, battery, false, true) ||
                !XaiverBatteryPlanner.ObservedQueenSpend(battery, 0, false, true))
                throw new Exception("MCH: cap duration, overflow or spend confirmation mismatch.");
        }
        ReplayCap([5471, 15548, 23084, 33205, 40737, 48366], 48945, 43474, 70);
        ReplayCap([10010, 17501, 27569, 35100, 42636, 50172], 50752, 40742, 70);
        ReplayCap([10777, 28490, 35983, 43564, 51145], 51724, 40947, 60);

        // Reconstructed legal slots. Drill/Barrel recasts, availability and exact
        // weave placement are controlled inputs, not claimed native observations.
        var input = new XaiverBatteryInputs(49.538f, 2.5f, 1.8f, 1.493f, 46.716f, 2.1f,
            true, 0, true, 0, 90, 20, new(true, 30, 0, 0, 0, 0, false), 0);
        var cap = input with { NextBurstSeconds = 39.46f, FirstGcdSeconds = 1.797f,
            AirAnchorReady = 32.12f, ChainSawReady = 36.638f, DrillReady = 11.7f, ComboStep = 2,
            Battery = 100, NextGain = 10, Heat = input.Heat with { Gauge = 40 } };
        var schedule = new XaiverQueenSchedule();
        int? Probe(XaiverBatteryInputs state, float? barrel = 42.1f) =>
            XaiverBatteryPlanner.TransitionOverflowRefill(schedule, state, barrel);
        var baseline = XaiverBatteryPlanner.Forecast(input);
        // Repeat the same synthetic invariants for every recurring window through 16m.
        for (int cycle = 1; cycle <= 8; cycle++)
        {
            schedule.ObserveWildfire(1000 + (cycle - 1) * 120_000, 120, cycle == 1);
            if (Probe(input) != null) throw new Exception("MCH: no unconfirmed first spend.");
            schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
            if (cycle == 1)
            {
                if (Probe(input) != null) throw new Exception("MCH: opener transition changed.");
                continue;
            }
            if (baseline.RebuildBeforeBurstWeave != 90 ||
                XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, XaiverBurstWindow.Forecast(49.538f, 0), 90, baseline) ||
                Probe(input) != 100 || Probe(input with { Battery = 100 }) != 100 ||
                Probe(input, null) != 90 || Probe(input, 55) != 90 ||
                Probe(cap, 32) != 80 || Probe(cap with { AirAnchorReady = 41, ChainSawReady = 60 }, 32) != 50 ||
                schedule.OffWindowSpends != 1)
                throw new Exception($"MCH: unexpected transition projection {cycle}: {baseline}, {Probe(input)}, {Probe(cap, 32)}.");
            if (cycle == 5)
            {
                // 10m: Anchor 5.673s before CD, Queen 582ms later. The 10-point
                // loss is real; do not trade the burst Queen for a transition.
                // Observed Split -> Drill leaves only Split, not a Slug combo.
                // Counterfactual: an already valid Slug could instead finish
                // for exactly 100; this does not prove a safe earlier reorder.
                var near = input with { NextBurstSeconds = 7.473f, ComboStep = 1 };
                var alt = near with { ComboStep = 2, NextGain = 10 };
                var window = XaiverBurstWindow.Forecast(near.NextBurstSeconds, 0);
                if (XaiverBatteryPlanner.Forecast(near).FirstOverflow != 10 || Probe(near) != null ||
                    XaiverBatteryPlanner.PreferExactCombo(window, near.Battery, near.ComboStep == 2) ||
                    !XaiverBatteryPlanner.PreferExactCombo(window, alt.Battery, alt.ComboStep == 2) ||
                    XaiverBatteryPlanner.Forecast(alt).FirstOverflow != 0 || Probe(alt) != null)
                    throw new Exception("MCH: no fictional Clean or extra Queen just before burst.");
            }
            if (cycle == 6)
            {
                // 12m: first capped Clean at +7.491. Sample +6.091 (1.4 to GCD);
                // use synthetic Heat/Drill because cast-only records omit both.
                var late = cap with { FirstGcdSeconds = 1.4f, NextBurstSeconds = 39.083f,
                    AirAnchorReady = 33.909f, ChainSawReady = 36.244f };
                if (Probe(late, 32) != 60)
                    throw new Exception($"MCH: expected partial 12m refill, got {Probe(late, 32)}.");
            }
            if (cycle == 7)
            {
                // 14m: Clean B90 at +8.280 -> Anchor +10.777 in the final
                // minute. Sample 700ms after Clean. Use hypothetical Heat and
                // Drill state; retain room for the intervening five short GCDs.
                var final = input with { FirstGcdSeconds = 1.797f, NextBurstSeconds = 46.991f,
                    AirAnchorReady = 1.527f, ChainSawReady = 44.226f, DrillReady = 16.757f,
                    Heat = input.Heat with { Gauge = 40 } };
                // If that slot was unavailable, the first capped finisher
                // follows five overheat shots and a Drill, only 29.32s to CD.
                var missed = cap with { FirstGcdSeconds = 1.839f, NextBurstSeconds = 29.32f,
                    AirAnchorReady = 24.126f, ChainSawReady = 26.555f, DrillReady = 19.3f,
                    Heat = cap.Heat with { Gauge = 0 } };
                var old = XaiverBatteryPlanner.Forecast(final);
                if (old.RebuildBeforeBurstWeave != 90 ||
                    XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule,
                        XaiverBurstWindow.Forecast(final.NextBurstSeconds, 0), 90, old) ||
                    Probe(final, 40) != 90 || Probe(missed, 23) != 70 ||
                    Probe(missed with { NextBurstSeconds = 28 }, 23) != null)
                    throw new Exception($"MCH: 14m imminent 90+20 projection: {old}, {Probe(final, 40)}.");
            }
            foreach (var blocked in new[] {
                input with { Battery = 80 }, input with { NextGain = 10 }, input with { NextGain = 0 },
                input with { AirAnchorReady = null }, input with { AirAnchorReady = 3 },
                input with { ChainSawReady = null }, input with { DrillCharges = -1 },
                input with { FirstGcdSeconds = .8f }, input with { FirstGcdSeconds = float.NaN },
                input with { NextBurstSeconds = 35 }, input with { NextBurstSeconds = 79 },
                input with { Heat = input.Heat with { Area = true } },
                input with { Heat = input.Heat with { RemainingShots = 2 } },
                cap with { ComboStep = 1 }, cap with { CanBuildCombo = false },
                cap with { AirAnchorReady = 41, ChainSawReady = 60, NextBurstSeconds = 36 },
            })
                if (Probe(blocked, 32) != null)
                    throw new Exception($"MCH: invalid transition override: {blocked}.");
            if (XaiverMachinistLivePolicy.QueenOwnsInitialWeave(
                    XaiverWeaveBudget.CanWeave(0, 1.4f, false, 1.4f), false, Probe(input).HasValue, false) ||
                XaiverMachinistLivePolicy.QueenOwnsInitialWeave(true, false, Probe(input).HasValue, true))
                throw new Exception("MCH: never bypass animation lock or a reserved Wildfire.");
            schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
            if (Probe(input) != null || Probe(cap, 32) != null)
                throw new Exception("MCH: no third transition Queen.");
        }
        Console.WriteLine("PASS: MCH recurring transition overflow; 8/12/14m cap traces, 10m near-burst guard, Heat and debit.");
    }

    private static void CheckOverheatExitPressure()
    {
        // Synthetic feed: 90 Battery, final weave, Air Anchor ready next, then
        // enough producers to refill even under the standard Queen lead.
        var heat = new XaiverBatteryHeat(true, 0, 3, 0, .45f, 1, false);
        var input = new XaiverBatteryInputs(72, 2.5f, 1.25f, 1, 3, 15, true, 0, true, 0, 90, 0, heat);
        static XaiverBatteryProducer Tool(XaiverBatteryInputs state, float status = .5f) =>
            XaiverBatteryPlanner.OverheatExitTool(state, status);
        if (Tool(input) != XaiverBatteryProducer.AirAnchor ||
            Tool(input with { ChainSawReady = 1 }) != XaiverBatteryProducer.ChainSaw ||
            Tool(input with { Battery = 100, ObservedExcavatorReady = true, ExcavatorProcSeconds = 8 }) !=
                XaiverBatteryProducer.Excavator)
            throw new Exception("MCH: forecast the first tool after verified Overheat expiry.");

        foreach (var blocked in new[]
        {
            input with { NextGain = 10 }, input with { Battery = 80 }, input with { FirstGcdSeconds = .5f },
            input with { NextBurstSeconds = 35 }, input with { NextBurstSeconds = 90 },
            input with { FirstGcdSeconds = float.NaN }, input with { FirstGcdSeconds = 3 },
            input with { Heat = heat with { OverheatUntil = 1.25f } },
            input with { Heat = heat with { OverheatUntil = float.NaN } },
            input with { Heat = heat with { RemainingShots = 0 } },
            input with { Heat = heat with { Area = true } },
            input with { ExcavatorProcSeconds = 1.4f, ObservedExcavatorReady = true },
            input with { AirAnchorReady = 1.3f, DrillReady = 0 }, // later tool, not first
            input with { AirAnchorReady = 3, ComboStep = 2 }, // Clean = +10; no spill
            input with { ChainSawReady = null, CanBuildCombo = false }, // cannot refill
        })
            if (Tool(blocked) != XaiverBatteryProducer.None)
                throw new Exception($"MCH: ineligible Overheat forecast: {blocked}.");
        if (Tool(input, 0) != XaiverBatteryProducer.None || Tool(input, .1f) != XaiverBatteryProducer.None ||
            Tool(input, float.NaN) != XaiverBatteryProducer.None ||
            Tool(input with { Heat = heat with { OverheatUntil = .95f } }, 1) != XaiverBatteryProducer.None ||
            XaiverBatteryPlanner.ExcavatorSurvivesToGcd(1.25f, 1.25f) ||
            XaiverBatteryPlanner.ExcavatorSurvivesToGcd(.7f, 1.25f) ||
            XaiverBatteryPlanner.ExcavatorSurvivesToGcd(float.NaN, 1.25f) ||
            !XaiverBatteryPlanner.ExcavatorSurvivesToGcd(1.26f, 1.25f))
            throw new Exception("MCH: status, gauge and tool must agree at the next GCD.");

        var schedule = new XaiverQueenSchedule();
        for (var i = 0; i < 4; i++) schedule.ObserveWildfire(1000 + i * 120_000, 120, i == 0);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        var window = XaiverBurstWindow.Forecast(72, 0);
        var blind = XaiverBatteryPlanner.Forecast(input);
        var corrected = XaiverBatteryPlanner.Forecast(input with { NextGain = 20 });
        var eligible = XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, corrected);
        if (blind.FirstOverflow != 0 || corrected.FirstOverflow != 10 || !corrected.CanRebuild ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, blind) || !eligible ||
            !XaiverMachinistLivePolicy.QueenOwnsInitialWeave(
                XaiverWeaveBudget.CanWeave(0, 1.25f, true, 0), false, eligible, false) ||
            XaiverMachinistLivePolicy.QueenOwnsInitialWeave(
                XaiverWeaveBudget.CanWeave(1, 1.25f, true, 0), false, eligible, false) ||
            XaiverMachinistLivePolicy.QueenOwnsInitialWeave(true, false, eligible, true) ||
            XaiverBatteryPlanner.ObservedQueenSpend(90, 90, false, true) || schedule.OffWindowSpends != 1)
            throw new Exception("MCH: 90+20 exposes a legal weave, not a debit or a second weave.");
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, corrected))
            throw new Exception("MCH: never create a third transition Queen.");
        Console.WriteLine("PASS: MCH Overheat exit +20, expiry, refill, weave and Queen schedule gates.");
    }

    private static void CheckObservedQueenSchedule(XaiverBatteryPlan safe, XaiverBatteryPlan cannotRefill)
    {
        safe = safe with { FirstOverflow = 0 }; // No measured overcap in the reference fixture.
        var schedule = new XaiverQueenSchedule();
        schedule.ObserveWildfire(1_000, 120, verifiedOpener: false);
        if (schedule.Cycle != 0) throw new Exception("A reopened or reconnected pull must not guess its cycle.");
        schedule.ObserveWildfire(1_000, 120, verifiedOpener: true);
        var comboAt80 = new XaiverBatteryInputs(78, 2.5f, 0, 0, 0, 0, true, 0, true, 2, 80, 10);
        if (!XaiverBatteryPlanner.CanRefillAfterFirstTransitionCombo(comboAt80) ||
            XaiverBatteryPlanner.CanRefillAfterFirstTransitionCombo(comboAt80 with { NextBurstSeconds = 22 }))
            throw new Exception("The +10 route must repay 100 after the proposed spend, without counting the +10 twice.");
        var transitionOutsideOldBand = XaiverBurstWindow.Forecast(42, 0);
        if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transitionOutsideOldBand, 90, safe))
            throw new Exception("The 90 transition cannot precede the confirmed opener spend.");
        // A delayed gauge confirmation during Building still belongs to the opener.
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building, opening60: true);
        if (!schedule.OpeningQueenConfirmed || schedule.OffWindowSpends != 0 ||
            !XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transitionOutsideOldBand, 90, safe) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transitionOutsideOldBand, 80, safe) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transitionOutsideOldBand, 90, cannotRefill))
            throw new Exception("A confirmed opener unlocks a separate 90 transition whenever the guarded refill fits.");
        var early = XaiverBurstWindow.Forecast(92, 0);
        var middle = XaiverBurstWindow.Forecast(62, 0);
        var ready = XaiverBurstWindow.Forecast(0, 0);
        var active = XaiverBurstWindow.Forecast(118, 8);
        // Pick from gauges 50–100 using the live gate, not the static clock.
        var actual = new List<int> { 60 }; // Recorded through the confirmed gauge receipt above.
        long castAt = 1_000;
        int[] expectedLater = [60, 70, 80, 60, 70];
        for (var round = 0; round <= expectedLater.Length; round++)
        {
            if (round > 0)
            {
                var firstAllowed = Enumerable.Range(5, 6).Select(n => n * 10)
                    .First(n => XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, early, n, safe));
                actual.Add(firstAllowed);
                schedule.ConfirmQueenSpend(early.Phase);
            }
            var candidates = Enumerable.Range(5, 6).Select(n => n * 10);
            var next = candidates.First(n => XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, middle, n, safe));
            if (next != (round == 0 ? 90 : expectedLater[round - 1]) ||
                XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, middle, next, cannotRefill))
                throw new Exception("The odd Queen threshold must come from the observed cycle and a valid refill.");
            actual.Add(next);
            schedule.ConfirmQueenSpend(middle.Phase);
            if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, middle, next, safe))
                throw new Exception("A second copy of a completed transition must not fire.");

            if (round == 0 && (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, ready, 90, safe) ||
                !XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, ready, 100, safe)))
                throw new Exception("The first burst waits for 100 Battery.");
            if (!XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, ready, 100, safe) ||
                !XaiverBatteryPlanner.QueenTakesNextLegalWeave(ready, 100, safe, allowGenericOdd: false))
                throw new Exception("A full gauge must be eligible at each actual repeat, subject to native/party checks.");
            actual.Add(100);
            castAt += round == 2 ? 132_000 : 120_000; // Simulated 12s delay: no synthetic cycle before actual cast.
            schedule.ObserveWildfire(castAt - 500, 0, verifiedOpener: false);
            if (schedule.Cycle != round + 1) throw new Exception("Ready is not a real Wildfire.");
            schedule.ObserveWildfire(castAt, 120, verifiedOpener: false);
            schedule.ObserveWildfire(castAt + 2_000, 118, verifiedOpener: false);
            if (schedule.Cycle != round + 2 || schedule.OffWindowSpends != 0)
                throw new Exception("The observed repeat was missed or counted twice.");
            if (round == 0 && (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, active, 90, safe) ||
                XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, active, 90, safe with { BatteryByActiveDeadline = 100 }) ||
                !XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, active, 90, safe with { BatteryByActiveDeadline = 90 }) ||
                XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, active, 50, safe with { BatteryByActiveDeadline = 80 })))
                throw new Exception("First repeat may spend the observed maximum only after a confirmed burst and a checked refill route.");
        }
        int[] expected = [60, 90, 100, 50, 60, 100, 50, 70, 100, 50, 80, 100, 50, 60, 100, 50, 70, 100];
        if (!actual.SequenceEqual(expected) ||
            !XaiverBatteryPlanner.CanFillExactOddQueenWithCombo(60, 50, true, true) ||
            XaiverBatteryPlanner.CanFillExactOddQueenWithCombo(70, 50, true, true) ||
            XaiverBatteryPlanner.CanFillExactOddQueenWithCombo(80, 70, true, false))
            throw new Exception("The 10-minute reference, its continuation, or a legal combo bridge regressed.");
    }

    private static void CheckLaterQueenRecordedTimeline()
    {
        // Relative event offsets from the observed 80-Battery state. This freezes the GCD
        // sequence to compare hypothetical confirmed spends; it is not a new live run.
        (int At, int Battery)[] gains =
        [
            (7556, 10), (10086, 20), (20129, 10), (27667, 10), (37761, 10),
            (45296, 10), (52902, 20), (55443, 20), (57982, 20),
        ];
        const int recastReady = 57733; // 120s since the observed 6m Wildfire.
        const int actualWildfire = 58651;
        const int originalSummon = 50941;
        const int originalFirstHit = 56510;
        const int observedStartup = originalFirstHit - originalSummon;
        int Refill(int at, int cutoff) => Math.Min(100, gains.Where(g => g.At > at && g.At <= cutoff).Sum(g => g.Battery));

        var setupCutoff = recastReady - 5000;
        var lastWeaveCutoff = recastReady - (int)(XaiverMachinistLivePolicy.MinimumWeaveSeconds * 1000);
        if (Refill(0, 55442) != 90 || Refill(0, 55443) != 100 ||
            Refill(7556, 55442) != 80 || Refill(7556, 55443) != 100 ||
            Refill(10086, lastWeaveCutoff) != 80 || Refill(10086, 57982) != 100 ||
            originalSummon - 10086 != 40855 || originalFirstHit - actualWildfire != -2141 ||
            55443 + observedStartup <= actualWildfire)
            throw new Exception("Recorded late Queen timing, cap stall, or late producer exclusion changed.");

        var schedule = new XaiverQueenSchedule();
        for (var i = 0; i < 4; i++) schedule.ObserveWildfire(1_000 + i * 120_000, 120, verifiedOpener: i == 0);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        var withOnTimeWeave = new XaiverBatteryPlan(true, 100, Refill(7556, setupCutoff), FirstOverflow: 10)
        {
            RebuildBeforeBurstWeave = Refill(7556, lastWeaveCutoff),
        };
        var transition = XaiverBurstWindow.Forecast((recastReady - 7556) / 1000f, 0);
        var atCap = withOnTimeWeave with { RebuildBeforeBurstWeave = Refill(10086, lastWeaveCutoff) };
        if (schedule.Cycle != 4 || withOnTimeWeave.CanRebuild ||
            !XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transition, 90, withOnTimeWeave) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transition, 90, withOnTimeWeave with { FirstOverflow = 0 }) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transition, 90, withOnTimeWeave with { HasForecast = false }) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transition, 100, atCap))
            throw new Exception("Only measured overflow with a timely full refill may bypass the usual late-round deadline.");
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, transition, 90, withOnTimeWeave))
            throw new Exception("Do not allow a third off-window Queen on a forecast.");
    }

    private static void CheckQueenReceiptAcrossUntargetableFrames()
    {
        var schedule = new XaiverQueenSchedule();
        schedule.ObserveWildfire(1000, 120, true);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Active, opening60: true);
        var receipt = new XaiverQueenReceipt(60_000, 90, schedule.Cycle, XaiverBurstPhase.Building, false);
        // Boss becomes untargetable immediately after the native submission. Neither
        // last summon alone nor the active flag alone establishes this spend.
        if (receipt.Confirms(60_100, schedule.Cycle, 90, 90, true) ||
            receipt.Confirms(60_100, schedule.Cycle, 0, 60, true) ||
            receipt.Confirms(60_100, schedule.Cycle, 0, 90, false) ||
            receipt.Confirms(61_800, schedule.Cycle, 0, 90, true) ||
            receipt.Confirms(59_999, schedule.Cycle, 0, 90, true) ||
            receipt.Confirms(60_100, schedule.Cycle + 1, 0, 90, true))
            throw new Exception("Unconfirmed or stale transition receipts must not consume a Queen slot.");
        if (!receipt.Confirms(60_500, schedule.Cycle, 0, 90, true))
            throw new Exception("Observed summon and exact gauge debit should survive targetless updates.");
        schedule.ConfirmQueenSpend(receipt.Phase, receipt.Opening60);
        receipt = default;
        if (schedule.OffWindowSpends != 1 ||
            receipt.Confirms(60_700, schedule.Cycle, 0, 90, true) ||
            XaiverBatteryPlanner.StandardOddQueenTarget(schedule.Cycle, schedule.OffWindowSpends,
                XaiverBurstWindow.Forecast(55, 0)) != 0)
            throw new Exception("The first transition credit must remain consumed after target recovery; never duplicate it.");
        schedule.ObserveWildfire(121_000, 120, false);
        if (schedule.Cycle != 2 || schedule.OffWindowSpends != 0)
            throw new Exception("Only the next actual Wildfire should reset the Queen budget.");
    }

    private static void CheckLaterQueenRepeatsAfterEightMinuteBurst()
    {
        // Synthetic 8m→10m case, not measured gameplay. Exercise the actual
        // planner so the forecast can accept or reject a second transition.
        var schedule = new XaiverQueenSchedule();
        const long firstWildfire = 1_000;
        for (var i = 0; i < 4; i++)
            schedule.ObserveWildfire(firstWildfire + i * 120_000, 120, verifiedOpener: i == 0);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);

        const long eightMinutes = firstWildfire + 480_000;
        schedule.ObserveWildfire(eightMinutes, 0, verifiedOpener: false);
        if (schedule.Cycle != 4 || schedule.OffWindowSpends != 2)
            throw new Exception("A ready recast must not reset the transition credits.");
        schedule.ObserveWildfire(eightMinutes + 2_000, 118, verifiedOpener: false);
        if (schedule.Cycle != 5 || schedule.OffWindowSpends != 0)
            throw new Exception("The observed 8m Wildfire must start a fresh, fifth schedule cycle.");

        var freshSpend = XaiverBatteryPlanner.ObservedQueenSpend(100, 0, robotActive: true,
            nativeSubmissionPending: false);
        var activeInputs = new XaiverBatteryInputs(0, 2.5f, 0, 0, 45, null, true, 10, false, 0, 0, 0);
        var afterSpend = XaiverBatteryPlanner.NextCycleInputs(activeInputs, 118,
            runningCurrentWindow: true, spendConfirmed: freshSpend);
        var unconfirmed = XaiverBatteryPlanner.NextCycleInputs(activeInputs, 118,
            runningCurrentWindow: true, spendConfirmed: false);
        if (afterSpend.NextBurstSeconds != 118 ||
            XaiverBatteryPlanner.ForecastRefill(afterSpend)?.BatteryBeforeBurst != 100 ||
            unconfirmed.NextBurstSeconds != 0)
            throw new Exception("The next budget must use the observed recast only after the 8m Battery spend is confirmed.");

        var earlyInputs = activeInputs with { NextBurstSeconds = 92, Battery = 50 };
        if (!XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, XaiverBurstWindow.Forecast(92, 0), 50,
                XaiverBatteryPlanner.Forecast(earlyInputs)) ||
            !XaiverBatteryPlanner.ObservedQueenSpend(50, 0, robotActive: true, nativeSubmissionPending: false))
            throw new Exception("The early transition must be eligible and consume its own observed spend.");
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);

        // Synthetic legal GCDs from a later 90-Battery state: existing Excavator, two
        // Air Anchors, Chain Saw, then its Excavator. The last arrives at 47.5 seconds.
        var middleInputs = activeInputs with { NextBurstSeconds = 51, Battery = 90, NextGain = 20 };
        var late = XaiverBatteryPlanner.Forecast(middleInputs);
        var missingFollowUp = XaiverBatteryPlanner.Forecast(middleInputs with
            { CanFollowWithExcavator = false, ObservedExcavatorReady = true });
        var window = XaiverBurstWindow.Forecast(51, 0);
        if (XaiverBatteryPlanner.StandardOddQueenTarget(schedule.Cycle, schedule.OffWindowSpends, window) != 60 ||
            late.CanRebuild || late.RebuildBattery != 80 || late.RebuildBeforeBurstWeave != 100 ||
            !XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, late) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, missingFollowUp))
            throw new Exception("8m→10m overflow relief must re-evaluate a legal full refill, not reuse the earlier cycle result.");
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, 90, late))
            throw new Exception("The fifth window must still reject a third transition.");

        const long tenMinutes = eightMinutes + 120_000;
        schedule.ObserveWildfire(tenMinutes, 0, verifiedOpener: false);
        if (schedule.Cycle != 5 || schedule.OffWindowSpends != 2)
            throw new Exception("The scheduled 10m timestamp must not create an unobserved Wildfire.");
        schedule.ObserveWildfire(tenMinutes + 12_000, 120, verifiedOpener: false);
        if (schedule.Cycle != 6 || schedule.OffWindowSpends != 0)
            throw new Exception("A delayed real 10m Wildfire must start the next budget and clear prior transition receipts.");
    }

    private static void CheckVariableTransitionSpendTimingMatrix()
    {
        // Synthetic alternate history, not a live result. Start the fifth
        // cycle with one confirmed off-window spend, then vary the next
        // transition's observed charge and the real timer read at that point.
        var schedule = new XaiverQueenSchedule();
        for (var i = 0; i < 5; i++)
            schedule.ObserveWildfire(1_000 + i * 120_000, 120, verifiedOpener: i == 0);
        schedule.ConfirmQueenSpend(XaiverBurstPhase.Building);
        (int Battery, float Seconds, int SetupBattery, int BeforeBurst,
            float? FullAt, bool AutomaticSpend)[] cases =
        [
            (50, 51, 80, 100, 48.4f, false),
            (60, 54, 100, 100, 48.4f, true),
            (80, 51, 80, 100, 48.4f, false),
            (90, 50, 60, 100, 48.4f, true),
            (90, 49, 60, 100, 48.4f, false),
            (90, 45, 40, 60, null, false),
            (100, 51, 80, 100, 48.4f, true),
            (100, 49, 60, 100, 48.4f, false),
        ];
        foreach (var c in cases)
        {
            // All confirmed Queen spends empty the gauge if nothing else
            // has landed. At the same time, the spent size changes that
            // Queen's output, not the charge that can be earned afterward.
            if (!XaiverBatteryPlanner.ObservedQueenSpend(c.Battery, 0, robotActive: true,
                    nativeSubmissionPending: false) ||
                XaiverBatteryPlanner.ObservedQueenSpend(c.Battery, 0, robotActive: false,
                    nativeSubmissionPending: false))
                throw new Exception($"Battery confirmation mismatch for a {c.Battery} Queen.");

            var inputs = new XaiverBatteryInputs(c.Seconds, 2.5f, .9f, 0, 45, null, true, 10,
                false, 0, c.Battery, 20);
            var beforeSpend = XaiverBatteryPlanner.Forecast(inputs);
            var afterSpend = XaiverBatteryPlanner.ForecastRefill(inputs with { Battery = 0, NextGain = 0 });
            var window = XaiverBurstWindow.Forecast(c.Seconds, 0);
            if (beforeSpend.RebuildBattery != c.SetupBattery ||
                afterSpend is not { } refill || refill.BatteryBeforeBurst != c.BeforeBurst ||
                (c.FullAt.HasValue != refill.SecondsToFull.HasValue) ||
                (c.FullAt is float target && MathF.Abs(refill.SecondsToFull.GetValueOrDefault() - target) > .01f) ||
                XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, window, c.Battery, beforeSpend)
                    != c.AutomaticSpend)
                throw new Exception($"Unexpected next-burst Battery or weave decision for {c.Battery} at {c.Seconds}s.");
        }
    }

    private static void CheckVariableQueenBattery()
    {
        // The same confirmed burst, differing only in observed gauge and next legal tool.
        // 11s left means a 6s summon cutoff after accounting for Queen's startup.
        var active = XaiverBurstWindow.Forecast(118, 8);
        var soon = new XaiverBatteryInputs(0, 2.5f, 0, 0, null, null, false, 0, false, 0, 0, 20);
        foreach (var (battery, maximum) in new (int Battery, int Maximum)[] { (0, 20), (50, 70), (80, 100), (90, 100), (100, 100) })
        {
            var snap = soon with { Battery = battery };
            var plan = XaiverBatteryPlanner.Forecast(snap, observedActiveSeconds: 11);
            var afterDeadline = XaiverBatteryPlanner.Forecast(
                snap with { AirAnchorReady = 6.01f, FirstGcdSeconds = 6.01f, NextGain = 0 },
                observedActiveSeconds: 11);
            if (plan.BatteryByActiveDeadline != maximum ||
                afterDeadline.BatteryByActiveDeadline != battery ||
                XaiverBatteryPlanner.WaitForHigherBurstQueen(active, battery, plan) != (battery is >= 50 and < 100) ||
                XaiverBatteryPlanner.WaitForHigherBurstQueen(active, battery, afterDeadline) ||
                XaiverBatteryPlanner.WaitForHigherBurstQueen(XaiverBurstWindow.Forecast(0, 0), battery, plan) ||
                XaiverBatteryPlanner.LivePartialBurstQueen(active, battery, plan) ||
                XaiverBatteryPlanner.LivePartialBurstQueen(active, battery, afterDeadline) != (battery is >= 50 and < 100))
                throw new Exception($"Live Queen maximum or late-generator fallback failed at {battery} Battery.");

            var confirmedGauge = snap with { Battery = maximum, AirAnchorReady = null, NextGain = 0 };
            var confirmedPlan = XaiverBatteryPlanner.Forecast(confirmedGauge, observedActiveSeconds: 8.5f);
            if (XaiverBatteryPlanner.LivePartialBurstQueen(active, maximum, confirmedPlan) != (maximum is >= 50 and < 100) ||
                (maximum == 100 && !XaiverBatteryPlanner.QueenTakesNextLegalWeave(active, maximum, confirmedPlan)))
                throw new Exception("A projected gain must become an observed gauge before summoning.");
        }

        // At 90, a single confirmed combo finisher can be the legal path to full.
        var combo90 = soon with { AirAnchorReady = null, CanBuildCombo = true, ComboStep = 2, Battery = 90, NextGain = 10 };
        var dueNow = XaiverBatteryPlanner.Forecast(combo90, observedActiveSeconds: 11);
        var tooLate = XaiverBatteryPlanner.Forecast(combo90 with { FirstGcdSeconds = 6.01f }, observedActiveSeconds: 11);
        var overheat = XaiverBatteryPlanner.Forecast(combo90 with { NextGain = 0, Heat = new(false, 0, 0, 0, 10, 5, false) },
            observedActiveSeconds: 11);
        if (dueNow.BatteryByActiveDeadline != 100 || tooLate.BatteryByActiveDeadline != 90 ||
            overheat.BatteryByActiveDeadline != 90)
            throw new Exception("Don't credit a late or Overheat-blocked combo finisher toward the Queen deadline.");

        // Resume after a targetable gap using now-observed timers; do not advance generators in the gap.
        var reopened = soon with { Battery = 80, FirstGcdSeconds = 2.5f, AirAnchorReady = 2.5f, NextGain = 0 };
        var drifted = XaiverBatteryPlanner.Forecast(reopened with { NextBurstSeconds = 8 });
        var oldClock = XaiverBatteryPlanner.Forecast(reopened with { NextBurstSeconds = 7 });
        if (drifted.HoldBattery != 100 || oldClock.HoldBattery != 80 ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 0), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(active, true, 12, 100))
            throw new Exception("Use the updated burst deadline and observed party buffs after a return.");
    }
}
