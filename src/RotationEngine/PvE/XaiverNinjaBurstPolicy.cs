namespace XaiverRotation.Engine;

/// <summary>Ninja burst admission and scheduling. Every chosen row still requires native readiness.</summary>
public static class XaiverNinjaBurstPolicy
{
    public const int PollMilliseconds = 30;
    public const int AfterInputMilliseconds = 90;
    public const int AfterNinjutsuMilliseconds = 90;
    public const float KassatsuDurationSeconds = 15;
    private const float NinjutsuQueueMarginSeconds = .05f;
    public const uint RearTrickAction = 2258;
    public const uint NinjutsuAction = 2260;
    public const uint RabbitMediumAction = 2272;
    public const long UnstartedMudraTimeoutMilliseconds = 1000;
    public const long MudraRecoveryBackoffMilliseconds = 2500;

    // A locally dispatched first input that never changed the verified native slot
    // must not occupy the rotation for its whole old 4.5-second sequence timeout.
    // The live caller has already waited for any pending action receipt/animation lock.
    public static bool MayReleaseUnstartedMudra(XaiverMudraProgress progress, uint adjustedNinjutsu,
        bool nativeMudraActive, long age) =>
        progress is XaiverMudraProgress.AwaitingFirst or XaiverMudraProgress.AwaitingSingle &&
        adjustedNinjutsu == NinjutsuAction && !nativeMudraActive && age >= UnstartedMudraTimeoutMilliseconds;

    // Rabbit is an actual native failure form, not a guessed continuation. Only clear a
    // sequence owned by this rotation; never take over a manual sequence or a changed target.
    public static bool MayClearOwnedRabbit(XaiverMudraProgress progress, bool sameTarget,
        uint adjustedNinjutsu, long age) => progress != XaiverMudraProgress.Inactive && sameTarget &&
        adjustedNinjutsu == RabbitMediumAction && age is >= 0 and <= 4500;

    // Only result rows actually admitted by the owned normal routes (including
    // bounded Rabbit recovery); TCJ and unsupported manual Hyoton/Doton remain untouched.
    public static bool IsOwnedNormalNinjutsuResult(uint row) =>
        row is 2265 or 2266 or 2267 or 2269 or 2271 or 2272 or 16491 or 16492;

    public static bool HasNativeSequenceMorph(uint ninjutsu, uint ten, uint chi, uint jin) =>
        ninjutsu is 2265 or 2266 or 2267 or 2268 or 2269 or 2270 or 2271 or 2272 or 16491 or 16492 ||
        HasNativeTenChiJinMorph(ten, chi, jin);

    // These TCJ-only rows include alternate native transformations that are not
    // selected by the automatic routes, but still mean movement is unsafe.
    public static bool HasNativeTenChiJinMorph(uint ten, uint chi, uint jin) =>
        ten is >= 18873 and <= 18881 || chi is >= 18873 and <= 18881 || jin is >= 18873 and <= 18881;

    public static bool KeepAcceptedTenChiJinStage(bool pinned, uint accepted, long sinceAccepted, bool hasNativeMorph) =>
        pinned && hasNativeMorph && sinceAccepted is >= 0 and < 1800 &&
        XaiverNinjaTenChiJin.VariantName(accepted) is not null;

    public static bool IsRearTrickPositional(uint row, int level, bool sameTargetShadow, bool sameTarget) =>
        row == RearTrickAction && level is >= 18 and < 92 && sameTargetShadow && sameTarget;

    public static bool MayWaitForRearTrick(float weaveRemaining, float shadowSeconds) =>
        float.IsFinite(weaveRemaining) && weaveRemaining is >= 1.2f and <= 3.5f &&
        float.IsFinite(shadowSeconds) && shadowSeconds > 1.5f;

    // Opening thresholds are measured from combat start, never from plugin enable or revival.
    public static bool OpeningDelay(long encounterStartedAt, long now, bool openerEnabled, int milliseconds) =>
        openerEnabled && encounterStartedAt >= 0 && now >= encounterStartedAt &&
        now - encounterStartedAt < milliseconds;

    public static bool HoldOpeningStrikeForTeam(bool openingOverlap, bool teamNativeReady,
        bool roomForTeamNinki, bool canDumpNinki, float shadowWalkerSeconds) =>
        openingOverlap && teamNativeReady && (roomForTeamNinki || canDumpNinki) &&
        float.IsFinite(shadowWalkerSeconds) && shadowWalkerSeconds > 3f;

    public enum DreamTiming { Hold, Filler, Burst }

    public static bool DreamPartnerImminent(float? remaining, float cycle) =>
        remaining is float seconds && float.IsFinite(seconds) && seconds >= 0 &&
        seconds <= 2 * MudraGcdSeconds(cycle);

