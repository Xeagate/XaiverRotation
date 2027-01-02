using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverPositionalTests
{
    public static void Run()
    {
        foreach (var (job, minimum) in new (uint Job, int Minimum)[]{
            (20,6),(22,50),(30,18),(34,30),(39,70),(41,30),(19,int.MaxValue),(24,int.MaxValue),(0,int.MaxValue)})
            for (var level=1;level<=100;level++)
            for (var context=0;context<32;context++)
                if (XaiverPositionalDisplayPolicy.CanDisplay(job,level,(context&1)==0,(context&2)!=0,
                        (context&4)==0,(context&8)!=0,(context&16)!=0) != (context==0&&level>=minimum))
                    throw new Exception("Persistent positional captions must respect job/level/login/transition/death/PvP, not user action permissions.");
        static string? Forecast(uint job, string prior, int level = 100, bool area = false,
            bool balance = false, int fury = 0, int kazematoi = 0, XaiverEnemyArc arc = XaiverEnemyArc.Rear) =>
            XaiverPositionalForecast.AfterWeaponskill(job, prior, level, area, balance, fury, kazematoi, arc);
        if (Forecast(20, "Rising Raptor") != "Demolish" ||
            Forecast(20, "Twin Snakes", fury: 2) != "Pouncing Coeurl" ||
            Forecast(20, "Twin Snakes", balance: true) is not null ||
            Forecast(20, "True Strike", 29) != "Snap Punch" ||
            Forecast(22, "Heavens' Thrust") != "Fang and Claw" ||
            Forecast(22, "Spiral Blow") != "Chaotic Spring" ||
            Forecast(22, "Fang and Claw") is not null ||
            Forecast(30, "Gust Slash") != "Armor Crush" ||
            Forecast(30, "Gust Slash", kazematoi: 4, arc: XaiverEnemyArc.Flank) != "Aeolian Edge" ||
            Forecast(30, "Gust Slash", area: true) is not null ||
            Forecast(34, "Jinpu") != "Gekko" ||
            Forecast(34, "Shifu", 39) is not null ||
            XaiverPositionalForecast.VerifiedMorph(39, "Executioner's Gallows") != "Executioner's Gallows" ||
            XaiverPositionalForecast.VerifiedMorph(41, "Swiftskin's Coil") != "Swiftskin's Coil" ||
            XaiverPositionalForecast.VerifiedMorph(39, "Swiftskin's Coil") is not null)
            throw new Exception("Only a legal combo lane or explicitly verified positional morph may be forecast.");

        if (XaiverOtherMeleePositionalPolicy.Roots(30, "Trick Attack") != (2258u, 0u) ||
            !XaiverOtherMeleePositionalPolicy.RequiresOwnRecast("Trick Attack") ||
            XaiverOtherMeleePositionalPolicy.RequiresOwnRecast("Aeolian Edge") ||
            XaiverOtherMeleePositionalPolicy.Roots(39, "Executioner's Gallows") != (24383u, 0u) ||
            XaiverOtherMeleePositionalPolicy.Roots(41, "Hindsbane Fang") != (34606u, 34607u) ||
            XaiverOtherMeleePositionalPolicy.Roots(41, "Swiftskin's Coil") != (34622u, 0u) ||
            XaiverOtherMeleePositionalPolicy.Roots(41, "Uncoiled Fury") != (0u, 0u) ||
            XaiverOtherMeleePositionalPolicy.Roots(39, "Aeolian Edge") != (0u, 0u))
            throw new Exception("Manual movement needs an exact job/action root and must respect independent recasts.");

        if (XaiverPositionalForecast.DragoonCurrentPositional(100, "Raiden Thrust", "Spiral Blow") != "Chaotic Spring" ||
            XaiverPositionalForecast.DragoonCurrentPositional(100, "Spiral Blow", "Chaotic Spring") != "Wheeling Thrust" ||
            XaiverPositionalForecast.DragoonCurrentPositional(100, "Chaotic Spring", "Heavens' Thrust") != "Fang and Claw" ||
            XaiverPositionalForecast.DragoonCurrentPositional(100, "Heavens' Thrust", "Fang and Claw") is not null ||
            XaiverPositionalForecast.DragoonCurrentPositional(70, "Disembowel", null) != "Chaos Thrust" ||
            XaiverPositionalForecast.DragoonCurrentPositional(55, "Full Thrust", null) is not null)
            throw new Exception("A fresh Dragoon GCD supersedes a delayed native combo and must respect level sync and neutral finishers.");

        if (!XaiverMonkLivePolicy.CanVerifyCoeurlHandoff("Rising Raptor", false, true, true) ||
            XaiverMonkLivePolicy.CanVerifyCoeurlHandoff("Rising Raptor", true, true, true) ||
            XaiverMonkLivePolicy.CanVerifyCoeurlHandoff("Rising Raptor", false, false, true) ||
            XaiverMonkLivePolicy.CanVerifyCoeurlHandoff("Demolish", false, true, true) ||
            !XaiverMonkLivePolicy.CanConsiderSecondWeave(true, 2.02f, .93f, 0) ||
            XaiverMonkLivePolicy.CanConsiderSecondWeave(true, 2.02f, .85f, 0) ||
            XaiverMonkLivePolicy.CanConsiderSecondWeave(true, 2.02f, 1.05f, .03f) ||
            XaiverMonkLivePolicy.CanConsiderSecondWeave(false, 2.02f, .93f, 0))
            throw new Exception("Monk only confirms its own Coeurl handoff and weaves in a measured, safe GCD window.");
        var monkPosition = new XaiverPositionalHint();
        monkPosition.ConfirmForecast(20, 321, "Demolish", 220, 200);
        if (!monkPosition.HasVerifiedDecision(20, 321, 220) ||
            monkPosition.Read(20, 321, 220) is not ("Demolish", XaiverPositionalNeed.Rear))
            throw new Exception("A native Coeurl handoff must publish rear before the GCD is ready.");
        monkPosition.Observe(20, 321, "Wind's Reply", 230);
        monkPosition.ConfirmForecast(20, 321, "Demolish", 240, 200);
        if (monkPosition.Read(20, 321, 240) is not null)
            throw new Exception("A native forecast never overwrites a newer neutral decision.");
        monkPosition.ConfirmForecast(20, 321, "Pouncing Coeurl", 430, 400);
        if (monkPosition.Read(20, 321, 430) is not ("Pouncing Coeurl", XaiverPositionalNeed.Flank) ||
            monkPosition.Read(20, 322, 430) is not null)
            throw new Exception("The next confirmed form changes direction only for the same target.");

        // PvE advice follows the observed combo, never a stale target or the auto sender's state.
        var manual = new XaiverPositionalHint();
        var automatic = new XaiverPositionalHint();
        manual.Observe(22, 123, Forecast(22, "Spiral Blow"), 3000);
        if (manual.Read(22, 123, 3000) is not ("Chaotic Spring", XaiverPositionalNeed.Rear) ||
            manual.Read(22, 234, 3000) is not null || manual.Read(34, 123, 3000) is not null ||
            automatic.Read(22, 123, 3000) is not null)
            throw new Exception("Manual hint must be private to its own job, target and display mode.");
        manual.Observe(22, 123, Forecast(22, "Fang and Claw"), 3001);
        if (manual.Read(22, 123, 3001) is not null)
            throw new Exception("A non-positional finisher must clear the preceding positional hint.");
        if (Forecast(22, "Disembowel", 50) != "Chaos Thrust" ||
            Forecast(22, "Full Thrust", 56) != "Fang and Claw" ||
            Forecast(34, "Shifu") != "Kasha" ||
            XaiverPositionalForecast.VerifiedMorph(41, "Flanksting Strike") != "Flanksting Strike")
            throw new Exception("Manual preview must keep its synced Dragoon and melee combo routes.");

        if (XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, XaiverPositionalNeed.Rear) != "Rear" ||
            XaiverBossModPositionalPolicy.Goal(true, true, true, false, true, XaiverPositionalNeed.Rear) is not null ||
            XaiverBossModPositionalPolicy.Goal(true, true, false, false, false, XaiverPositionalNeed.Flank) is not null ||
            !XaiverBossModPositionalPolicy.MayWrite("Any", null) ||
            XaiverBossModPositionalPolicy.MayWrite("Rear", null) ||
            XaiverBossModPositionalPolicy.MayRestore("Front", "Rear"))
            throw new Exception("BossMod goal must be PvE opt-in, target-scoped and respect external configuration.");
        if (!XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Flank, XaiverPositionalNeed.Rear) ||
            XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Rear, XaiverPositionalNeed.Rear) ||
            XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Any, XaiverPositionalNeed.Rear) ||
            XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Unknown, XaiverPositionalNeed.Rear) ||
            XaiverBossModPositionalPolicy.MayRequest(false, XaiverEnemyArc.Front, XaiverPositionalNeed.Flank))
            throw new Exception("Without provider geometry, requests must require a positively observed wrong-side, shared target.");

        // The screenshot case: read a valid rear/flank action, but no trusted local arc.
        // Delegate the landing/path decision only; an uncertain arc still does not spend True North.
        foreach (var need in new[] { XaiverPositionalNeed.Rear, XaiverPositionalNeed.Flank })
        {
            if (!XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Unknown, need, allowProviderGeometry: true) ||
                XaiverBossModPositionalPolicy.MayRequest(false, XaiverEnemyArc.Unknown, need, allowProviderGeometry: true) ||
                XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Any, need, allowProviderGeometry: true) ||
                XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Unknown, need))
                throw new Exception("A current target with finite geometry may ask the provider to resolve its arc, without auto-using True North.");
        }
        if (!XaiverBossModPositionalPolicy.HasUsableGeometry(new(1, 0, 1), Vector3.Zero, 0) ||
            XaiverBossModPositionalPolicy.HasUsableGeometry(Vector3.Zero, Vector3.Zero, 0) ||
            XaiverBossModPositionalPolicy.HasUsableGeometry(new(float.NaN, 0, 1), Vector3.Zero, 0) ||
            XaiverBossModPositionalPolicy.HasUsableGeometry(new(1, 0, 1), Vector3.Zero, float.NaN))
            throw new Exception("Never delegate movement using overlapping or invalid world geometry.");

        var firstPick = new XaiverAutoTargetSync();
        if (firstPick.TryTakeVisibleSelection(true, false, false, 12, 5))
            throw new Exception("Manual mode cannot select a target automatically.");
        firstPick.ModeChanged(true, 5);
        if (firstPick.TryTakeVisibleSelection(false, false, false, 12, 5) ||
            firstPick.TryTakeVisibleSelection(true, true, false, 12, 5) ||
            firstPick.TryTakeVisibleSelection(true, false, true, 12, 5) ||
            firstPick.TryTakeVisibleSelection(true, false, false, 0, 5) ||
            !firstPick.Pending || !firstPick.TryTakeVisibleSelection(true, false, false, 12, 5) ||
            firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 12, 5) ||
            firstPick.TryTakeVisibleSelection(true, false, false, 13, 0))
            throw new Exception("Exactly one startup pick, even if the write is rejected or the selected target dies.");
        firstPick.ModeChanged(true, 12);
        if (firstPick.TryTakeVisibleSelection(true, false, false, 12, 12) || firstPick.Pending)
            throw new Exception("A matching initial selection also consumes the only pick.");
        firstPick.ModeChanged(true, 5);
        firstPick.ObserveSelected(0);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 12, 0))
            throw new Exception("A player clearing or changing selection before the scan wins.");
        firstPick.ModeChanged(true, 0);
        firstPick.ObserveSelected(33);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 12, 33))
            throw new Exception("Do not override a target acquired after Auto was selected.");
        firstPick.ModeChanged(true, 33);
        if (!firstPick.TryTakeVisibleSelection(true, false, false, 12, 33))
            throw new Exception("Re-entering Auto offers one new startup pick.");

        // Auto mode preserves eligible visible selection. A known loss (death,
        // despawn, no longer targetable, or native maximum-range exit) grants
        // exactly one replacement, regardless of whether the client clears it.
        firstPick.ModeChanged(true, 50);
        firstPick.ObserveSelected(50, eligible: true);
        if (firstPick.Pending || firstPick.PreviouslyEligibleSelection != 50 ||
            firstPick.TryTakeVisibleSelection(true, false, false, 51, 50))
            throw new Exception("Auto must not overwrite an eligible visible enemy.");
        firstPick.ObserveSelected(50, eligible: false);
        if (firstPick.Pending || firstPick.PreviouslyEligibleSelection != 50)
            throw new Exception("Unknown loss or a transient eligibility check cannot grant a hard-target write.");
        firstPick.ObserveSelected(50, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (!firstPick.Pending || firstPick.PreviouslyEligibleSelection != 0 ||
            firstPick.TryTakeVisibleSelection(false, false, false, 51, 50) ||
            firstPick.TryTakeVisibleSelection(true, true, false, 51, 50) ||
            firstPick.TryTakeVisibleSelection(true, false, true, 51, 50) ||
            firstPick.TryTakeVisibleSelection(true, false, false, 0, 50) ||
            !firstPick.TryTakeVisibleSelection(true, false, false, 51, 50) ||
            firstPick.Pending)
            throw new Exception("One observed lost-selection receipt may wait for a legal engagement, then writes once.");
        firstPick.ObserveSelected(50, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        firstPick.ObserveSelected(0, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 51, 0))
            throw new Exception("A rejected replacement may not rearm continuously or after the previous selection clears.");
        firstPick.ObserveSelected(51, eligible: true);
        firstPick.ObserveSelected(0, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (!firstPick.TryTakeVisibleSelection(true, false, false, 52, 0))
            throw new Exception("Native confirmed loss plus direct client clear supports the next pack.");
        firstPick.ObserveSelected(52, eligible: true);
        firstPick.ObserveSelected(52, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        firstPick.ObserveSelected(0);
        if (!firstPick.TryTakeVisibleSelection(true, false, false, 53, 0))
            throw new Exception("An already confirmed receipt survives the same lost NPC being cleared.");
        firstPick.ObserveSelected(53, eligible: true);
        firstPick.ObserveSelected(53, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        firstPick.ObserveSelected(53, eligible: true);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 54, 53))
            throw new Exception("Returning into range before the replacement must preserve the current target.");
        firstPick.ObserveSelected(0);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 54, 0))
            throw new Exception("Manual clear with no confirmed loss must not be overwritten.");
        firstPick.ObserveSelected(54, eligible: true);
        firstPick.ObserveSelected(54, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (firstPick.TryTakeVisibleSelection(true, false, false, 55, 56) || firstPick.Pending)
            throw new Exception("A newer manual selection wins even between scan and submission.");
        // A range receipt is valid while the old enemy remains selected;
        // a clear of that still-live distant enemy is the player's decision.
        firstPick.ObserveSelected(70, eligible: true);
        firstPick.ObserveSelected(70, previousLoss: XaiverAutoTargetLoss.Range);
        firstPick.ObserveSelected(0);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 71, 0))
            throw new Exception("Manual clear cancels even an already pending range-only receipt.");
        firstPick.ObserveSelected(72, eligible: true);
        firstPick.ObserveSelected(72, previousLoss: XaiverAutoTargetLoss.Range);
        if (firstPick.TryTakeVisibleSelection(true, false, false, 73, 0) || firstPick.Pending)
            throw new Exception("Manual clear during selection commit also cancels range loss.");
        firstPick.ObserveSelected(74, eligible: true);
        firstPick.ObserveSelected(74, previousLoss: XaiverAutoTargetLoss.Range);
        firstPick.ObserveSelected(0, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (!firstPick.TryTakeVisibleSelection(true, false, false, 75, 0))
            throw new Exception("Range receipt can survive clear only if native unavailability was later proved.");
        firstPick.ObserveSelected(76, eligible: true);
        firstPick.ObserveSelected(76, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        firstPick.ObserveSelected(76, previousLoss: XaiverAutoTargetLoss.Range);
        firstPick.ObserveSelected(0);
        if (firstPick.Pending)
            throw new Exception("Previously unavailable but now live distant selection may not retain old native evidence.");

        firstPick.ModeChanged(true, 60, allowInitialSelection: false);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 61, 60))
            throw new Exception("Timeline restart cannot grant an extra startup pick.");
        firstPick.ObserveSelected(60, eligible: true);
        firstPick.ObserveSelected(60, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (!firstPick.TryTakeVisibleSelection(true, false, false, 61, 60))
            throw new Exception("Timeline restart still observes later genuine invalidation after ownership has ended.");
        firstPick.ModeChanged(false, 61);
        firstPick.ObserveSelected(61, eligible: true);
        firstPick.ObserveSelected(61, previousLoss: XaiverAutoTargetLoss.NativeUnavailable);
        if (firstPick.Pending || firstPick.TryTakeVisibleSelection(true, false, false, 62, 61))
            throw new Exception("Manual mode cannot request startup or replacement writes.");

        if (!XaiverAutoTargetSync.MayResolveWithoutSelection(true, true, false, false, false) ||
            XaiverAutoTargetSync.MayResolveWithoutSelection(false, true, false, false, false) ||
            XaiverAutoTargetSync.MayResolveWithoutSelection(true, false, false, false, false) ||
            XaiverAutoTargetSync.MayResolveWithoutSelection(true, true, true, false, false) ||
            XaiverAutoTargetSync.MayResolveWithoutSelection(true, true, false, true, false) ||
            XaiverAutoTargetSync.MayResolveWithoutSelection(true, true, false, false, true))
            throw new Exception("Only live Auto can use a soft enemy when the player lacks an eligible selection.");

        // Model it 30 ms after checking target 123's back. A switch to a new
        // target or new side needs a freshly checked path during this GCD.
        if (XaiverBossModPositionalPolicy.MayPollGoal(1030, 0, 1120, 123, "Rear", 123, "Rear") ||
            !XaiverBossModPositionalPolicy.MayPollGoal(1030, 0, 1120, 123, "Rear", 124, "Rear") ||
            !XaiverBossModPositionalPolicy.MayPollGoal(1030, 0, 1120, 123, "Rear", 123, "Flank") ||
            !XaiverBossModPositionalPolicy.MayPollGoal(1120, 0, 1120, 123, "Rear", 123, "Rear") ||
            XaiverBossModPositionalPolicy.MayPollGoal(1120, 2000, 1120, 123, "Rear", 124, "Flank"))
            throw new Exception("Target and side changes get fresh polls, but an offline provider retains global backoff.");

        if (!XaiverBossModPositionalPolicy.WaitForMovement(true, true, true, 300, 649) ||
            XaiverBossModPositionalPolicy.WaitForMovement(true, true, true, 300, 650) ||
            XaiverBossModPositionalPolicy.WaitForMovement(true, false, true, 300, 0) ||
            !XaiverBossModPositionalPolicy.WaitForMovement(true, true, false, 349, 0) ||
            XaiverBossModPositionalPolicy.WaitForMovement(true, true, false, 350, 0) ||
            XaiverBossModPositionalPolicy.WaitForMovement(false, true, true, 0, 0) ||
            !XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, true, false, true) ||
            XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, false, false, true) ||
            XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, true, true, true) ||
            XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, true, false, false))
            throw new Exception("Walk first, release when correct, use native True North only after the wait and only when eligible.");

        if (XaiverPositionalForecast.DragoonPositionalRow(Forecast(22, "Spiral Blow")) != 25772 ||
            XaiverPositionalForecast.DragoonPositionalRow(Forecast(22, "Chaotic Spring")) != 3556 ||
            XaiverPositionalForecast.DragoonPositionalRow(Forecast(22, "Disembowel", 50)) != 88 ||
            XaiverPositionalForecast.DragoonPositionalRow(Forecast(22, "Heavens' Thrust")) != 3554 ||
            XaiverPositionalForecast.DragoonPositionalRow("Drakesbane") != 0 ||
            !XaiverBossModPositionalPolicy.ExplainNoGoal(true, XaiverEnemyArc.Unknown, XaiverPositionalNeed.Rear).Contains("需要背面") ||
            !XaiverBossModPositionalPolicy.ExplainNoGoal(true, XaiverEnemyArc.Rear, XaiverPositionalNeed.Rear).Contains("正確的背面"))
            throw new Exception("Dragoon native combo fallback must preserve each rear and flank action and explain blocked routes.");

        if (XaiverPositionalForecast.NinjaRearPositionalRow("Aeolian Edge") != 2255 ||
            XaiverPositionalForecast.NinjaRearPositionalRow("Trick Attack") != 2258 ||
            XaiverPositionalForecast.NinjaRearPositionalRow("Armor Crush") != 0 ||
            XaiverPositionalForecast.NinjaRearPositionalRow("Kunai's Bane") != 0 ||
            XaiverPositionalForecast.NinjaRearPositionalRow(null) != 0)
            throw new Exception("Ninja early movement must only forward known rear PvE action rows.");

        if (XaiverPositionalForecast.ViperRearPositionalRow("Hindsting Strike") != 34612 ||
            XaiverPositionalForecast.ViperRearPositionalRow("Hindsbane Fang") != 34613 ||
            XaiverPositionalForecast.ViperRearPositionalRow("Swiftskin's Coil") != 34622 ||
            XaiverPositionalForecast.ViperRearPositionalRow("Hunter's Coil") != 0 ||
            XaiverPositionalForecast.ViperRearPositionalRow("Flanksting Strike") != 0 ||
            XaiverPositionalForecast.ViperRearPositionalRow(null) != 0)
            throw new Exception("Viper dummy rear recovery must never treat a flank or unknown skill as rear.");

        var origin = Vector3.Zero;
        var front = new Vector3(0, 0, 2);
        if (XaiverPositionalNavFallback.ProviderHeadStart(0) != 120 ||
            XaiverPositionalNavFallback.ProviderHeadStart(.5) != 620 ||
            XaiverPositionalNavFallback.ProviderHeadStart(.0001) != 121 ||
            XaiverPositionalNavFallback.ProviderHeadStart(2) != 2120 ||
            XaiverPositionalNavFallback.ProviderHeadStart(-1) is not null ||
            XaiverPositionalNavFallback.ProviderHeadStart(2.1) is not null ||
            XaiverPositionalNavFallback.ProviderHeadStart(double.NaN) is not null)
            throw new Exception("Fallback must honor the native reaction delay, conservatively rounded, or stay disabled on invalid settings.");
        var flankDestination = XaiverPositionalNavFallback.Destination(front, origin, 0, 0.8f, XaiverPositionalNeed.Flank);
        var rearDestination = XaiverPositionalNavFallback.Destination(front, origin, 0, 0.8f, XaiverPositionalNeed.Rear);
        if (flankDestination is not { } f || rearDestination is not { } r ||
            XaiverPositional.Classify(new(f.X, f.Z), 0, true, false) != XaiverEnemyArc.Flank ||
            XaiverPositional.Classify(new(r.X, r.Z), 0, true, false) != XaiverEnemyArc.Rear ||
            XaiverPositionalNavFallback.Destination(new(0, 0, 9), origin, 0, .8f, XaiverPositionalNeed.Rear) is not null ||
            XaiverPositionalNavFallback.Destination(r, origin, 0, .8f, XaiverPositionalNeed.Rear) is not null)
            throw new Exception("Vnav fallback must aim for the requested directional arc without chasing distant targets.");
        Vector3[] path = [new(2, 0, 1), new(2, 0, -1), r];
        if (!XaiverPositionalNavFallback.Validate(front, origin, .8f, r, path, _ => true, 0, XaiverPositionalNeed.Rear) ||
            XaiverPositionalNavFallback.Validate(front, origin, .8f, r, [origin, r], _ => true, 0, XaiverPositionalNeed.Rear) ||
            XaiverPositionalNavFallback.Validate(front, origin, .8f, r, path, p => p.Z >= 0, 0, XaiverPositionalNeed.Rear) ||
            XaiverPositionalNavFallback.Validate(front, origin, .8f, r, [new(3, 1.1f, 0), r], _ => true, 0, XaiverPositionalNeed.Rear) ||
            !XaiverPositionalNavFallback.OwnsSuffix(path, [path[1], r]) ||
            XaiverPositionalNavFallback.OwnsSuffix(path, [origin, r]))
            throw new Exception("Vnav fallback must reject unsafe intermediate points and never stop a foreign route.");

        if (XaiverBmrPositionalGeometry.Score(new(0, -2), 0, XaiverPositionalNeed.Rear, .8f) != 2 ||
            XaiverBmrPositionalGeometry.Score(new(-2, 0), 0, XaiverPositionalNeed.Flank, .8f) != 2 ||
            XaiverBmrPositionalGeometry.Score(new(2, 0), MathF.PI / 2, XaiverPositionalNeed.Flank, .8f) != 1 ||
            XaiverBmrPositionalGeometry.Score(new(1, -1), 0, XaiverPositionalNeed.Rear, .8f) != 1 ||
            XaiverBmrPositionalGeometry.Score(new(1, -1.1f), 0, XaiverPositionalNeed.Rear, .8f, cushion: .5f) != 1 ||
            XaiverBmrPositionalGeometry.Score(new(0, -4), 0, XaiverPositionalNeed.Rear, .8f) != 0)
            throw new Exception("Ported BMR geometry must honor facing, reach, angular border and landing cushion.");

        var dummySideRoute = XaiverDummyRoutePlanner.Plan(front, origin, 0, .8f, XaiverPositionalNeed.Flank,
            p => p, (a, b) => b.X <= .05f);
        var dummyRearRoute = XaiverDummyRoutePlanner.Plan(front, origin, 0, .8f, XaiverPositionalNeed.Rear,
            p => p, (a, b) => b.X >= -.05f);
        if (dummySideRoute is not { } ds || ds.Points[^1].X >= 0 ||
            dummyRearRoute is not { } dr || dr.Points[^1].Z >= 0 || dr.Length > 8 ||
            XaiverDummyRoutePlanner.Plan(front, origin, 0, .8f, XaiverPositionalNeed.Rear,
                _ => null, (a, b) => true) is not null ||
            XaiverDummyRoutePlanner.Plan(front, origin, 0, .8f, XaiverPositionalNeed.Rear,
                p => p + new Vector3(0, .4f, 0), (a, b) => true) is not null ||
            XaiverDummyRoutePlanner.Plan(front, origin, 0, .8f, XaiverPositionalNeed.Flank,
                p => p, (a, b) => false) is not null ||
            XaiverDummyRoutePlanner.Plan(new(0, 0, 6), origin, 0, .8f, XaiverPositionalNeed.Rear,
                p => p, (a, b) => true) is not null)
            throw new Exception("The local planner must try the clear side, avoid obstacles and gaps, and never chase.");

        // Independent job/target cases for the movement path and the True North fallback.
        (uint Job, string Action, XaiverEnemyArc Correct, string Goal)[] movementCases =
        [
            (20, "Demolish", XaiverEnemyArc.Rear, "Rear"),
            (22, "Chaotic Spring", XaiverEnemyArc.Rear, "Rear"),
            (22, "Wheeling Thrust", XaiverEnemyArc.Rear, "Rear"),
            (22, "Fang and Claw", XaiverEnemyArc.Flank, "Flank"),
            (30, "Armor Crush", XaiverEnemyArc.Flank, "Flank"),
            (34, "Gekko", XaiverEnemyArc.Rear, "Rear"),
            (39, "Executioner's Gibbet", XaiverEnemyArc.Flank, "Flank"),
            (41, "Swiftskin's Coil", XaiverEnemyArc.Rear, "Rear"),
        ];
        foreach (var (job, action, correct, goal) in movementCases)
        {
            automatic.Observe(job, 123, action, 9000);
            var need = automatic.Read(job, 123, 9000)?.Required ?? XaiverPositionalNeed.None;
            if (!XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Front, need) ||
                XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, need) != goal ||
                XaiverBossModPositionalPolicy.MayRequest(true, correct, need) ||
                XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Any, need) ||
                XaiverBossModPositionalPolicy.MayRequest(false, XaiverEnemyArc.Front, need) ||
                automatic.Read(job, 456, 9000) is not null)
                throw new Exception($"Invalid AI positional request for {job}: {action}.");
        }

        // Compare the entire positional catalogue, not just a few example actions.
        uint[] flank = [56, 3554, 3563, 7482, 24382, 34610, 34611, 34621, 36947, 36970];
        uint[] rear = [66, 88, 2255, 2258, 3556, 7481, 24383, 25772, 34612, 34613, 34622, 36971];
        if (flank.Any(row => XaiverPositional.ForAction(XaiverPveActionIdentity.Key(row)) != XaiverPositionalNeed.Flank) ||
            rear.Any(row => XaiverPositional.ForAction(XaiverPveActionIdentity.Key(row)) != XaiverPositionalNeed.Rear) ||
            XaiverPositional.ForAction(XaiverPveActionIdentity.Key(36952)) != XaiverPositionalNeed.None ||
            XaiverPositional.ForAction(XaiverPveActionIdentity.Key(36958)) != XaiverPositionalNeed.None)
            throw new Exception("All 22 positional rows and neutral finishers must retain their exact directions.");
        if (XaiverPositionalForecast.SamuraiMeikyo(100, true, false, 15, 15, XaiverEnemyArc.Unknown) != "Kasha" ||
            XaiverPositionalForecast.SamuraiMeikyo(100, false, true, 15, 15, XaiverEnemyArc.Flank) != "Gekko" ||
            XaiverPositionalForecast.SamuraiMeikyo(100, true, true, 15, 15, XaiverEnemyArc.Rear) is not null ||
            XaiverPositionalForecast.ViperFinisher("Flanksting Strike", "Hindsting Strike", false, false, XaiverEnemyArc.Rear) != "Hindsting Strike" ||
            XaiverPositionalForecast.ViperFinisher("Flanksting Strike", "Hindsting Strike", true, false, XaiverEnemyArc.Rear) != "Flanksting Strike" ||
            XaiverPositionalForecast.ViperFinisher("Wrong row", "Hindsbane Fang", false, false, XaiverEnemyArc.Front) != "Hindsbane Fang")
            throw new Exception("Hand-play previews should resolve verified Viper lanes and Meikyo without invented directions.");
        manual.Observe(22, 123, "Drakesbane", 3100);
        if (!manual.HasVerifiedDecision(22, 123, 3150) || manual.Read(22, 123, 3150) is not null ||
            manual.HasVerifiedDecision(22, 234, 3150) || manual.HasVerifiedDecision(22, 123, 8000))
            throw new Exception("A verified neutral action suppresses a speculative display only for its current job and target.");

        var nonPositional = new XaiverPositionalHint();
        foreach (uint job in new uint[] { 20, 22, 30, 34, 39, 41 })
        {
            nonPositional.Observe(job, 123, null, 3200); // Explicit reserved/unsafe GCD.
            nonPositional.Forecast(job, 123, "Wheeling Thrust", 3201, 3200);
            nonPositional.InvalidateDecision(job, 456);
            if (!nonPositional.HasVerifiedDecision(job, 123, 3201) || nonPositional.Read(job, 123, 3201) is not null)
                throw new Exception("An explicit blocked decision must suppress forecasts for the same target.");
            nonPositional.InvalidateDecision(job, 123); // Live poll could no longer choose a valid GCD.
            if (nonPositional.HasVerifiedDecision(job, 123, 3202))
                throw new Exception("A missing live candidate must not suppress native positional recovery.");
            nonPositional.Forecast(job, 123, "Wheeling Thrust", 3202, 3200);
            nonPositional.InvalidateDecision(job, 123);
            if (nonPositional.HasVerifiedDecision(job, 123, 3203) ||
                nonPositional.Read(job, 123, 3203)?.Required != XaiverPositionalNeed.Rear)
                throw new Exception("The advisory hint is not movement authority and can survive an unknown poll.");
            nonPositional.Observe(job, 123, "Wheeling Thrust", 3203);
            nonPositional.InvalidateDecision(job, 123);
            if (nonPositional.Read(job, 123, 3203) is not null)
                throw new Exception("Unverifiable old movement direction must be cleared.");
        }

        if (!XaiverPositional.PreferNinjaArmorCrush(0, XaiverEnemyArc.Rear) ||
            !XaiverPositional.PreferNinjaArmorCrush(3, XaiverEnemyArc.Flank) ||
            XaiverPositional.PreferNinjaArmorCrush(4, XaiverEnemyArc.Flank) ||
            XaiverPositional.PreferNinjaArmorCrush(2, XaiverEnemyArc.Rear))
            throw new Exception("Ninja must preserve Kazematoi while taking a legal flank.");
        if (XaiverPositional.Classify(new(0, 3), 0, true, false) != XaiverEnemyArc.Front ||
            XaiverPositional.Classify(new(0, -3), 0, true, false) != XaiverEnemyArc.Rear ||
            XaiverPositional.Classify(new(3, 0), 0, true, false) != XaiverEnemyArc.Flank ||
            XaiverPositional.Classify(new(-3, 0), 0, true, false) != XaiverEnemyArc.Flank ||
            XaiverPositional.Classify(new(3, 0), MathF.PI / 2, true, false) != XaiverEnemyArc.Front ||
            XaiverPositional.Classify(new(-3, 0), MathF.PI / 2, true, false) != XaiverEnemyArc.Rear)
            throw new Exception("Positionals must use the enemy's facing, with both left/right flanks recognized.");
        if (XaiverPositional.Classify(new(1, 1), 0, true, false) != XaiverEnemyArc.Unknown ||
            XaiverPositional.Classify(Vector2.Zero, 0, true, false) != XaiverEnemyArc.Unknown ||
            XaiverPositional.Classify(new(1, 0), float.NaN, true, false) != XaiverEnemyArc.Unknown ||
            XaiverPositional.Classify(new(1, 0), 0, null, false) != XaiverEnemyArc.Unknown ||
            XaiverPositional.Classify(new(1, 0), 0, false, false) != XaiverEnemyArc.Any ||
            XaiverPositional.Classify(new(1, 0), 0, true, true) != XaiverEnemyArc.Any)
            throw new Exception("Boundaries, missing/invalid data, and positional bypass must be distinguished.");
        if (!XaiverPositional.MayUseTrueNorthInWindow(0, 1.10f, true, 0) ||
            XaiverPositional.MayUseTrueNorthInWindow(1, 1.10f, true, 0) ||
            XaiverPositional.MayUseTrueNorthInWindow(0, .8f, true, 0) ||
            XaiverPositional.MayUseTrueNorthInWindow(0, 1.1f, true, .05f) ||
            XaiverPositional.MayUseTrueNorthInWindow(0, 1.9f, false, 0) ||
            !XaiverPositional.MayUseTrueNorthInWindow(0, 1.5f, false, 0) ||
            !XaiverPositional.MayUseTrueNorthInWindow(1, 1.1f, false, 0) ||
            !XaiverPositional.MayUseTrueNorthInWindow(0, 1.9f, false, 0, beforeAbility: true) ||
            XaiverPositional.MayUseTrueNorthInWindow(0, 1.9f, true, 0, beforeAbility: true))
            throw new Exception("True North should use the safe final slot, including a short GCD's only slot.");
        if (XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Unknown, XaiverPositionalNeed.Flank) ||
            XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Any, XaiverPositionalNeed.Flank) ||
            XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Rear, XaiverPositionalNeed.Rear) ||
            XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Front, XaiverPositionalNeed.None) ||
            !XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Front, XaiverPositionalNeed.Rear) ||
            !XaiverPositional.NeedsTrueNorth(XaiverEnemyArc.Rear, XaiverPositionalNeed.Flank) ||
            XaiverPositional.ForAction("Kunai's Bane") != XaiverPositionalNeed.None ||
            XaiverPositional.ForAction("Executioner's Gallows") != XaiverPositionalNeed.Rear ||
            XaiverPositional.ForAction("Pouncing Coeurl") != XaiverPositionalNeed.Flank)
            throw new Exception("Only a confidently missed positional on a verified action may request True North.");
    }
}
