using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMachinistLivePolicyTests
{
    public static void Run()
    {
        static bool Reserve(float? recast, float remaining, int used = 1, bool legal = true,
            bool shortCycle = false, bool eligible = true) =>
            XaiverMachinistLivePolicy.ReserveImminentWildfireWeave(recast, remaining, used, legal, shortCycle, eligible);
        if (!Reserve(.20f, 1.45f) || !Reserve(.20f, 1.45f, 0) ||
            Reserve(.20f, 2.40f, 0) || Reserve(.50f, 1.35f) ||
            Reserve(0, 1.45f) || Reserve(null, 1.45f) || Reserve(float.NaN, 1.45f) ||
            Reserve(.2f, float.NaN) || Reserve(.2f, 1.45f, 2) ||
            Reserve(.2f, 1.45f, legal: false) || Reserve(.2f, 1.45f, shortCycle: true) ||
            Reserve(.2f, 1.45f, eligible: false))
            throw new Exception("Reserve only a verifiably feasible final ordinary weave for near-ready Wildfire.");

        foreach (var action in new uint[] { 2872, 16500, 25788, 36981 })
        {
            if (XaiverMachinistActionRows.WouldOverflowBattery(80, action, 0, 0) ||
                !XaiverMachinistActionRows.WouldOverflowBattery(90, action, 0, 0) ||
                !XaiverMachinistActionRows.WouldOverflowBattery(100, action, 0, 0) ||
                XaiverMachinistActionRows.WouldOverflowBattery(0, action, 0, 0))
                throw new Exception("A confirmed +20 producer must wait for room on the observed gauge; exactly 100 is legal.");
        }
        foreach (var pair in new (uint Action, uint Prev)[] { (2873, 2868), (2873, 7412), (7413, 7412) })
        {
            if (XaiverMachinistActionRows.WouldOverflowBattery(90, pair.Action, 10, pair.Prev) ||
                !XaiverMachinistActionRows.WouldOverflowBattery(100, pair.Action, 10, pair.Prev) ||
                XaiverMachinistActionRows.WouldOverflowBattery(100, pair.Action, 0, pair.Prev) ||
                XaiverMachinistActionRows.WouldOverflowBattery(100, pair.Action, 10, 2866))
                throw new Exception("Only an active, matching Clean Shot combo grants +10 Battery.");
        }
        foreach (var action in new uint[] { 16498, 36978, 17209, 16501, 2878, 36982 })
        {
            if (XaiverMachinistActionRows.WouldOverflowBattery(100, action, 0, 0))
                throw new Exception("The Battery guard must not suppress Drill, Overheat, Queen, Wildfire or Full Metal.");
        }

        // A pending Queen must never be credited. When she is already on the field
        // or explicitly disabled, spending via the legal producer is preferable to
        // freezing native combo/heat progress for an impossible battery debit.
        foreach (uint row in new uint[]{2872,16500,25788,36981,2873,7413,16498,2878,17209})
        foreach (int battery in new[]{0,80,90,100})
        foreach (bool knownUnavailable in new[]{false,true})
        foreach (bool pending in new[]{false,true})
        foreach (bool combo in new[]{false,true})
        {
            var timer=combo?10f:0f;
            uint prev=combo?7412u:0u;
            var overflow = XaiverMachinistActionRows.WouldOverflowBattery(battery,row,timer,prev);
            var expected=overflow && (!knownUnavailable||pending);
            if(XaiverMachinistActionRows.ShouldBlockBatteryProducer(battery,row,timer,prev,knownUnavailable,pending)!=expected)
                throw new Exception($"MCH battery deadlock or false Queen debit: {row}/{battery}/{knownUnavailable}/{pending}/{combo}");
        }
        foreach(bool early in new[]{false,true})
        foreach(bool excavator in new[]{false,true})
        foreach(bool metal in new[]{false,true})
            if(XaiverMachinistLivePolicy.ReserveCommittedGcdForNativeReady(early,excavator,metal)!=(early&&(excavator||metal)))
                throw new Exception("MCH ordinary queue must not steal an exact committed nonqueueable native morph");
        Console.WriteLine("PASS: 288 battery hard-block/receipt/producer combinations and 8 MCH committed morph reservations.");

        // Same shape as the missed transition: 90 now; the refill reaches 100
        // only after the usual two-GCD cutoff, but still leaves a legal weave.
        var transition = new XaiverQueenSchedule();
        transition.ObserveWildfire(1_000, 120, true);
        var transitionWindow = XaiverBurstWindow.Forecast(59, 0);
        var transitionInput = new XaiverBatteryInputs(59, 2.5f, 0, 15, null, null, false, 0, true, 0, 90, 0);
        var lateRefill = XaiverBatteryPlanner.Forecast(transitionInput);
        if (lateRefill.CanRebuild || lateRefill.RebuildBeforeBurstWeave != 100 ||
            XaiverBatteryPlanner.AllowsObservedQueenSchedule(transition, transitionWindow, 90, lateRefill))
            throw new Exception("Late refill must not manufacture an unconfirmed opener.");
        transition.ConfirmQueenSpend(XaiverBurstPhase.Active, opening60: true);
        if (!XaiverBatteryPlanner.AllowsObservedQueenSchedule(transition, transitionWindow, 90, lateRefill) ||
            XaiverBatteryPlanner.CanUseFirstTransitionQueen(transition, transitionWindow, 80, lateRefill) ||
            XaiverBatteryPlanner.CanUseFirstTransitionQueen(transition, transitionWindow, 90,
                XaiverBatteryPlanner.Forecast(transitionInput with { NextBurstSeconds = 55.5f })))
            throw new Exception("Only a confirmed first 90 Battery Queen with room to refill and weave may use the late path.");
        transition.ConfirmQueenSpend(XaiverBurstPhase.Building);
        if (XaiverBatteryPlanner.CanUseFirstTransitionQueen(transition, transitionWindow, 90, lateRefill))
            throw new Exception("Do not repeat the first transition Queen.");

        static bool Prepare(long? remaining, int level = 100, bool area = false, bool fighting = false,
            bool accepted = false, bool hasBuff = false) =>
            XaiverMachinistLivePolicy.CanPrepareCountdownReassemble(remaining, level, area, fighting, accepted, hasBuff);
        if (Prepare(null) || Prepare(0) || Prepare(5001) || !Prepare(5000) || !Prepare(4749) ||
            !Prepare(5000, level: 99) || !Prepare(5000, level: 10) || Prepare(5000, level: 9) || Prepare(5000, area: true) || Prepare(5000, fighting: true) ||
            Prepare(5000, accepted: true) || Prepare(5000, hasBuff: true))
            throw new Exception("Standard Reassemble can prepare once starting at 5.0s, only during an observed countdown.");

        static long? Read(bool active, bool showing, uint addon, uint owner, float remaining, float previous) =>
            XaiverMachinistLivePolicy.ReadMachinistCountdown(active, showing, addon, owner, remaining, previous);
        if (Read(true, false, 0, 0, 5, 5) != 5000 || Read(false, true, 1, 2, 4.75f, 5.2f) != 4750 ||
            Read(false, true, 1, 2, 5, 5) != null || Read(false, true, 1, 0, 4, 5) != null ||
            Read(false, false, 1, 2, 4, 5) != null || Read(true, true, 1, 2, float.NaN, 5) != null ||
            Read(false, true, 1, 2, 4, 10) != null || Read(true, true, 1, 2, 0, 1) != null)
            throw new Exception("Use only valid, observed game countdowns; never guess from opening a dialog.");

        // The client's previous field can lag at ten seconds. Two decreasing
        // native samples with the same countdown identity still prove 5.0 seconds.
        var moving = new XaiverMovingCountdown();
        if (moving.Observe(true, 3, 9, 5.2f, 100) is not null ||
            moving.Observe(true, 3, 9, 5f, 300) != 5000 ||
            moving.Observe(true, 3, 9, 5f, 800) is not null ||
            moving.Observe(true, 3, 8, 4.8f, 900) is not null ||
            moving.Observe(false, 3, 8, 4.7f, 1000) is not null ||
            moving.Observe(true, 3, 8, 4.7f, 1050) is not null)
            throw new Exception("A countdown needs actual fresh motion from the same native addon and initiator.");
        var latePersonalClock = XaiverBurstWindow.Forecast(100, 0);
        if (!XaiverMachinistLivePolicy.IsConfirmedFullQueenWindow(latePersonalClock, 100, 14) ||
            XaiverMachinistLivePolicy.IsConfirmedFullQueenWindow(latePersonalClock, 100, 0) ||
            XaiverMachinistLivePolicy.IsConfirmedFullQueenWindow(latePersonalClock, 90, 14) ||
            XaiverMachinistLivePolicy.IsConfirmedFullQueenWindow(XaiverBurstWindow.Forecast(65, 0), 100, 14))
            throw new Exception("Honor the actual buff near burst without spending a partial or unrelated mid-cycle Queen.");

        var pull = new XaiverMachinistCountdownState();
        bool Tick(long? remaining, int charges = 2, bool buff = false)
        {
            pull.Observe(remaining, charges, buff);
            return Prepare(remaining, accepted: pull.Consumed, hasBuff: buff);
        }
        if (Tick(5100) || !Tick(5000)) throw new Exception("Normal countdown must prepare on the five-second crossing.");
        pull.MarkSubmitted();
        if (Tick(4900, 1) || !pull.AutoSubmitted) throw new Exception("An accepted cast cannot repeat.");
        Tick(null);
        if (Tick(5200) || !Tick(4800)) throw new Exception("The five-second crossing may be skipped between samples.");
        pull.MarkSubmitted();
        if (Tick(2000, 1)) throw new Exception("The same countdown cannot consume the second charge.");
        Tick(null);
        if (Tick(10000, 1) || !Tick(5000, 1))
            throw new Exception("A new countdown may use a remaining charge after cancellation.");
        Tick(null);
        Tick(7000, 2);
        if (Tick(4900, 1) || Tick(4500, 1, true) || pull.AutoSubmitted)
            throw new Exception("A manually consumed charge must suppress auto without taking credit for the send.");
        Tick(10000, 1);
        if (!Tick(4800, 1) || pull.AutoSubmitted)
            throw new Exception("An observed countdown restart resets the previous manual suppression.");
        Tick(null);
        if (Tick(5200, 1, true) || Tick(5000, 1) || pull.AutoSubmitted)
            throw new Exception("An already active Reassemble buff must never be followed by a second automatic use.");

        if (!XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(0.4f, 0.8f) ||
            !XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(0.8f, 0.8f) ||
            XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(0.81f, 0.8f) ||
            XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(null, 0.8f) ||
            XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(0f, 0.8f) ||
            XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(0.4f, 0f) ||
            XaiverMachinistLivePolicy.ChargedDrillRefillsBeforeGcd(float.PositiveInfinity, 0.8f))
            throw new Exception("Zero held charges requires a verified positive refill inside the next GCD window.");

        if (!XaiverMachinistLivePolicy.ShouldWaitForOverheatShot(0) ||
            !XaiverMachinistLivePolicy.ShouldWaitForOverheatShot(299) ||
            XaiverMachinistLivePolicy.ShouldWaitForOverheatShot(300) ||
            XaiverMachinistLivePolicy.ShouldWaitForOverheatShot(-1))
            throw new Exception("A failed Overheat shot should only reserve a bounded native-confirmation window.");
        static XaiverMachinistBurstDecision Step(float gcd = 1.2f, bool area = false, int level = 100,
            int heat = 50, bool overheated = false, bool wildfire = true, bool hypercharge = true,
            bool pending = false, float debuff = 0, bool free = false, bool fullMetal = false,
            bool preparing = false, bool holdHeat = false, bool quickBurst = false, bool standardOpener = false,
            bool recurring = false) =>
            XaiverMachinistLivePolicy.SelectBurstWeave(area, level, heat, overheated, gcd,
                wildfire, hypercharge, pending, debuff, free, fullMetal, preparing, holdHeat, quickBurst, standardOpener, recurring);

        static void Expect(XaiverMachinistBurstDecision actual, XaiverMachinistBurstDecision expected, string name)
        {
            if (actual != expected)
                throw new Exception($"MCH live policy {name}: expected {expected}; got {actual}.");
        }

        Expect(Step(gcd: 1.41f), XaiverMachinistBurstDecision.HoldWeave, "wait for late Wildfire");
        Expect(Step(gcd: 1.6f, quickBurst: true), XaiverMachinistBurstDecision.ApplyWildfire, "opt-in earlier Wildfire");
        Expect(Step(gcd: 1.76f, quickBurst: true), XaiverMachinistBurstDecision.HoldWeave, "quick burst lead stays bounded");
        Expect(Step(gcd: 1.6f, quickBurst: true, pending: true), XaiverMachinistBurstDecision.HoldWeave, "quick burst cannot bypass confirmation");
        Expect(Step(gcd: 1.6f, quickBurst: true, preparing: true), XaiverMachinistBurstDecision.ContinueNormalWeave, "quick burst respects setup");

        Expect(Step(gcd: 1.55f, recurring: true), XaiverMachinistBurstDecision.ApplyWildfire,
            "recurring Wildfire takes first bounded five-hit opportunity");
        Expect(Step(gcd: 1.76f, recurring: true), XaiverMachinistBurstDecision.HoldWeave, "still too early");
        Expect(Step(gcd: .89f, recurring: true), XaiverMachinistBurstDecision.HoldWeave, "still cannot clip");
        Expect(Step(gcd: 1.55f, recurring: true, heat: 45), XaiverMachinistBurstDecision.ContinueNormalWeave,
            "a timer does not supply Heat");
        Expect(Step(gcd: 1.55f, recurring: true, pending: true), XaiverMachinistBurstDecision.HoldWeave,
            "wait for native confirmation rather than submit twice");
        Expect(Step(gcd: 1.6f, standardOpener: true), XaiverMachinistBurstDecision.ApplyWildfire,
            "standard opener takes first bounded five-hit Wildfire weave");
        Expect(Step(gcd: 1.76f, standardOpener: true), XaiverMachinistBurstDecision.HoldWeave,
            "standard opener cannot bypass damage-slot timing");
        Expect(Step(gcd: 1.6f, standardOpener: true, preparing: true), XaiverMachinistBurstDecision.ContinueNormalWeave,
            "standard opener cannot bypass Barrel setup");
        if (XaiverMachinistLivePolicy.CanPrioritizeBarrel(XaiverMachinistOpener.AirAnchor) ||
            XaiverMachinistLivePolicy.CanPrioritizeBarrel(XaiverMachinistOpener.Drill) ||
            !XaiverMachinistLivePolicy.CanPrioritizeBarrel(XaiverMachinistOpener.ChainSaw) ||
            !XaiverMachinistLivePolicy.CanPrioritizeBarrel(XaiverMachinistOpener.Done))
            throw new Exception("Barrel has the first legal weave after the first Drill and during ordinary burst.");

        var save = XaiverMachinistQuickOption.SaveResources;
        var window = XaiverBurstWindow.Forecast(24, 0);
        if (XaiverMachinistLivePolicy.Toggle(save, XaiverMachinistQuickOption.SpendResources) != XaiverMachinistQuickOption.SpendResources ||
            !XaiverMachinistLivePolicy.ReserveResource(save, window, false, 90, 10) ||
            XaiverMachinistLivePolicy.ReserveResource(save, window, false, 90, 20) ||
            XaiverMachinistLivePolicy.ReserveResource(save, window, false, 100, 0) ||
            XaiverMachinistLivePolicy.ReserveResource(save, window, true, 80, 5) ||
            XaiverMachinistLivePolicy.ReserveResource(save, XaiverBurstWindow.Forecast(null, 0), false, 80, 5) ||
            !XaiverMachinistLivePolicy.MayUseTactician(56, 50, 100, false) ||
            XaiverMachinistLivePolicy.MayUseTactician(55, 45, 100, false) ||
            XaiverMachinistLivePolicy.MayUseTactician(56, 50, 100, true) ||
            XaiverMachinistLivePolicy.MayUseTactician(56, 0, 100, false) ||
            !XaiverMachinistLivePolicy.MayUseBurstMedicine(false, false, 1.9f, true, false) ||
            XaiverMachinistLivePolicy.MayUseBurstMedicine(false, true, 1.9f, true, false) ||
            XaiverMachinistLivePolicy.MayUseBurstMedicine(false, false, 1.8f, true, false) ||
            XaiverMachinistLivePolicy.MayUseBurstMedicine(true, false, 2.4f, true, false) ||
            XaiverMachinistLivePolicy.MayUseBurstMedicine(false, false, 2.4f, false, false))
            throw new Exception("Machinist quick options must preserve burst, resource and mitigation guardrails.");

        var spend = XaiverMachinistQuickOption.SpendResources;
        if (!XaiverMachinistLivePolicy.CanDumpResources(spend, false, XaiverBurstWindow.Forecast(28.1f, 0)) ||
            XaiverMachinistLivePolicy.CanDumpResources(spend, false, XaiverBurstWindow.Forecast(28, 0)) ||
            XaiverMachinistLivePolicy.CanDumpResources(spend, true, XaiverBurstWindow.Forecast(90, 0)) ||
            XaiverMachinistLivePolicy.CanDumpResources(spend, false, XaiverBurstWindow.Forecast(null, 0)) ||
            XaiverMachinistLivePolicy.CanDumpResources(XaiverMachinistQuickOption.None, false, XaiverBurstWindow.Forecast(90, 0)))
            throw new Exception("Spending resources must be optional, outside the opener, and based on measured cooldown.");
        var saw = XaiverMachinistQuickOption.PreferSaw;
        if (!XaiverMachinistLivePolicy.PreferQuickSaw(saw, false, false, false, false, false, 6, XaiverBurstPhase.Building) ||
            XaiverMachinistLivePolicy.PreferQuickSaw(saw, true, false, false, false, false, 6, XaiverBurstPhase.Building) ||
            XaiverMachinistLivePolicy.PreferQuickSaw(saw, false, false, false, false, false, 5, XaiverBurstPhase.Building) ||
            XaiverMachinistLivePolicy.PreferQuickSaw(saw, false, false, false, true, false, 6, XaiverBurstPhase.Building) ||
            XaiverMachinistLivePolicy.PreferQuickSaw(saw, false, false, false, false, false, 6, XaiverBurstPhase.Active))
            throw new Exception("Saw preference must yield to opener, procs, battery windows and burst.");

        Expect(Step(gcd: 1.4f, level: 45), XaiverMachinistBurstDecision.ApplyWildfire, "Wildfire unlock");
        Expect(Step(gcd: 0.9f), XaiverMachinistBurstDecision.ApplyWildfire, "minimum legal weave");
        Expect(Step(gcd: 0.89f), XaiverMachinistBurstDecision.HoldWeave, "late animation guard");
        Expect(Step(wildfire: false, pending: true), XaiverMachinistBurstDecision.HoldWeave, "do not assume action landed");
        Expect(Step(wildfire: false, pending: false), XaiverMachinistBurstDecision.ContinueNormalWeave, "resume after confirmation timeout");
        Expect(Step(wildfire: false, pending: true, debuff: 7), XaiverMachinistBurstDecision.ActivateHypercharge, "observed Wildfire follow-up");
        Expect(Step(debuff: 5.8f), XaiverMachinistBurstDecision.ContinueNormalWeave, "no paired follow-up on short debuff");
        Expect(Step(overheated: true, debuff: 8), XaiverMachinistBurstDecision.ContinueNormalWeave, "do not restart Overheat");
        Expect(Step(heat: 49), XaiverMachinistBurstDecision.ContinueNormalWeave, "insufficient Heat");
        Expect(Step(hypercharge: false), XaiverMachinistBurstDecision.ContinueNormalWeave, "Hypercharge unavailable");
        Expect(Step(area: true), XaiverMachinistBurstDecision.ContinueNormalWeave, "no Wildfire in group mode");
        Expect(Step(level: 44), XaiverMachinistBurstDecision.ContinueNormalWeave, "Wildfire level sync");
        Expect(Step(gcd: float.PositiveInfinity), XaiverMachinistBurstDecision.HoldWeave, "invalid GCD");
        Expect(Step(debuff: float.NaN), XaiverMachinistBurstDecision.HoldWeave, "invalid duration");
        Expect(Step(heat: 101), XaiverMachinistBurstDecision.HoldWeave, "invalid Heat");

        Expect(Step(heat: 0, free: true, fullMetal: true, hypercharge: false),
            XaiverMachinistBurstDecision.ApplyWildfire, "Wildfire before Full Metal Field");
        Expect(Step(heat: 0, free: true, debuff: 7.5f),
            XaiverMachinistBurstDecision.ActivateHypercharge, "observed free follow-up below 50 Heat");
        Expect(Step(heat: 0, free: true, debuff: 7.5f, hypercharge: false),
            XaiverMachinistBurstDecision.ContinueNormalWeave, "do not enter Overheat until Full Metal Field resolved");
        if (!XaiverMachinistLivePolicy.CanSpendHeat(100, 0, false, true) ||
            XaiverMachinistLivePolicy.CanSpendHeat(100, 49, false, false) ||
            XaiverMachinistLivePolicy.CanSpendHeat(100, 100, true, true) ||
            !XaiverMachinistLivePolicy.CanUseBarrel(66, 20, false, false, false) ||
            XaiverMachinistLivePolicy.CanUseBarrel(65, 20, false, false, false) ||
            XaiverMachinistLivePolicy.CanUseBarrel(100, 20, false, true, false) ||
            XaiverMachinistLivePolicy.CanUseBarrel(100, 20, false, false, true) ||
            !XaiverMachinistLivePolicy.CanUseFullMetal(100, true, false) ||
            XaiverMachinistLivePolicy.CanUseFullMetal(99, true, false) ||
            XaiverMachinistLivePolicy.CanUseFullMetal(100, true, false, reassembled: true) ||
            XaiverMachinistLivePolicy.CanUseFullMetal(100, false, false) ||
            !XaiverMachinistLivePolicy.CanPrepareTool(100, false, false, false, true) ||
            XaiverMachinistLivePolicy.CanPrepareTool(100, false, true, false, true) ||
            XaiverMachinistLivePolicy.CanPrepareTool(100, false, false, true, true) ||
            XaiverMachinistLivePolicy.CanPrepareTool(100, false, false, false, false))
            throw new Exception("MCH live Barrel, Full Metal Field or Reassemble gate regressed.");

        Expect(Step(heat: 75, preparing: true), XaiverMachinistBurstDecision.ContinueNormalWeave,
            "ready Heat must not open Wildfire ahead of confirmed Full Metal setup");
        Expect(Step(heat: 75, holdHeat: true), XaiverMachinistBurstDecision.ContinueNormalWeave,
            "near-window Heat remains available");
        var firstPull = XaiverBurstWindow.Forecast(0, 0);
        var drifted = XaiverBurstWindow.Forecast(5.2f, 0);
        var ongoing = XaiverBurstWindow.Forecast(118, 8);
        var invalid = XaiverBurstWindow.Forecast(float.NaN, 0);
        if (firstPull.Phase != XaiverBurstPhase.Ready ||
            drifted.Phase != XaiverBurstPhase.Preparing || drifted.SecondsToWindow != 5.2f ||
            ongoing.Phase != XaiverBurstPhase.Active || ongoing.ActiveSeconds != 8 ||
            invalid.Phase != XaiverBurstPhase.Unknown ||
            XaiverBurstWindow.Forecast(114, float.PositiveInfinity).Phase != XaiverBurstPhase.Building ||
            XaiverBurstWindow.DamageSlots(7.6f, 1.2f, 1.5f) != 5 ||
            XaiverBurstWindow.DamageSlots(7.2f, 1.2f, 1.5f) != 4 ||
            XaiverBurstWindow.DamageSlots(0.1f, 0.2f, 1.5f) != 0 ||
            XaiverBurstWindow.DamageSlots(8, 1, float.NaN) != 0 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(3, 1878, 12) != 12 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(12, 141, 6) != 12 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(12, 49, 20) != 12 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 1297, 12) != 12 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 2964, 12) != 12 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 1239, 12) != 0 ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 2722, 12) != 0 ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(
                XaiverBurstWindow.Forecast(0, 9), true,
                XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 1297, 12), 20) ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(
                XaiverBurstWindow.Forecast(0, 9), true,
                XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 2964, 12), 20) ||
            !XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(
                XaiverBurstWindow.Forecast(0, 9), true,
                XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 2722, 12), 20) ||
            XaiverBurstWindow.SelectObservedPartyBuffSeconds(0, 1822, float.NaN) != 0 ||
            !XaiverBurstWindow.ShouldReserveCharge(XaiverBurstWindow.Forecast(4, 0), 1, 2, 5) ||
            XaiverBurstWindow.ShouldReserveCharge(XaiverBurstWindow.Forecast(4, 0), 1, 2, 3) ||
            XaiverBurstWindow.ShouldReserveCharge(invalid, 1, 2, 7) ||
            !XaiverMachinistLivePolicy.ShouldPrepareFullMetal(firstPull, 100, false, true, false, false, false, 2) ||
            XaiverMachinistLivePolicy.ShouldPrepareFullMetal(firstPull, 100, false, false, false, false, false, 2) ||
            XaiverMachinistLivePolicy.ShouldPrepareFullMetal(firstPull, 100, false, true, false, false, false, 4.6f) ||
            XaiverMachinistLivePolicy.ShouldPrepareFullMetal(firstPull, 99, false, true, false, false, false, 0) ||
            !XaiverMachinistLivePolicy.ShouldDeployRobot(drifted, 90, 20, false, false) ||
            XaiverMachinistLivePolicy.ShouldDeployRobot(drifted, 80, 10, false, false) ||
            !XaiverMachinistLivePolicy.ShouldDeployRobot(ongoing, 80, 0, false, false))
            throw new Exception("Live burst estimation, bounded wait or Battery projection regressed.");

        if (!XaiverMachinistLivePolicy.CanUseDamageCharge(true, false, 0) ||
            !XaiverMachinistLivePolicy.CanUseDamageCharge(false, true, 1) ||
            XaiverMachinistLivePolicy.CanUseDamageCharge(false, true, 0) ||
            XaiverMachinistLivePolicy.CanUseDamageCharge(false, false, 3) ||
            XaiverMachinistLivePolicy.RecoverChargeCount(0, 0, 3, true, true, 30, 32) != 1 ||
            XaiverMachinistLivePolicy.RecoverChargeCount(0, 0, 3, true, true, 30, 29.9f) != 0 ||
            XaiverMachinistLivePolicy.RecoverChargeCount(0, 1, 3, false, true, 30, float.NaN) != 1 ||
            XaiverMachinistLivePolicy.RecoverChargeCount(0, 0, 3, false, false, 30, float.NaN) != 0 ||
            XaiverMachinistLivePolicy.RecoverChargeCount(0, 0, 3, true, false, 30, 0) != 3 ||
            !XaiverMachinistLivePolicy.CanWeaveOverheatDamage(0, .80f, 0) ||
            XaiverMachinistLivePolicy.CanWeaveOverheatDamage(1, .83f, 0) ||
            XaiverMachinistLivePolicy.CanWeaveOverheatDamage(0, .75f, 0) ||
            XaiverMachinistLivePolicy.CanWeaveOverheatDamage(0, .85f, .03f) ||
            !XaiverMachinistLivePolicy.PreferSecondCharge(1, 3, 3, 3, false, false) ||
            !XaiverMachinistLivePolicy.PreferSecondCharge(2, 3, 2, 3, true, true) ||
            XaiverMachinistLivePolicy.PreferSecondCharge(2, 3, 2, 3, false, true))
            throw new Exception("MCH charge families, authoritative readiness, short GCD or alternation regressed.");

        static XaiverMachinistSawForm Saw(int level, bool baseRow, bool childRow, float proc = 0,
            bool awaiting = false, bool finishing = false) =>
            XaiverMachinistLivePolicy.ResolveSawForm(level, baseRow, childRow, proc, awaiting, finishing);

        if (Saw(89, true, false) != XaiverMachinistSawForm.None ||
            Saw(95, true, false) != XaiverMachinistSawForm.ChainSaw ||
            Saw(95, false, true, 10) != XaiverMachinistSawForm.None ||
            Saw(100, true, false, awaiting: true) != XaiverMachinistSawForm.None ||
            Saw(100, false, true) != XaiverMachinistSawForm.None ||
            Saw(100, true, false, 12) != XaiverMachinistSawForm.None ||
            Saw(100, false, true, 27) != XaiverMachinistSawForm.Excavator ||
            Saw(100, false, true, 27, finishing: true) != XaiverMachinistSawForm.None ||
            Saw(100, false, true, float.NaN) != XaiverMachinistSawForm.None ||
            Saw(100, true, true, 5) != XaiverMachinistSawForm.None ||
            !XaiverMachinistLivePolicy.IsExcavatorExpiring(2.8f, false) ||
            XaiverMachinistLivePolicy.IsExcavatorExpiring(2.8f, true) ||
            !XaiverMachinistLivePolicy.IsExcavatorExpiring(1.5f, true))
            throw new Exception("MCH Chain Saw sync, observed Excavator form, confirmation or expiry regressed.");

        var nearQueen = XaiverBurstWindow.Forecast(4, 0);
        var tooEarly = XaiverBurstWindow.Forecast(7, 0);
        var middle = XaiverBurstWindow.Forecast(43, 0);
        if (XaiverMachinistLivePolicy.ShouldDeployQueen(nearQueen, 80, false, 15, 100, false) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(ongoing, 90, true, 15, 100, false) ||
            !XaiverMachinistLivePolicy.ShouldDeployQueen(nearQueen, 100, false, 0, 0, false) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(tooEarly, 100, false, 0, 0, false) ||
            !XaiverMachinistLivePolicy.ShouldDeployQueen(ongoing, 100, false, 0, 0, false) ||
            !XaiverMachinistLivePolicy.ShouldDeployQueen(ongoing, 60, true, 0, 0, true) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(ongoing, 60, false, 0, 0, true) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(middle, 100, false, 12, 100, false) ||
            !XaiverMachinistLivePolicy.ShouldDeployQueen(XaiverBurstWindow.Forecast(90, 0), 100, false, 0, 100, false) ||
            XaiverMachinistLivePolicy.ProjectBatteryBeforeBurst(3, 8, true, 40) != 60 ||
            XaiverMachinistLivePolicy.ProjectBatteryBeforeBurst(null, 8, false, 40) != 20 ||
            XaiverMachinistLivePolicy.ProjectBatteryBeforeBurst(float.NaN, null, true, 95) != 0 ||
            XaiverMachinistLivePolicy.ProjectBatteryBeforeBurst(0, 0, true, 90) != 100)
            throw new Exception("MCH recurring Queen must use observed 100 Battery with a separate opener exception.");

        if (!XaiverMachinistLivePolicy.ShouldReserveHypercharge(XaiverBurstWindow.Forecast(10, 0), 90, 0, 5) ||
            XaiverMachinistLivePolicy.ShouldReserveHypercharge(nearQueen, 100, 0, 5) ||
            !XaiverMachinistLivePolicy.ShouldReserveHypercharge(nearQueen, 100, 0, 0) ||
            XaiverMachinistLivePolicy.ShouldReserveHypercharge(nearQueen, 40, 1.5f, 5) ||
            !XaiverMachinistLivePolicy.ShouldReserveHypercharge(nearQueen, 40, 8, 5) ||
            XaiverMachinistLivePolicy.ShouldReserveHypercharge(invalid, 90, 0, 5) ||
            !XaiverMachinistLivePolicy.CanUseBarrel(100, 95, false, false, false) ||
            XaiverMachinistLivePolicy.MayUseFullMetalInWindow(firstPull, 21, 0, true) ||
            !XaiverMachinistLivePolicy.MayUseFullMetalInWindow(firstPull, 2.9f, 0, true) ||
            !XaiverMachinistLivePolicy.MayUseFullMetalInWindow(ongoing, 21, 8, true) ||
            !XaiverMachinistLivePolicy.MayUseFullMetalInWindow(invalid, 21, 0, true))
            throw new Exception("MCH Heat banking and Full Metal/Wildfire confirmation regressed.");

        var wildfireInSix = XaiverBurstWindow.Forecast(6, 0);
        if (!XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(wildfireInSix, 10, 0, 2.5f, false, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(wildfireInSix, 3, 0, 2.5f, false, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(XaiverBurstWindow.Forecast(3, 0), 10, 0, 2.5f, false, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(wildfireInSix, 10, 0, 2.5f, true, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(ongoing, 10, 0, 2.5f, false, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(firstPull, 10, 0, 2.5f, false, 90) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForBattery(wildfireInSix, 10, 0, 2.5f, false, 80))
            throw new Exception("A one-GCD Full Metal yield must not delay Wildfire or lose the proc.");

        if (!XaiverMachinistLivePolicy.CanWaitForWildfireEnd(14, 8, 2.5f) ||
            XaiverMachinistLivePolicy.CanWaitForWildfireEnd(10, 8, 2.5f) ||
            XaiverMachinistLivePolicy.CanWaitForWildfireEnd(14, 0, 2.5f) ||
            XaiverMachinistLivePolicy.CanWaitForWildfireEnd(14, float.NaN, 2.5f))
            throw new Exception("Wait for observed Wildfire only when Full Metal can survive it.");

        if (!XaiverMachinistLivePolicy.WaitForOpenerExcavator(XaiverMachinistOpener.Excavator, true, true, 200) ||
            XaiverMachinistLivePolicy.WaitForOpenerExcavator(XaiverMachinistOpener.Excavator, true, true, 281) ||
            XaiverMachinistLivePolicy.WaitForOpenerExcavator(XaiverMachinistOpener.Excavator, false, true, 0) ||
            XaiverMachinistLivePolicy.WaitForOpenerExcavator(XaiverMachinistOpener.ChainSaw, true, true, 0) ||
            !XaiverMachinistLivePolicy.IsOpeningQueen(60, true, 350) ||
            XaiverMachinistLivePolicy.IsOpeningQueen(60, true, -1) ||
            XaiverMachinistLivePolicy.IsOpeningQueen(60, false, 350) ||
            XaiverMachinistLivePolicy.IsOpeningQueen(70, true, 350) ||
            !XaiverMachinistLivePolicy.WaitForWildfireBeforeFullMetal(21, 0, 410) ||
            XaiverMachinistLivePolicy.WaitForWildfireBeforeFullMetal(21, 8, 410) ||
            XaiverMachinistLivePolicy.WaitForWildfireBeforeFullMetal(21, 0, 651) ||
            !XaiverMachinistLivePolicy.ObservedNewWeaponCycle(1.7f, .62f) ||
            XaiverMachinistLivePolicy.ObservedNewWeaponCycle(.4f, .71f))
            throw new Exception("Native confirmation delays must not drop Exc, opener Queen, Full Metal ordering, or reset a current GCD.");
        if (!XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(8.99f, null, null) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(20, 8f, 12) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(20, 10, 0) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(0, 20, 20, drillCharges: 1) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(8.99f, 20, 20, drillCharges: 1) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(9, 20, 20, drillCharges: 1) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(15, 20, 20, drillCharges: 1) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(null, 20, 20, drillCharges: 1) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(null, 20, 20, drillCharges: 2) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(0, 20, 20, drillCharges: 0) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(8.99f, 20, 20, drillCharges: 0) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(15, 8.99f, 20, drillCharges: 0) ||
            !XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(15, 20, 8.99f, drillCharges: 0) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(null, 20, 20, drillCharges: -1) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(9, 9, 9) ||
            XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(float.NaN, -1, null) ||
            XaiverMachinistLivePolicy.DrillChargeRemaining(40, 12, 20) != 8 ||
            XaiverMachinistLivePolicy.DrillChargeRemaining(40, 32, 20) != 8 ||
            XaiverMachinistLivePolicy.DrillChargeRemaining(40, 25, 20) != 15 ||
            XaiverMachinistLivePolicy.DrillChargeRemaining(40, 40, 20) != 0)
            throw new Exception("Hypercharge must respect each enabled tool's charge-aware, sub-nine-second tool rules.");
        if (!XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(2, 2, null, 1.2f) ||
            !XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(1, 2, 3, 1.2f) ||
            XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(1, 2, 9, 1.2f) ||
            XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(0, 2, 1, 1.2f) ||
            XaiverMachinistLivePolicy.ReassembleNeedsChargeSpace(2, 2, 0, float.NaN))
            throw new Exception("Create Reassemble recharge space when capped or near cap, only with a legal tool slot.");

        // At roughly 30s to actual Wildfire the old 28s threshold paid
        // all 50 Heat, leaving only the free Hypercharge in the next burst.
        var beforeRecurring = XaiverBurstWindow.Forecast(30.4f, 0);
        if (!XaiverMachinistLivePolicy.ShouldBankHeatForDouble(beforeRecurring, 50, 0, 29, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(beforeRecurring, 50, 0, 40, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(XaiverBurstWindow.Forecast(35.1f, 0), 50, 0, 29, true))
            throw new Exception("Protect a paid charge 30s before recurring Wildfire only when the separate free charge is due.");

        var building = XaiverBurstWindow.Forecast(25, 0);
        if (!XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 55, 0, 22, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 100, 0, 22, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 55, 0, 44, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 55, 4, 22, true) ||
            XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 55, 0, 22, false) ||
            !XaiverMachinistLivePolicy.ShouldBankHeatForDouble(building, 50, 29, 90, true) ||
            !XaiverMachinistLivePolicy.CanSpendHeat(100, 0, false, true) ||
            !XaiverMachinistLivePolicy.CanSpendHeat(100, 50, false, false) ||
            XaiverMachinistLivePolicy.CanSpendHeat(100, 49, false, false))
            throw new Exception("A paid and a free Hypercharge must be tracked by observed heat, proc expiry and Barrel readiness.");

        var aboutToBurst = XaiverBurstWindow.Forecast(5.9f, 0);
        var waiting = XaiverBurstWindow.Forecast(0, 0);
        if (XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(waiting, 100, true, 5999) ||
            !XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(waiting, 100, true, 6000) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(waiting, 90, true, 9000) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(waiting, 100, false, 9000) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(aboutToBurst, 100, true, 9000))
            throw new Exception("Only a confirmed cap with impending overflow may recover after a stalled Ready.");
        var missedBurst = XaiverBurstWindow.Forecast(110, 0);
        var saveForNext = XaiverBurstWindow.Forecast(35, 0);
        if (!XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(missedBurst, 100, true, 6000) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(missedBurst, 100, true, 5999) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(missedBurst, 100, false, 9000) ||
            XaiverMachinistLivePolicy.ReleaseCappedQueenAfterStall(saveForNext, 100, true, 9000))
            throw new Exception("A capped gauge can recover after a missed window, but not just before the next burst.");
        if (!XaiverMachinistLivePolicy.HoldRecurringQueen(aboutToBurst, true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(aboutToBurst, true, 18, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(aboutToBurst, true, 0, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 9), true, 0, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(119, 9), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(118, 8), true, 15, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(116, 6), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(119, 9), false, 0, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 0), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 0), true, 15, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 0), false, 0, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 7), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 6), true, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(XaiverBurstWindow.Forecast(0, 9), false, 0, 100))
            throw new Exception("Queen must hold through observed-party setup and initial Wildfire even at overflow, then release for real buffs or bounded fallback.");
        if (XaiverMachinistLivePolicy.QueenOwnsInitialWeave(true, false, true, true) ||
            !XaiverMachinistLivePolicy.QueenOwnsInitialWeave(true, false, true, false) ||
            !XaiverMachinistLivePolicy.QueenOwnsInitialWeave(true, true, false, true) ||
            XaiverMachinistLivePolicy.QueenOwnsInitialWeave(false, true, true, false) ||
            XaiverMachinistLivePolicy.QueenOwnsInitialWeave(false, false, true, false))
            throw new Exception("A legal weave is mandatory, and ready Wildfire owns the initial recurring slot.");
        var observedEarlyQueen = XaiverBurstWindow.Forecast(6.792f, 0);
        var soloSetup = XaiverBurstWindow.Forecast(5.25f, 0);
        if (!XaiverMachinistLivePolicy.HoldRecurringQueen(observedEarlyQueen, false, 0, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(soloSetup, false, 0, 100) ||
            !XaiverMachinistLivePolicy.HoldRecurringQueen(soloSetup, false, 0, 90) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(observedEarlyQueen, true, 15, 100) ||
            XaiverMachinistLivePolicy.HoldRecurringQueen(missedBurst, false, 0, 100))
            throw new Exception("Only an actual party buff may bypass the solo startup window; missed-window recovery remains unblocked.");
        var preBurstWithoutHeat = XaiverBurstWindow.Forecast(8, 0);
        var readyWithoutHeat = XaiverBurstWindow.Forecast(0, 0);
        // Legacy safety allowed both while no Heat/proc pair was possible, or the recast exceeded five seconds.
        if (!XaiverMachinistLivePolicy.MayUseFullMetalInWindow(preBurstWithoutHeat, 23, 0, true) ||
            !XaiverMachinistLivePolicy.MayUseFullMetalInWindow(readyWithoutHeat, 18, 0, false) ||
            !XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(preBurstWithoutHeat, 0, 23, 2.5f) ||
            !XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(readyWithoutHeat, 0, 18, 2.5f) ||
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(preBurstWithoutHeat, 12, 23, 2.5f) ||
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(preBurstWithoutHeat, 0, 12, 2.5f) ||
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(readyWithoutHeat, 0, 4, 2.5f) ||
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(XaiverBurstWindow.Forecast(120, 10), 0, 18, 2.5f) ||
            XaiverMachinistLivePolicy.WaitForRecurringWildfireBeforeFullMetal(XaiverBurstWindow.Forecast(null, 0), 0, 18, 2.5f))
            throw new Exception("Recurring Full Metal hold only covers the known pre-Wildfire gap, not observed buffs, active burst or expiring proc.");

        var justAppliedWildfire = XaiverBurstWindow.Forecast(119, 9);
        if (!XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(justAppliedWildfire, true, 0, 18) ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(justAppliedWildfire, true, 15, 18) ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(justAppliedWildfire, false, 0, 18) ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(justAppliedWildfire, true, 0, 4) ||
            XaiverMachinistLivePolicy.WaitForPartyBuffBeforeFullMetal(XaiverBurstWindow.Forecast(117, 7), true, 0, 18))
            throw new Exception("Full Metal waits briefly for observed party buffs without losing an expiring proc or delaying solo.");
        if (!XaiverMachinistLivePolicy.HasTimeForHeatBridge(45, 11, 2.5f) ||
            XaiverMachinistLivePolicy.HasTimeForHeatBridge(44, 11, 2.5f) ||
            XaiverMachinistLivePolicy.HasTimeForHeatBridge(45, 7, 2.5f) ||
            !XaiverMachinistLivePolicy.CanFitFirstRepeatSecond(6.0f, 1.1f) ||
            XaiverMachinistLivePolicy.CanFitFirstRepeatSecond(6.0f, .89f) ||
            !XaiverMachinistLivePolicy.ProtectsFirstRepeatDrill(5, 1, 1.1f) ||
            XaiverMachinistLivePolicy.ProtectsFirstRepeatDrill(12, 1, 1.1f))
            throw new Exception("Keep 4:00 intact and only bridge Heat or relax tool drift on a real first-repeat slot.");
        if (!XaiverMachinistLivePolicy.PrioritizePairedWildfireOverFullMetal(true, 1.2f) ||
            XaiverMachinistLivePolicy.PrioritizePairedWildfireOverFullMetal(false, 1.2f) ||
            XaiverMachinistLivePolicy.PrioritizePairedWildfireOverFullMetal(true, 2.0f) ||
            XaiverMachinistLivePolicy.PrioritizePairedWildfireOverFullMetal(true, 0.1f))
            throw new Exception("Optional Full Metal setup must yield only to a legal, fully paired Wildfire weave.");
        if (!XaiverMachinistLivePolicy.CanYieldFullMetalForSecondHypercharge(18f, 2.5f, 1.2f, 10f) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForSecondHypercharge(8f, 2.5f, 1.2f, 10f) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForSecondHypercharge(18f, 2.5f, 1.2f, 5f) ||
            XaiverMachinistLivePolicy.CanYieldFullMetalForSecondHypercharge(18f, 2.5f, .4f, 10f))
            throw new Exception("First repeat: yield Full Metal only when a full second Overheat fits and the proc survives.");
        var driftedFirst = new XaiverMachinistDoubleBurst();
        driftedFirst.Observe(1_000, 10, false, false);
        if (driftedFirst.IsFirstRecurringWindow(121_000))
            throw new Exception("Elapsed time alone cannot manufacture a repeat.");
        driftedFirst.Observe(161_000, 10, true, false);
        driftedFirst.Observe(162_000, 9, true, true);
        driftedFirst.Observe(169_500, 1.5f, true, false);
        const long lateSlot = 175_000; // Four slots left, not five.
        var ordinaryToolHold = XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(12, 0, 0, 1);
        var hardDrill = XaiverMachinistLivePolicy.ProtectsFirstRepeatDrill(12, 1, 1.1f);
        if (!ordinaryToolHold || hardDrill || driftedFirst.CanFitFullSequence(lateSlot, 1.1f) ||
            !driftedFirst.CanPrioritizeFirstRepeatSecond(lateSlot, 0, 1.1f, hardDrill) ||
            driftedFirst.CanPrioritizeFirstRepeatSecond(lateSlot, 0, .89f, hardDrill) ||
            driftedFirst.CanPrioritizeFirstRepeatSecond(lateSlot, 0, 1.1f, hardTool: true))
            throw new Exception("A merely ready Air Anchor/Chain Saw cannot veto the legal second weave after an actual drifted first repeat.");
        driftedFirst.Observe(175_100, 0, true, true);
        if (driftedFirst.CanPrioritizeFirstRepeatSecond(175_300, 0, 1.1f, hardDrill))
            throw new Exception("Once the second Overheat lands, no third send is preferred.");
        driftedFirst.Observe(280_900, 0, true, false);
        driftedFirst.Observe(281_000, 10, true, false);
        if (driftedFirst.IsFirstRecurringWindow(281_000))
            throw new Exception("Later recurring windows must not gain the first-repeat-only four-shot exception.");

        // One uninterrupted synthetic pull, with drifting observed Wildfire receipts:
        // opener, first repeat, then approximately 4/6/8/10 minutes. The final
        // window keeps the already-valid normal second rather than needing an override.
        var later = new XaiverMachinistDoubleBurst();
        later.Observe(8_000, 10, false, false);
        foreach (var burstAt in new long[] { 129_000, 252_000, 374_000, 494_500, 617_000 })
        {
            later.Observe(burstAt - 1_500, 0, true, true, countCarryIn: true);
            later.Observe(burstAt, 10, true, true, countCarryIn: true);
            later.Observe(burstAt + 7_000, 3, true, false, countCarryIn: true);
            var secondAt = burstAt + 9_500;
            if (later.Confirmed != 1 || !later.PreferSecond(secondAt, 1.1f, true) ||
                later.PreferSecond(secondAt, 1.1f, false))
                throw new Exception("Keep the normal five-shot second only when native-ready in each observed recurring burst.");
            var shouldYield = burstAt != 129_000;
            if (later.CanYieldOrdinaryToolsForObservedSecond(secondAt, 8, 1.1f, hardTool: false) != shouldYield ||
                later.CanYieldOrdinaryToolsForObservedSecond(secondAt, 6, 1.1f, hardTool: false) ||
                later.CanYieldOrdinaryToolsForObservedSecond(secondAt, 0, 1.1f, hardTool: false) ||
                later.CanYieldOrdinaryToolsForObservedSecond(secondAt, 12, .89f, hardTool: false) ||
                later.CanYieldOrdinaryToolsForObservedSecond(secondAt, 12, 1.1f, hardTool: true))
                throw new Exception("Later tool yield needs five shots inside an observed party buff, a legal weave and no expiring hard tool.");
            later.Observe(secondAt + 100, 0, true, true, countCarryIn: true);
            if (later.Confirmed != 2 || later.CanYieldOrdinaryToolsForObservedSecond(secondAt + 200, 12, 1.1f, hardTool: false))
                throw new Exception("Never schedule a third Overheat after this recurring pair.");
            later.Observe(secondAt + 8_000, 0, true, false, countCarryIn: true);
        }

        var recurringCarry = new XaiverMachinistDoubleBurst();
        for (int round = 1; round <= 8; round++)
        {
            long burstAt = round * 120_000L;
            recurringCarry.Observe(burstAt - 3_000, 0, true, false, countCarryIn: true);
            recurringCarry.Observe(burstAt - 1_500, 0, true, true, countCarryIn: true);
            recurringCarry.Observe(burstAt, 10, true, true, countCarryIn: true);
            if (recurringCarry.Confirmed != 1)
                throw new Exception("A real paired Overheat before Wildfire should count once in every recurring window.");
            recurringCarry.Observe(burstAt + 7_000, 3, true, false, countCarryIn: true);
            recurringCarry.Observe(burstAt + 10_000, 0, true, true, countCarryIn: true);
            if (recurringCarry.Confirmed != 2)
                throw new Exception("A second distinct Overheat must count without carrying the previous window forward.");
        }
        var carry = new XaiverMachinistDoubleBurst();
        carry.Observe(119_500, 0, true, true, countCarryIn: true);
        carry.Observe(121_000, 10, true, true, countCarryIn: true);
        carry.Observe(121_400, 9.6f, true, true, countCarryIn: true);
        if (carry.Confirmed != 1)
            throw new Exception("Do not lose or double-count a confirmed Overheat just before Wildfire.");

        var doubleBurst = new XaiverMachinistDoubleBurst();
        doubleBurst.Observe(1000, 10, false, false);
        doubleBurst.Observe(3500, 7.5f, false, true);
        if (doubleBurst.Confirmed != 0)
            throw new Exception("Do not impose the two-minute lane on the opening Wildfire.");
        doubleBurst.Observe(120_900, 0, true, false);
        doubleBurst.Observe(121_000, 10, true, false);
        doubleBurst.Observe(123_800, 7.2f, true, true);
        doubleBurst.Observe(128_300, 2.7f, true, true);
        doubleBurst.Observe(131_100, 0, true, false);
        if (!doubleBurst.CanFitFullSequence(132_400, 1.1f) ||
            doubleBurst.CanFitFullSequence(134_500, 1.1f) || doubleBurst.CanFitFullSequence(132_400, .89f))
            throw new Exception("Only prioritize a second activation with a legal weave and room for all five shots.");
        if (doubleBurst.Confirmed != 1 || !doubleBurst.PreferSecond(132_400, 1.1f, true) ||
            doubleBurst.PreferSecond(132_400, 1.1f, false) || doubleBurst.PreferSecond(139_500, 1.1f, true))
            throw new Exception("Reserve a second legal Hypercharge after Wildfire ends, without counting its first Overheat twice.");
        doubleBurst.Observe(132_500, 0, true, true);
        if (doubleBurst.Confirmed != 2 || doubleBurst.CanStart(133_000) || !doubleBurst.CanStart(141_300))
            throw new Exception("Do not spend a third Hypercharge in the tracked pair, and return to normal after the actual window.");
        doubleBurst.Observe(241_000, 10, true, false);
        if (doubleBurst.Confirmed != 0 || doubleBurst.SecondsLeft(241_000) != 20)
            throw new Exception("A new observed Wildfire must reset the pair after drift.");
        if (XaiverMachinistAreaPolicy.PreferAreaFiller(2) ||
            !XaiverMachinistAreaPolicy.PreferAreaFiller(3) ||
            XaiverMachinistAreaPolicy.PreferAutoCrossbow(5) ||
            !XaiverMachinistAreaPolicy.PreferAutoCrossbow(6) ||
            !XaiverMachinistAreaPolicy.IsInSampleCone(new(10, 0), new(7, 3), 0) ||
            !XaiverMachinistAreaPolicy.IsInSampleCone(new(10, 0), new(13, 0), 1) ||
            XaiverMachinistAreaPolicy.IsInSampleCone(new(10, 0), new(13, 0), 0) ||
            XaiverMachinistAreaPolicy.IsInSampleCone(new(10, 0), new(-7, 3), 0) ||
            XaiverMachinistAreaPolicy.IsInSampleCone(new(10, 0), new(2, 8), 0))
            throw new Exception("Use a conservative sample of engaged enemies for MCH multi-target breakpoints.");
        bool Air(XaiverMachinistQuickOption option, bool combat, long? elapsed, int level = 100,
            bool area = false, bool overheat = false, int battery = 0, int heat = 0) =>
            XaiverMachinistLivePolicy.TeachingPrefersOpeningAirAnchor(option, level, area, combat, elapsed, overheat, battery, heat);
        if (!Air(XaiverMachinistQuickOption.None, false, null) || !Air(XaiverMachinistQuickOption.None, true, 400) ||
            Air(XaiverMachinistQuickOption.PreferSaw, false, null) || Air(XaiverMachinistQuickOption.None, true, null) ||
            Air(XaiverMachinistQuickOption.None, true, 5001) || Air(XaiverMachinistQuickOption.None, false, null, 75) ||
            Air(XaiverMachinistQuickOption.None, false, null, area: true) ||
            Air(XaiverMachinistQuickOption.None, false, null, overheat: true) ||
            Air(XaiverMachinistQuickOption.None, false, null, battery: 50))
            throw new Exception("Teaching's standard first tool must not take over unavailable or established combat paths.");
        var opener = XaiverMachinistLivePolicy.BeginOpener(100, false, 0, 0, 0);
        if (opener != XaiverMachinistOpener.AirAnchor ||
            XaiverMachinistLivePolicy.BeginOpener(100, false, 0, 0, 20, 39) != XaiverMachinistOpener.Drill ||
            XaiverMachinistLivePolicy.BeginOpener(100, false, 85, 0, 0) != XaiverMachinistOpener.Done ||
            XaiverMachinistLivePolicy.BeginOpener(99, false, 0, 0, 0) != XaiverMachinistOpener.Done ||
            XaiverMachinistLivePolicy.BeginOpener(100, true, 0, 0, 0) != XaiverMachinistOpener.Done)
            throw new Exception("MCH opener incorrectly armed or ignored a fresh native Air Anchor.");
        foreach (var expected in new[] { XaiverMachinistOpener.Drill, XaiverMachinistOpener.ChainSaw,
            XaiverMachinistOpener.Excavator, XaiverMachinistOpener.Done })
        {
            if (XaiverMachinistLivePolicy.AdvanceOpener(opener, false) != XaiverMachinistOpener.Done)
                throw new Exception("Unusable opener step must fall back without locking the GCD.");
            opener = XaiverMachinistLivePolicy.AdvanceOpener(opener, true);
            if (opener != expected) throw new Exception("MCH opener tool order regressed.");
        }
        var openerPreferSaw = XaiverMachinistQuickOption.PreferSaw;
        var firstTool = XaiverMachinistOpener.AirAnchor;
        if (!XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(openerPreferSaw, firstTool, false) ||
            XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(openerPreferSaw, firstTool, true) ||
            XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(XaiverMachinistQuickOption.None, firstTool, false) ||
            XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(openerPreferSaw, XaiverMachinistOpener.Drill, false) ||
            XaiverMachinistLivePolicy.ShouldTryPriorityOpeningSaw(openerPreferSaw, XaiverMachinistOpener.Done, false))
            throw new Exception("Saw may only replace the first opener GCD when enabled and not already accepted.");
        var afterAir = XaiverMachinistLivePolicy.AdvanceOpener(firstTool, true, sawAlreadyUsed: true);
        var afterDrill = XaiverMachinistLivePolicy.AdvanceOpener(afterAir, true, sawAlreadyUsed: true);
        if (afterAir != XaiverMachinistOpener.Drill || afterDrill != XaiverMachinistOpener.Excavator ||
            XaiverMachinistLivePolicy.AdvanceOpener(afterAir, true, sawAlreadyUsed: false) != XaiverMachinistOpener.ChainSaw ||
            XaiverMachinistLivePolicy.AdvanceOpener(afterDrill, true, sawAlreadyUsed: true) != XaiverMachinistOpener.Done)
            throw new Exception("Priority Chain Saw must not duplicate the saw or change the unavailable-saw fallback.");

        var roomyBurst = XaiverBurstWindow.Forecast(90, 0);
        if (!XaiverMachinistLivePolicy.ShouldDeployQueen(roomyBurst, 90, false, 0, 100, false, 20) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(roomyBurst, 90, false, 0, 100, false, 10) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(roomyBurst, 90, false, 0, 80, false, 20) ||
            XaiverMachinistLivePolicy.ShouldDeployQueen(nearQueen, 90, false, 10, 100, false, 20) ||
            !XaiverMachinistLivePolicy.ShouldDeployQueen(ongoing, 100, false, 0, 0, false, 0))
            throw new Exception("Off-window Battery overflow must not consume the repeating 100-Battery Queen.");

        if (XaiverMachinistLivePolicy.PreferAreaFiller(true, 17) ||
            !XaiverMachinistLivePolicy.PreferAreaFiller(true, 18) ||
            XaiverMachinistLivePolicy.PreferAreaFiller(false, 100) ||
            XaiverMachinistLivePolicy.PreferAreaOverheat(true, 51) ||
            !XaiverMachinistLivePolicy.PreferAreaOverheat(true, 52) ||
            XaiverMachinistLivePolicy.PreferAreaOverheat(false, 100) ||
            XaiverMachinistLivePolicy.CanApplyBioblaster(true, 71, false, false) ||
            !XaiverMachinistLivePolicy.CanApplyBioblaster(true, 72, false, false) ||
            XaiverMachinistLivePolicy.CanApplyBioblaster(true, 100, true, false) ||
            XaiverMachinistLivePolicy.CanApplyBioblaster(true, 100, false, true) ||
            XaiverMachinistLivePolicy.CanApplyBioblaster(false, 100, false, false))
            throw new Exception("MCH live group-mode, level-sync, or own DoT gate regressed.");
    }
}