    public static bool DreamStrikeExpected(bool pendingPersonalEffect, bool strikeEnabledInRange,
        float? strikeRecast, float cycle, bool hasShadowWalker, bool pendingShadowWalker,
        bool paidShadowSetup, bool kassatsuShadowSetup) =>
        pendingPersonalEffect || strikeEnabledInRange && DreamPartnerImminent(strikeRecast, cycle) &&
        (hasShadowWalker || pendingShadowWalker || paidShadowSetup || kassatsuShadowSetup);

    // Dream is an independent damage weave. Align it with a demonstrated burst (or a near,
    // credible setup), but never wait indefinitely for a debuff or hold any GCD.
    public static DreamTiming DreamWeave(float personal, float team, bool strikeExpected,
        bool teamExpected, long readyAge, bool opening, float cycle)
    {
        if (float.IsFinite(personal) && personal > 0) return DreamTiming.Burst;
        var teamActive = float.IsFinite(team) && team > 0;
        var gcd = MudraGcdSeconds(cycle);
        if (teamActive && team <= gcd + .25f) return DreamTiming.Burst;
        var maximumHold = opening ? 8500 : (long)(2 * gcd * 1000);
        if (readyAge >= 0 && readyAge < maximumHold &&
            (strikeExpected || teamExpected && !teamActive))
            return DreamTiming.Hold;
        return teamActive ? DreamTiming.Burst : DreamTiming.Filler;
    }

    // In an admitted personal burst, safety/routing matter more than an ordinary charge-refill goal.
    public static bool PreferBurstOverMudraCap(bool pressure, float burstSeconds,
        bool shadowWalker, float? strikeRecast) =>
        !pressure || burstSeconds > 1.5f || shadowWalker && strikeRecast is >= 0 and <= 5;

    // Both ordinary and TCJ ninjutsu have native GCD group 58, but their own
    // recasts are 1.5s and 1.0–1.5s, not Spinning Edge's nominal 2.5s.
    public static bool IsNinjutsuGcd(uint row) => row is 2265 or 2266 or 2267 or 2269 or 2270 or 2271 or
        16491 or 16492 or 18873 or 18875 or 18876 or 18877 or 18880 or 18881;

    // Normal 1.5s ninjutsu uses the actual native remaining time and the normal
    // ability lock plus queue margin. No fallback to a guessed clock or a second weave.
    public static bool MeasuredNormalNinjutsu(uint row, float cycle) =>
        cycle is >= 1.4f and <= 1.6f && row is 2265 or 2266 or 2267 or 2269 or 2270 or 2271 or 16491 or 16492;

    public static bool CanWeaveAfterNinjutsu(int used, float remaining, float animationLock,
        float actionLock = XaiverWeaveBudget.DefaultAbilityLockSeconds) =>
        float.IsFinite(actionLock) && actionLock is >= .45f and <= 2f &&
        XaiverWeaveBudget.CheckWindow(used, remaining, true, animationLock, 1.5f,
            animationLock + actionLock + NinjutsuQueueMarginSeconds) == XaiverWeaveCheck.Allowed;

    // Activating the 60-second ability is separate from spending the enhanced mudra.
    // Shadow Walker, vulnerability and paid-mudra charges must not delay this activation.
    public static bool CanStartKassatsu(bool safeWeave, bool enabled, bool active, bool pending) =>
        safeWeave && enabled && !active && !pending;

    public static XaiverMudraRoute? PoweredRoute(bool area, int level, Func<XaiverMudraRoute, bool> allowed)
    {
        if (level >= 76)
        {
            var enhanced = area ? XaiverMudraRoute.Goka : XaiverMudraRoute.Hyosho;
            if (allowed(enhanced)) return enhanced;
        }
        // Above the trait breakpoint, powered Katon transforms into Goka rather than normal Katon.
        var common = area && level < 76 ? XaiverMudraRoute.Katon : XaiverMudraRoute.Raiton;
        if (allowed(common)) return common;
        if (common != XaiverMudraRoute.Raiton && allowed(XaiverMudraRoute.Raiton)) return XaiverMudraRoute.Raiton;
        return allowed(XaiverMudraRoute.Fuma) ? XaiverMudraRoute.Fuma : null;
    }

    public static bool MayPrepareShadowWithKassatsu(float kassatsu, float shadow, float burst, float? strikeRecast) =>
        float.IsFinite(kassatsu) && kassatsu is >= 2.8f and <= KassatsuDurationSeconds + .5f &&
        shadow == 0 && burst == 0 && strikeRecast is >= 0 and <= 10;

    public static bool ShouldUseRaijuBeforeMudra(XaiverMudraRoute route, int raijuStacks,
        float raijuSeconds, float cycle) =>
        raijuStacks is >= 1 and <= 3 &&
        (route == XaiverMudraRoute.Raiton && raijuStacks == 3 ||
            float.IsFinite(raijuSeconds) && raijuSeconds > 0 && raijuSeconds <= MudraGcdSeconds(cycle) + .2f);

