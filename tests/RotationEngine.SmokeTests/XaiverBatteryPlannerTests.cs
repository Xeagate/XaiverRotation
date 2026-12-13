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
        CheckObservedQueenSchedule(safe, unsafeShort);
        CheckVariableQueenBattery();
        CheckLaterQueenRecordedTimeline();
        CheckDeferredEarlyQueenRoute();
        CheckQueenSubmission();
        XaiverQueenTransitionReplayTests.Run();
        CheckLaterQueenRepeatsAfterEightMinuteBurst();
        CheckVariableTransitionSpendTimingMatrix();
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

    private static void CheckQueenSubmission()
    {
        var request = new XaiverQueenSubmission();
        request.BeginScan();
        if (!request.TryAttempt() || request.TryAttempt() ||
            request.Observe(1, 0, false, false) != XaiverQueenReceipt.None)
            throw new Exception("Native rejection must not latch a request or allow a second attempt on the same scan.");
        request.BeginScan();
        if (!request.TryAttempt()) throw new Exception("A new legal scan may retry a rejected request.");
        request.Accepted();
        request.BeginScan();
        if (request.Observe(1799, 1800, false, false) != XaiverQueenReceipt.Waiting || request.TryAttempt() ||
            request.Observe(1800, 1800, false, false) != XaiverQueenReceipt.Unconfirmed ||
            request.Observe(1801, 1800, false, false) != XaiverQueenReceipt.None || !request.TryAttempt())
            throw new Exception("UseAction=true is not a confirmed summon; expire one time and allow a new legal attempt.");
        request.Accepted();
        if (request.Observe(2300, 3600, false, true) != XaiverQueenReceipt.DebitOnly ||
            request.Observe(2350, 3600, true, true) != XaiverQueenReceipt.None)
            throw new Exception("An observed debit alone is not proof of a pet or of a damage event.");
        request.BeginScan();
        if (!request.TryAttempt()) throw new Exception("An independent new request must be testable.");
        request.Accepted();
        if (request.Observe(4200, 5800, true, false) != XaiverQueenReceipt.Active)
            throw new Exception("A pet may appear before Battery updates; do not treat that as a timeout.");
    }

    private static void CheckDeferredEarlyQueenRoute()
    {
        // 6→8m fixed action replay, relative to the confirmed 50-Battery transition.
        // The actual route spent at t=0. In the counterfactual that 50 is retained.
        // The adjacent two-GCD windows preserve their observed spacing.
        XaiverQueenForecastSlot[] recorded =
        [
            new(6.936f, 2.50f, 20), new(19.522f, 2.50f, 10), new(29.578f, 2.536f, 20),
            new(32.114f, 2.491f, 20), new(34.605f, 2.50f, 10), new(42.160f, 2.50f, 10),
            new(47.194f, 2.50f, 20), new(54.715f, 2.50f, 10),
            new(72.381f, 2.50f, 10), new(79.901f, 2.50f, 10), new(87.503f, 2.50f, 20),
        ];
        const float liveWildfire = 93.28f;
        var nextBurstGains = recorded.Skip(3).Sum(s => s.Gain);
        var past90Gains = recorded.Skip(6).Sum(s => s.Gain);
        if (nextBurstGains != 110 || past90Gains != 70 ||
            nextBurstGains - recorded[^1].Gain != 90 ||
            !XaiverBatteryPlanner.ShouldDeferEarlyQueenForSlots(4, liveWildfire, 2.5f, recorded, recorded))
            throw new Exception("Deferred 100 transition must beat a 50/then-partial refill and still reach 100.");
        var unchangedOrderSpill = nextBurstGains - 100;
        // A same-order delayed Air Anchor would leave 90. A synthetic legal +10
        // replacement before the confirmed burst-Q debit can fill exactly 100,
        // with the +20 starting the new gauge afterward; never claim the log had
        // a ready combo or a safe post-debit Air Anchor on that original frame.
        if (unchangedOrderSpill != 10 || nextBurstGains - 20 != 90 || nextBurstGains - 20 + 10 != 100 ||
            XaiverBatteryPlanner.ShouldDeferEarlyQueenForSlots(4, liveWildfire, 2.5f, recorded, recorded[..^1]) ||
            XaiverBatteryPlanner.ShouldDeferEarlyQueenForSlots(1, liveWildfire, 2.5f, recorded, recorded))
            throw new Exception("Do not defer for an unreachable refill, ignore residual spill, or alter the opener.");
        var shortWeave = (XaiverQueenForecastSlot[])recorded.Clone();
        shortWeave[2] = shortWeave[2] with { Gcd = 1.5f };
        if (XaiverBatteryPlanner.ShouldDeferEarlyQueenForSlots(4, liveWildfire, 2.5f, recorded, shortWeave))
            throw new Exception("Do not prefer a delayed Queen with no full-size legal candidate weave.");
        var richRoute = (XaiverQueenForecastSlot[])recorded.Clone();
        richRoute[8] = richRoute[8] with { Gain = 20 };
        richRoute[9] = richRoute[9] with { Gain = 20 };
        if (XaiverBatteryPlanner.ShouldDeferEarlyQueenForSlots(4, liveWildfire, 2.5f, richRoute, richRoute))
            throw new Exception("Do not reject a valid 50 + 80 transition pair that also refills to 100.");

        var schedule = new XaiverQueenSchedule();
        for (var i = 0; i < 4; i++)
            schedule.ObserveWildfire(1000 + i * 120_000, 120, verifiedOpener: i == 0);
        var live = new XaiverBatteryInputs(liveWildfire, 2.5f, 1.8f, 3, 33, 3, true, 0, true, 0, 50, 0);
        var window = XaiverBurstWindow.Forecast(liveWildfire, 0);
        var plan = XaiverBatteryPlanner.Forecast(live);
        if (!XaiverBatteryPlanner.ShouldDeferEarlyQueen(schedule, window, live, plan, robotAvailable: true) ||
            XaiverBatteryPlanner.ShouldDeferEarlyQueen(schedule, window, live, plan, robotAvailable: false) ||
            XaiverBatteryPlanner.ShouldDeferEarlyQueen(schedule, window, live with { ChainSawReady = null }, plan, robotAvailable: true) ||
            XaiverBatteryPlanner.ShouldDeferEarlyQueen(schedule, window, live with { DrillReady = float.NaN }, plan, robotAvailable: true))
            throw new Exception("Live projection must take the better route only with an available Queen and known tools.");

        // Verify the actual schedule gate after the held route reaches 100.
        // No next producer is required to spend a capped *first* transition
        // when the strict two-GCD refill fits. Do not bypass any weaker plan.
        var later = XaiverBurstWindow.Forecast(63.70f, 0);
        var strict = new XaiverBatteryPlan(true, 100, 100, 0);
        if (!XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, later, 100, strict) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, later, 90, strict) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, later, 100, strict with { RebuildBattery = 90 }) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, later, 100, strict with { HasForecast = false }) ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, XaiverBurstWindow.Forecast(31, 0), 100, strict))
            throw new Exception("Only a capped transition with a full strict refill can pre-empt a later overflow.");
        schedule.ConfirmQueenSpend(later.Phase);
        if (XaiverBatteryPlanner.AllowsObservedQueenSchedule(schedule, later, 100, strict))
            throw new Exception("A completed transition does not enable a second forecast-only cap release.");

        static (int Spill, int Ending) Replay(XaiverQueenForecastSlot[] slots, int debitAfter)
        {
            int battery = debitAfter < 0 ? 0 : 50;
            int spill = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                battery += slots[i].Gain;
                spill += Math.Max(0, battery - 100);
                battery = Math.Min(100, battery);
                if (i == debitAfter)
                {
                    if (battery != 100) throw new Exception("The delayed transition must have 100 when spent.");
                    battery = 0;
                }
            }
            return (spill, battery);
        }
        if (Replay(recorded, -1) != (60, 100) || Replay(recorded, 2) != (10, 100))
            throw new Exception("Same-order 6→8m replay must leave a residual 10 even after a confirmed 100 debit.");

        // Recorded combo started with Split, then Drill instead of Slug.
        // Only the synthetic path with a preceding Slug can use a 10-Battery
        // finisher here. Air Anchor cannot simply move behind Queen at 90.
        var lastAirAnchorSlot = XaiverBurstWindow.Forecast(liveWildfire - recorded[^1].At, 0);
        if (XaiverBatteryPlanner.PreferExactCombo(lastAirAnchorSlot, 90, comboReady: false) ||
            !XaiverBatteryPlanner.PreferExactCombo(lastAirAnchorSlot, 90, comboReady: true))
            throw new Exception("Do not give the fixed trace a combo finisher it did not have.");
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
