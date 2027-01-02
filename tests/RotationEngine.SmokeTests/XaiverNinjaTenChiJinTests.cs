using XaiverRotation.Engine;
using Tcj = XaiverRotation.Engine.XaiverNinjaTenChiJin;

namespace XaiverRotation.SmokeTests;

internal static class XaiverNinjaTenChiJinTests
{
    internal static void Run()
    {
        if (XaiverNinjaBurstPolicy.PoweredRoute(true, 100, route => route != XaiverMudraRoute.Goka) != XaiverMudraRoute.Raiton ||
            XaiverNinjaBurstPolicy.PoweredRoute(true, 75, _ => true) != XaiverMudraRoute.Katon ||
            XaiverNinjaBurstPolicy.PoweredRoute(false, 76, route => route == XaiverMudraRoute.Fuma) != XaiverMudraRoute.Fuma ||
            XaiverNinjaBurstPolicy.PoweredRoute(false, 100, _ => false) is not null ||
            !XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(12, 0, 0, 10) ||
            XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(12, 0, 0, null) ||
            XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(12, 5, 0, 10) ||
            XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(2, 0, 0, 0) ||
            XaiverNinjaBurstPolicy.MayPrepareShadowWithKassatsu(16, 0, 0, 10) ||
            !XaiverNinjaBurstPolicy.ShouldUseRaijuBeforeMudra(XaiverMudraRoute.Raiton, 3, 15, 2.5f) ||
            XaiverNinjaBurstPolicy.ShouldUseRaijuBeforeMudra(XaiverMudraRoute.Suiton, 3, 15, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldUseRaijuBeforeMudra(XaiverMudraRoute.Hyosho, 1, 1.5f, 2.5f))
            throw new Exception("Ninja plans must honor actual Kassatsu form changes, the next strike, and Raiju resource pressure.");

        // Opening delay is intentional only while strike cannot yet fire; the
        // paid sign route needs enough time and a confirmed cap deadline.
        int openingCapCases=0;
        foreach(var elapsed in new long[]{-1,0,1000,2000,2500,2999,3000,3001,3499,3500,3501,4500,5999,6000,8500})
        foreach(var charge in new[]{0,1,2,3})
        foreach(float? refill in new float?[]{null,-1,0,.5f,2.5f,3,3.01f,4,float.NaN,float.PositiveInfinity})
        foreach(var shadow in new[]{0f,4.99f,5f,5.01f,6f,10f,20f,float.NaN,float.PositiveInfinity})
        foreach(var route in Enum.GetValues<XaiverMudraRoute>())
        foreach(var pressure in new[]{false,true})
        {
            var actual=XaiverNinjaBurstPolicy.CanRelieveOpeningMudraCap(pressure,elapsed,charge,refill,shadow,route);
            var remaining=(6000-elapsed)/1000f;
            var budget=route==XaiverMudraRoute.Fuma?2.5f:3f;
            var expected=pressure&&elapsed>=0&&elapsed<6000&&route is (XaiverMudraRoute.Fuma or XaiverMudraRoute.Katon or XaiverMudraRoute.Raiton)&&
                float.IsFinite(shadow)&&shadow>5&&remaining>=budget&&shadow>remaining+1&&
                (charge==2||charge==1&&refill.HasValue&&float.IsFinite(refill.Value)&&refill.Value>=0&&refill.Value<=budget&&refill.Value<=remaining);
            if(actual!=expected)throw new Exception("Opening cap exception crossed its exact route/charge/deadline proof.");
            openingCapCases++;
        }
        Console.WriteLine($"PASS: {openingCapCases} bounded Ninja opening charge deadline cases.");
        if (!Tcj.VerifyVariant(18873, "Fuma Shuriken", 92, false) ||
            !Tcj.VerifyVariant(18880, "Doton", 92, false) ||
            Tcj.VerifyVariant(18881, "Raiton", 92, false) ||
            Tcj.VerifyVariant(2265, "Fuma Shuriken", 92, false) ||
            Tcj.VerifyVariant(18873, "Fuma Shuriken", 29, false) ||
            Tcj.VerifyVariant(18873, "Fuma Shuriken", 92, true))
            throw new Exception("Accept only the exact current PvE TCJ variant, independently of ordinary mudra rows.");

        if (Tcj.Next(18873, 18874, 18875, false, 0) != 18873 ||
            Tcj.Next(18873, 18874, 18875, false, 18873) != 0 ||
            Tcj.Next(0, 18877, 18878, false, 18873) != 18877 ||
            Tcj.Next(0, 18877, 18878, false, 18877) != 0 ||
            Tcj.Next(0, 0, 18881, false, 18877) != 18881 ||
            Tcj.Next(18873, 18874, 18875, true, 0) != 18875 ||
            Tcj.Next(18876, 18878, 0, true, 18875) != 18876 ||
            Tcj.Next(0, 18880, 0, true, 18876) != 18880 ||
            Tcj.Next(2259, 2261, 2263, true, 0) != 0)
            throw new Exception("Only follow the native single-target or AoE stage; unchanged slots must not cause a duplicate send.");

        if (Tcj.Next(0, 18877, 18881, false, 0) != 0 ||
            Tcj.Next(0, 18877, 18881, false, 18873) != 18877 ||
            Tcj.Next(0, 18880, 18881, true, 18876) != 18880 ||
            Tcj.Next(0, 18880, 18881, false, 18877) != 18881 ||
            Tcj.Next(0, 0, 18881, false, 18881) != 0)
            throw new Exception("Native slots may not skip expected transitions or cross the selected route.");

        if (!XaiverNinjaBurstPolicy.CanStartKassatsu(true, true, false, false) ||
            XaiverNinjaBurstPolicy.CanStartKassatsu(false, true, false, false) ||
            XaiverNinjaBurstPolicy.CanStartKassatsu(true, false, false, false) ||
            XaiverNinjaBurstPolicy.CanStartKassatsu(true, true, true, false) ||
            XaiverNinjaBurstPolicy.CanStartKassatsu(true, true, false, true) ||
            XaiverNinjaBurstPolicy.ShouldSpendKassatsu(14, 0, true, 4, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldSpendKassatsu(14, 7, true, 4, 2.5f))
            throw new Exception("Activate at the first legal weave; spend the enhanced ninjutsu separately in the strike window.");

        if (!XaiverNinjaNinkiPolicy.HasRoom(60, 40) || XaiverNinjaNinkiPolicy.HasRoom(61, 40) ||
            !XaiverNinjaNinkiPolicy.HasRoom(50, 50) || XaiverNinjaNinkiPolicy.HasRoom(51, 50) ||
            XaiverNinjaNinkiPolicy.CanSpend(49) || !XaiverNinjaNinkiPolicy.CanSpend(50) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 3, 0, null, true, false) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 0, 4, 6, false, false) ||
            XaiverNinjaNinkiPolicy.ShouldSpendDamage(49, 5, 8, null, true, false) ||
            XaiverNinjaNinkiPolicy.ShouldSpendDamage(80, 0, 0, 7, false, false) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(90, 0, 0, 7, false, false) ||
            !XaiverNinjaNinkiPolicy.EndsBeforeAnotherWeave(2.8f, 0, 2.5f) ||
            XaiverNinjaNinkiPolicy.EndsBeforeAnotherWeave(3f, 0, 2.5f))
            throw new Exception("Spend only whole 50-point blocks, prevent overcap and drain during the opener or active burst.");
        var reserve = XaiverNinjaNinkiPolicy.IsBunshinImminent(true,
            XaiverNinjaNinkiPolicy.BunshinCooldown(90, 89), 1, 2.12f);
        if (!reserve || !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 0, 0, null, false, false) ||
            XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 0, 0, null, false, false, reserve) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(90, 0, 0, null, false, false, reserve) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 0, 2, null, false, false, reserve) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 2, 0, null, false, false, reserve) ||
            !XaiverNinjaNinkiPolicy.ShouldSpendDamage(50, 0, 0, null, false, true, reserve))
            throw new Exception("Reserve the ordinary 50-point filler block for imminent learned Bunshin, not active burst, overcap or explicit spending.");
        foreach (var remaining in new float?[] { null, -1, 0, 7, float.NaN, float.PositiveInfinity })
            if (XaiverNinjaNinkiPolicy.IsBunshinImminent(true, remaining, 1, 2.12f))
                throw new Exception("Unknown, distant or invalid native cooldown must never reserve Ninki.");
        if (XaiverNinjaNinkiPolicy.IsBunshinImminent(false, 1, 1, 2.12f) ||
            XaiverNinjaNinkiPolicy.IsBunshinImminent(true, 1, float.NaN, 2.12f) ||
            XaiverNinjaNinkiPolicy.BunshinCooldown(2.12f, 1) != null ||
            XaiverNinjaNinkiPolicy.BunshinCooldown(90, 90) != null ||
            XaiverNinjaNinkiPolicy.BunshinCooldown(90, -1) != null ||
            XaiverNinjaNinkiPolicy.BunshinCooldown(float.NaN, 1) != null)
            throw new Exception("Bunshin proof requires enabled learned exact 90s native recast and a bounded weave horizon.");
        foreach (var gcd in new[] {1.8f, 2.0f, 2.12f, 2.5f, 3.5f})
        foreach (var weave in new[] {0f, .5f, 1.25f, 2f, 3.5f})
        {
            var edge = weave + 2 * gcd + .25f;
            if (!XaiverNinjaNinkiPolicy.IsBunshinImminent(true, edge, weave, gcd) ||
                XaiverNinjaNinkiPolicy.IsBunshinImminent(true, edge+.01f, weave, gcd))
                throw new Exception("Bunshin lookahead follows the observed weave plus two GCDs, rather than a fixed long timeout.");
        }

        if (!XaiverNinjaNinkiPolicy.GaugePending(55, 60, 40, 100, 650) ||
            XaiverNinjaNinkiPolicy.GaugePending(55, 95, 40, 100, 650) ||
            !XaiverNinjaNinkiPolicy.GaugePending(100, 100, -50, 100, 650) ||
            XaiverNinjaNinkiPolicy.GaugePending(100, 55, -50, 100, 650) ||
            XaiverNinjaNinkiPolicy.GaugePending(100, 100, -50, 650, 650))
            throw new Exception("Do not double-spend or schedule the next gain from a stale native gauge.");
        static int Drain(int ninki)
        {
            while (XaiverNinjaNinkiPolicy.ShouldSpendDamage(ninki, 10, 0, null, false, false))
                ninki -= XaiverNinjaNinkiPolicy.Cost;
            return ninki;
        }
        if (Drain(55 + XaiverNinjaNinkiPolicy.MugGain + 5) != 0 ||
            Drain(100 - XaiverNinjaNinkiPolicy.Cost + XaiverNinjaNinkiPolicy.MeisuiGain) != 0 ||
            Drain(95) != 45)
            throw new Exception("Typical opener and 120s examples must drain to zero when possible, with sub-50 remainder unchanged.");

        foreach (var stage in new[] { XaiverMudraProgress.AwaitingFirst, XaiverMudraProgress.AwaitingSingle })
        {
            if (XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(stage, 2260, false, 999) ||
                !XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(stage, 2260, false, 1000) ||
                XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(stage, 2260, true, 1000) ||
                XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(stage, 2265, false, 1000))
                throw new Exception("Release only a verified neutral, unconfirmed first input after a bounded wait.");
        }
        if (XaiverNinjaBurstPolicy.MayReleaseUnstartedMudra(XaiverMudraProgress.AwaitingSecond, 2260, false, 1000) ||
            !XaiverNinjaBurstPolicy.MayClearOwnedRabbit(XaiverMudraProgress.AwaitingSecond, true, 2272, 1000) ||
            XaiverNinjaBurstPolicy.MayClearOwnedRabbit(XaiverMudraProgress.Inactive, true, 2272, 1000) ||
            XaiverNinjaBurstPolicy.MayClearOwnedRabbit(XaiverMudraProgress.AwaitingSecond, false, 2272, 1000) ||
            XaiverNinjaBurstPolicy.MayClearOwnedRabbit(XaiverMudraProgress.AwaitingSecond, true, 2267, 1000) ||
            XaiverNinjaBurstPolicy.MayClearOwnedRabbit(XaiverMudraProgress.AwaitingSecond, true, 2272, 4501))
            throw new Exception("Never clear a manual, different-target, unknown, or expired mudra route.");

        // A preferred future burst/mudra setup that has not started cannot block a legal ranged GCD.
        foreach (float distance in new[] { 3.001f, 4f, 4.01f, 10f, 20f })
        {
            if (!XaiverNinjaBurstPolicy.CanUseRangedFallback(true, false, false, distance, false, true, true))
                throw new Exception("Ninja's opted-in idle ranged fallback must continue while waiting for a future burst.");
            if (XaiverNinjaBurstPolicy.CanUseRangedFallback(false, false, false, distance, false, true, true) ||
                XaiverNinjaBurstPolicy.CanUseRangedFallback(true, true, false, distance, false, true, true) ||
                XaiverNinjaBurstPolicy.CanUseRangedFallback(true, false, true, distance, false, true, true) ||
                XaiverNinjaBurstPolicy.CanUseRangedFallback(true, false, false, distance, false, false, true) ||
                XaiverNinjaBurstPolicy.CanUseRangedFallback(true, false, false, distance, false, true, false))
                throw new Exception("Ninja fallback must not bypass opt-in, active sequence, pending receipt, GCD, or engagement.");
        }
        foreach (float distance in new[] { 0f, 3f, 20.01f, float.NaN })
            if (XaiverNinjaBurstPolicy.CanUseRangedFallback(true, false, false, distance, distance <= 3, true, true))
                throw new Exception("Ninja fallback must respect melee reach and native maximum range.");

        if (XaiverNinjaBurstPolicy.CanSpendMudra(1, true, false, false, 0) ||
            !XaiverNinjaBurstPolicy.CanSpendMudra(2, true, false, false, 0) ||
            !XaiverNinjaBurstPolicy.CanSpendMudra(1, true, true, false, 0) ||
            !XaiverNinjaBurstPolicy.CanSpendMudra(0, true, false, true, 0) ||
            !XaiverNinjaBurstPolicy.CanSpendMudra(1, true, false, false, 6) ||
            XaiverNinjaBurstPolicy.CanSpendMudra(0, false, false, false, 0))
            throw new Exception("Preserve one mudra outside enabled burst setup, not during Kassatsu or active burst.");

        if (XaiverNinjaBurstPolicy.MudraRefillSeconds(20, 18) != 2 ||
            XaiverNinjaBurstPolicy.MudraRefillSeconds(40, 38) != 2 ||
            XaiverNinjaBurstPolicy.MudraRefillSeconds(40, 2) != 18 ||
            XaiverNinjaBurstPolicy.MudraRefillSeconds(2.5f, 1) is not null ||
            XaiverNinjaBurstPolicy.MudraRefillSeconds(20, float.NaN) is not null ||
            !XaiverNinjaBurstPolicy.HasMudraChargePressure(2, null, 2.5f) ||
            !XaiverNinjaBurstPolicy.HasMudraChargePressure(1, 5.1f, 0, 2.5f) ||
            XaiverNinjaBurstPolicy.HasMudraChargePressure(1, 5.3f, 0, 2.5f) ||
            !XaiverNinjaBurstPolicy.HasMudraChargePressure(1, 6.1f, 1, 2.5f) ||
            XaiverNinjaBurstPolicy.HasMudraChargePressure(1, null, 2.5f) ||
            XaiverNinjaBurstPolicy.HasMudraChargePressure(0, 0, 2.5f) ||
            !XaiverNinjaBurstPolicy.CanSpendMudra(1, true, false, false, 0, chargePressure: true) ||
            XaiverNinjaBurstPolicy.CanSpendMudra(0, false, false, false, 0, chargePressure: true) ||
            XaiverNinjaBurstPolicy.KeepsImminentStrike(true, true, 12) ||
            !XaiverNinjaBurstPolicy.KeepsImminentStrike(true, true, 4.5f) ||
            !XaiverNinjaBurstPolicy.KeepsImminentStrike(true, false, 12))
            throw new Exception("Spend real shared charges before cap without guessing recharge, spending zero, or losing expiring Shadow Walker.");

        if (XaiverNinjaBurstPolicy.ShouldSpendKassatsu(12, 0, true, 3, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldSpendKassatsu(12, 0, true, 8, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldSpendKassatsu(12, 10, true, 3, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldSpendKassatsu(5.1f, 0, true, 0, 2.5f) ||
            !XaiverNinjaBurstPolicy.ShouldSpendKassatsu(12, 0, false, null, 2.5f) ||
            XaiverNinjaBurstPolicy.ShouldSpendKassatsu(0, 10, true, 0, 2.5f) ||
            XaiverNinjaBurstPolicy.ShouldSpendKassatsu(1.24f, 10, true, 0, 2.5f))
            throw new Exception("Kassatsu may wait for a real burst, but must spend before expiry even with zero paid charges.");

        if (!XaiverNinjaBurstPolicy.KeepsSuitonPin(20, 21, 15, false, false) ||
            !XaiverNinjaBurstPolicy.KeepsSuitonPin(20, 21, 0, true, false) ||
            XaiverNinjaBurstPolicy.KeepsSuitonPin(20, 21, 0, false, false) ||
            XaiverNinjaBurstPolicy.KeepsSuitonPin(20, 21, 15, false, true))
            throw new Exception("A target change cannot turn a pending pinned setup into an unpinned free proc.");

        if (!XaiverNinjaBurstPolicy.IsNinjutsuGcd(2271) || !XaiverNinjaBurstPolicy.IsNinjutsuGcd(18881) ||
            !XaiverNinjaBurstPolicy.IsNinjutsuGcd(2269) || XaiverNinjaBurstPolicy.IsNinjutsuGcd(2261) ||
            !XaiverWeaveBudget.CanWeave(0, 1.5f - XaiverNinjaBurstPolicy.AfterNinjutsuMilliseconds / 1000f, true) ||
            XaiverWeaveBudget.CanWeave(1, 1.5f, true))
            throw new Exception("Track actual Ninjutsu windows and never enable two short-cycle weaves.");

        if (!XaiverNinjaBurstPolicy.MeasuredNormalNinjutsu(2271, 1.5f) ||
            XaiverNinjaBurstPolicy.MeasuredNormalNinjutsu(18881, 1.5f) ||
            XaiverNinjaBurstPolicy.MeasuredNormalNinjutsu(2271, 2.12f) ||
            XaiverNinjaBurstPolicy.MeasuredNormalNinjutsu(2271, float.NaN) ||
            !XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(0, .78f, 0f) ||
            XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(0, .67f, 0f) ||
            XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(0, .78f, .11f) ||
            XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(0, .78f, 0f, .8f) ||
            XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(0, .78f, 0f, float.NaN) ||
            XaiverNinjaBurstPolicy.CanWeaveAfterNinjutsu(1, 1.2f, 0f))
            throw new Exception("Use a single safe weave only on a confirmed 1.5s ninjutsu clock, never on a TCJ morph.");

        var paidOrFreeStrikeExpected = XaiverNinjaBurstPolicy.DreamStrikeExpected(false, true, 1, 2.12f,
            false, false, false, true);
        if (!paidOrFreeStrikeExpected ||
            XaiverNinjaBurstPolicy.DreamStrikeExpected(false, true, 8, 2.12f, false, false, false, true) ||
            XaiverNinjaBurstPolicy.DreamStrikeExpected(false, true, 0, 2.12f, false, false, false, false) ||
            XaiverNinjaBurstPolicy.DreamStrikeExpected(false, false, 0, 2.12f, true, false, false, false) ||
            !XaiverNinjaBurstPolicy.DreamStrikeExpected(true, false, null, 2.12f, false, false, false, false) ||
            XaiverNinjaBurstPolicy.DreamWeave(0, 0, paidOrFreeStrikeExpected, false, 100, false, 2.12f) !=
                XaiverNinjaBurstPolicy.DreamTiming.Hold ||
            XaiverNinjaBurstPolicy.DreamWeave(0, 0, paidOrFreeStrikeExpected, false, 4250, false, 2.12f) !=
                XaiverNinjaBurstPolicy.DreamTiming.Filler ||
            XaiverNinjaBurstPolicy.DreamWeave(14, 18, false, false, 5100, true, 2.12f) !=
                XaiverNinjaBurstPolicy.DreamTiming.Burst ||
            XaiverNinjaBurstPolicy.DreamWeave(0, 0, false, false, 0, false, 2.12f) !=
                XaiverNinjaBurstPolicy.DreamTiming.Filler)
            throw new Exception("Confirmed Dream is available throughout the current burst, not just in its last seconds.");

        if (!XaiverNinjaBurstPolicy.IsRearTrickPositional(2258, 91, true, true) ||
            XaiverNinjaBurstPolicy.IsRearTrickPositional(2258, 92, true, true) ||
            XaiverNinjaBurstPolicy.IsRearTrickPositional(36958, 91, true, true) ||
            XaiverNinjaBurstPolicy.IsRearTrickPositional(2258, 17, true, true) ||
            XaiverNinjaBurstPolicy.IsRearTrickPositional(2258, 91, false, true) ||
            XaiverNinjaBurstPolicy.IsRearTrickPositional(2258, 91, true, false) ||
            !XaiverNinjaBurstPolicy.MayWaitForRearTrick(1.2f, 1.51f) ||
            XaiverNinjaBurstPolicy.MayWaitForRearTrick(1.19f, 5f) ||
            XaiverNinjaBurstPolicy.MayWaitForRearTrick(1.4f, 1.5f) ||
            XaiverNinjaBurstPolicy.MayWaitForRearTrick(float.NaN, 5f))
            throw new Exception("Legacy rear Trick can only briefly wait for an exact, admitted weave while Shadow Walker persists.");

        if (XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2260, 2259, 2261, 2263) ||
            XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2260, 18882, 0, 0) ||
            !XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2268, 2259, 2261, 2263) ||
            !XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2272, 2259, 2261, 2263) ||
            !XaiverNinjaBurstPolicy.HasNativeSequenceMorph(16491, 2259, 2261, 2263) ||
            !XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2260, 2259, 18874, 2263) ||
            !XaiverNinjaBurstPolicy.HasNativeSequenceMorph(2260, 2259, 2261, 18879))
            throw new Exception("Verified Ninjutsu and TCJ morphs inhibit positional movement even before native statuses arrive.");

        var nextTcjIsStillMorphed = XaiverNinjaBurstPolicy.HasNativeTenChiJinMorph(0, Tcj.Raiton, 0);
        var stitched = XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(true, Tcj.FumaTen, 850, nextTcjIsStillMorphed)
            ? Tcj.FumaTen : 0u;
        if (Tcj.Next(0, Tcj.Raiton, 0, false, stitched) != Tcj.Raiton ||
            Tcj.Next(0, Tcj.Raiton, 0, false, 0) != 0 ||
            XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(false, Tcj.FumaTen, 850, true) ||
            XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(true, Tcj.FumaTen, 850, false) ||
            XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(true, Tcj.FumaTen, 1800, true) ||
            XaiverNinjaBurstPolicy.KeepAcceptedTenChiJinStage(true, 2265, 850, true))
            throw new Exception("A transient missing TCJ status must not stall the observed second stage, but recovery must be bounded.");

        var huton = XaiverMudraRoute.Huton;
        if (XaiverMeleeLivePolicy.MudraStarter(huton) != "Jin" ||
            XaiverMeleeLivePolicy.MudraSecond(huton) != "Chi" ||
            XaiverMeleeLivePolicy.MudraThird(huton) != "Ten" ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingSecond, huton, "Raiton") != XaiverMudraDecision.EnterTen ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, huton, "Huton") != XaiverMudraDecision.Cast ||
            XaiverMeleeLivePolicy.NextMudra(XaiverMudraProgress.AwaitingThird, huton, "Suiton") != XaiverMudraDecision.Reject)
            throw new Exception("AoE shadow preparation must confirm Jin, Chi, Ten, and the real Huton row.");

        if (!Tcj.HoldForKassatsu(true, true, false, false, null) ||
            !Tcj.HoldForKassatsu(true, false, true, false, 60) ||
            !Tcj.HoldForKassatsu(false, false, false, true, 59) ||
            !Tcj.HoldForKassatsu(true, false, false, false, 2.5f) ||
            Tcj.HoldForKassatsu(true, false, false, false, 2.51f) ||
            Tcj.HoldForKassatsu(false, false, false, false, 1) ||
            Tcj.HoldForKassatsu(true, false, false, false, 59))
            throw new Exception("Choose Kassatsu first, confirm its proc, complete its Ninjutsu, and don't hold TCJ for a disabled or far cooldown.");

        if (!Tcj.PrioritizeOpening(true, 9500, 11) || !Tcj.PrioritizeOpening(true, 13_000, 3.25f) ||
            Tcj.PrioritizeOpening(true, 9500, 0) || Tcj.PrioritizeOpening(true, 47_000, 12) ||
            Tcj.PrioritizeOpening(false, 9500, 11) ||
            !Tcj.AllowUnalignedAfterOpeningDelay(true, 20_000, null, false) ||
            Tcj.AllowUnalignedAfterOpeningDelay(true, 21_000, 4, false) ||
            Tcj.AllowUnalignedAfterOpeningDelay(true, 21_000, null, true))
            throw new Exception("Do not spend TCJ before the personal burst, or defer indefinitely if setup cannot occur.");

        if (!Tcj.CanStart(100, false, false, false, true, 16, 9, 45) ||
            !Tcj.CanStart(70, false, false, true, true, 3, 0, null) ||
            Tcj.CanStart(69, false, false, true, true, 3, 0, null) ||
            Tcj.CanStart(100, true, false, true, true, 3, 9, null) ||
            Tcj.CanStart(100, false, true, false, true, 3, 9, 45) ||
            Tcj.CanStart(100, false, false, true, true, 21, 9, null) ||
            Tcj.CanStart(100, false, false, false, true, 3, 0, 3) ||
            !Tcj.CanConvertShadowWalker(50, 15, true, 30) ||
            Tcj.CanConvertShadowWalker(51, 15, true, 30) ||
            Tcj.CanConvertShadowWalker(50, 15, true, 8))
            throw new Exception("Respect unlock, actual burst/range, separate mudra, and Ninki space.");
    }
}