    public static float? MudraRefillSeconds(float total, float elapsed, float secondsPerCharge = 20f)
    {
        // A valid native group can show one charge or the full two-charge clock.
        // Ignore the short hand-sign recast and do not use it to predict charges.
        if (!float.IsFinite(total) || !float.IsFinite(elapsed) || !float.IsFinite(secondsPerCharge) ||
            secondsPerCharge is < 19.5f or > 20.5f || elapsed < 0 || elapsed > total ||
            Math.Abs(total - secondsPerCharge) > .5f && Math.Abs(total - 2 * secondsPerCharge) > .5f)
            return null;
        var left = total - elapsed;
        if (left <= secondsPerCharge + .1f) return Math.Min(left, secondsPerCharge);
        return left - secondsPerCharge;
    }

    public static float MudraGcdSeconds(float cycle) =>
        float.IsFinite(cycle) && cycle is >= 1.8f and <= 3.5f ? cycle : 2.5f;

    public static bool HasMudraChargePressure(int charges, float? refillSeconds, float remaining, float cycle = 2.5f) =>
        charges == 2 || charges == 1 && refillSeconds is float refill && float.IsFinite(refill) &&
        float.IsFinite(remaining) && remaining is >= 0 and <= 3.5f && refill >= 0 &&
        refill <= remaining + 2 * MudraGcdSeconds(cycle) + .25f;

    public static bool ShouldSpendKassatsu(float kassatsu, float burst, bool viableStrike, float? strikeLeft, float cycle)
    {
        if (!float.IsFinite(kassatsu) || kassatsu < 1.25f) return false; // Two inputs plus native confirmation.
        var twoGcds = 2 * MudraGcdSeconds(cycle);
        if (burst > 0 || kassatsu <= twoGcds + .25f) return true;
        // Hold only when a native-confirmed strike can land with enough time left to cast the free jutsu.
        return !viableStrike || strikeLeft is not float wait || !float.IsFinite(wait) ||
            wait < 0 || wait + twoGcds + .25f >= kassatsu;
    }

    // The opening script deliberately prevents Trick/Kunai until 6s. Only
    // relieve real paid-charge pressure during that artificial wait when a
    // complete normal Ninjutsu and a subsequent strike weave still fit. Never
    // override an already available strike, a short Shadow Walker deadline,
    // an unknown recharge, or an enhanced/three-sign setup.
    public static bool CanRelieveOpeningMudraCap(bool pressure, long elapsedMilliseconds,
        int charges, float? refillSeconds, float shadowSeconds, XaiverMudraRoute route)
    {
        if (!pressure || elapsedMilliseconds is < 0 or >= 6000 ||
            !float.IsFinite(shadowSeconds) || shadowSeconds <= 5f ||
            route is not (XaiverMudraRoute.Fuma or XaiverMudraRoute.Katon or XaiverMudraRoute.Raiton))
            return false;
        var untilStrike = (6000 - elapsedMilliseconds) / 1000f;
        // Normal signs have 0.5s recast and ninjutsu 1.5s;
        // reserve a conservative additional receipt/animation/weave margin.
        var routeBudget = route == XaiverMudraRoute.Fuma ? 2.5f : 3f;
        return untilStrike >= routeBudget && shadowSeconds > untilStrike + 1f &&
            (charges == 2 || charges == 1 && refillSeconds is float refill &&
             float.IsFinite(refill) && refill >= 0 && refill <= Math.Min(routeBudget, untilStrike));
    }

    public static bool KeepsImminentStrike(bool holdStrike, bool chargePressure, float shadowWalkerSeconds) =>
        holdStrike && (!chargePressure || !float.IsFinite(shadowWalkerSeconds) || shadowWalkerSeconds <= 5f);

    // Burst preparation is a preference, not an action already accepted by the client.
    // Once the preferred GCD failed admission, an opted-in legal ranged GCD must
    // remain available. Never interrupt actual native sequences or pending receipts.
    public static bool CanUseRangedFallback(bool enabled, bool nativeSequence, bool awaitingReceipt,
        float distance, bool near, bool gcdReady, bool targetEngaged) =>
        enabled && !nativeSequence && !awaitingReceipt &&
        XaiverMeleeUptime.MayUseRangedFiller(30, distance, near, gcdReady, targetEngaged);

    public static bool CanSpendMudra(int charges, bool canAlignStrike, bool preparesStrike,
        bool kassatsu, float burstRemaining, bool chargePressure = false) =>
        kassatsu || charges > 0 && (preparesStrike || !canAlignStrike || burstRemaining > 1.5f || charges >= 2 || chargePressure);

    public static bool KeepsSuitonPin(ulong pin, ulong currentTarget, float shadowSeconds, bool awaiting, bool expired) =>
        pin != 0 && !expired && (shadowSeconds > 0 || awaiting) && (currentTarget != 0);
}
