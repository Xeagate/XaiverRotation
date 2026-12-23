namespace XaiverRotation.Engine;

public readonly record struct XaiverBatteryInputs(float? NextBurstSeconds, float GcdSeconds, float FirstGcdSeconds,
    float? AirAnchorReady, float? ChainSawReady, float? DrillReady, bool CanFollowWithExcavator,
    float ExcavatorProcSeconds, bool CanBuildCombo, int ComboStep, int Battery, int NextGain,
    XaiverBatteryHeat Heat = default, int DrillCharges = -1, bool ObservedExcavatorReady = false);

public enum XaiverBatteryProducer { None, AirAnchor, ChainSaw, Excavator, CleanShot }

public readonly record struct XaiverBatteryRefill(int BatteryBeforeBurst, int GcdsEvaluated,
    float? SecondsToFull, XaiverBatteryProducer[] Producers);

public readonly record struct XaiverBatteryHeat(bool Enabled, int Gauge, float ReadyAt, float FreeUntil,
    float OverheatUntil, int RemainingShots, bool Area);

public readonly record struct XaiverBatteryPlan(bool HasForecast, int HoldBattery, int RebuildBattery, int FirstOverflow)
{
    public int? RebuildBeforeBurstWeave { get; init; }
    public int? BatteryBeforeBurst { get; init; }
    public int? BatteryByActiveDeadline { get; init; }
    public bool CanRebuild => HasForecast && RebuildBattery == 100;
}

public readonly record struct XaiverBatteryHorizon(bool Known, int Windows, int FullWindows,
    int OddMinuteSummons, float FirstWindowAt, float LastWindowAt);

// One schedule cycle per actual Wildfire, never per elapsed fight minute.
public struct XaiverQueenSchedule
{
    public int Cycle { get; private set; }
    public int OffWindowSpends { get; private set; }
    public bool OpeningQueenConfirmed { get; private set; }
    private long lastCastAt;

    public void ObserveWildfire(long now, float? recast, bool verifiedOpener)
    {
        if (recast is not float remaining || !float.IsFinite(remaining) || remaining is < 105 or > 120)
            return;
        var castAt = now - (long)((120 - remaining) * 1000);
        if (Cycle == 0 ? !verifiedOpener : castAt - lastCastAt < 115_000) return;
        Cycle++;
        lastCastAt = castAt;
        OffWindowSpends = 0;
    }

    public void ConfirmQueenSpend(XaiverBurstPhase phase, bool opening60 = false)
    {
        if (opening60 && !OpeningQueenConfirmed && Cycle <= 1)
        {
            // The opener may be confirmed before Wildfire or a frame after its status changes.
            // Neither consumes the separate first transition slot.
            OpeningQueenConfirmed = true;
            return;
        }
        if (Cycle > 0 && phase == XaiverBurstPhase.Building)
            OffWindowSpends++;
    }
}

// Receipt-only bridge across frames where no attackable target exists. Never
// manufacture a phase or a summon from an elapsed encounter clock.
public readonly record struct XaiverQueenReceipt(long AcceptedAt, int Battery,
    int Cycle, XaiverBurstPhase Phase, bool Opening60)
{
    public bool Confirms(long now, int currentCycle, int remainingBattery,
        int lastSummonBattery, bool robotActive) =>
        Battery is >= 50 and <= 100 && Cycle == currentCycle &&
        now >= AcceptedAt && now - AcceptedAt < 1800 &&
        remainingBattery == 0 && lastSummonBattery == Battery && robotActive;
}

/// <summary>Slot-based projection for one stable-target interval, refreshed from live recasts.
/// Does not assume that a projected cast landed, does not invent unknown tool recasts,
/// and targets two observed GCDs before burst, with at least five seconds for Queen's startup.</summary>
public static class XaiverBatteryPlanner
{
    public const float MaxCombatHorizonSeconds = 16 * 60;
    private const float BurstInterval = 120;
    private static float QueenLead(float gcdSeconds) => Math.Max(5f, 2 * gcdSeconds);
    private const float ShortGcd = 1.5f;
    private const int HyperchargeShots = 5;

    public static XaiverBatteryPlan Forecast(XaiverBatteryInputs a, float observedActiveSeconds = 0)
    {
        if (a.Battery is < 0 or > 100 || a.NextGain is not (0 or 10 or 20)) return default;
        var knownOverflow = Math.Max(0, a.Battery + a.NextGain - 100);
        if (!TryReadClock(a, out var burst))
            return new(false, a.Battery, 0, knownOverflow);

        var tools = new ToolTimeline(a);
        var held = CountUntil(tools, a.FirstGcdSeconds, burst - QueenLead(a.GcdSeconds), burst, a.GcdSeconds, a.Battery);
        var rebuilt = CountUntil(tools, a.FirstGcdSeconds, burst - QueenLead(a.GcdSeconds), burst, a.GcdSeconds, 0);
        // Keep the early setup and optional-spend guard conservative. Separately
        // include the last GCD before the observed window for the late-fill path.
        var beforeBurst = burst > 0
            ? CountUntil(tools, a.FirstGcdSeconds, MathF.BitDecrement(burst), burst, a.GcdSeconds, a.Battery)
            : (int?)null;
        var activeDeadline = float.IsFinite(observedActiveSeconds) && observedActiveSeconds is > 0 and <= 60
            ? observedActiveSeconds - QueenLead(a.GcdSeconds) : -1;
        var byActiveDeadline = activeDeadline >= 0
            ? CountUntil(tools, a.FirstGcdSeconds, activeDeadline, activeDeadline + 1, a.GcdSeconds, a.Battery)
            : (int?)null;
        return new(true, held, rebuilt, knownOverflow)
        {
            // Leave an actual weave before Wildfire, even when the usual early setup cutoff is missed.
            RebuildBeforeBurstWeave = a.Battery >= 90 && burst is >= 36 and <= 100 && rebuilt < 100
                ? CountUntil(tools, a.FirstGcdSeconds, burst - XaiverMachinistLivePolicy.MinimumWeaveSeconds, burst, a.GcdSeconds, 0)
                : null,
            BatteryBeforeBurst = beforeBurst,
            BatteryByActiveDeadline = byActiveDeadline,
        };
    }

    /// <summary>Forecast the observed next anchor and its subsequent windows, capped at 16 minutes
    /// from the current combat session's start. Future anchors are estimates and get recomputed.</summary>
    public static XaiverBatteryHorizon ForecastHorizon(XaiverBatteryInputs a, float combatElapsed)
    {
        if (a.Battery is < 0 or > 100 || !TryReadClock(a, out var first) ||
            !float.IsFinite(combatElapsed) || combatElapsed is < 0 or >= MaxCombatHorizonSeconds)
            return default;

        var limit = MaxCombatHorizonSeconds - combatElapsed;
        var firstAbsolute = combatElapsed + first;
        if (first > limit) return new(true, 0, 0, 0, firstAbsolute, firstAbsolute);
        var finalSlot = Math.Min(limit, first + (int)MathF.Floor((limit - first) / BurstInterval) * BurstInterval);
        var tools = new ToolTimeline(a);
        var battery = a.Battery;
        var nextWindow = first;
        var oddUsed = false;
        var windows = 0;
        var full = 0;
        var odd = 0;
        var lastAbsolute = firstAbsolute;

        // Burst setup is an oGCD event, not a point on the GCD grid. Process its
        // exact deadline even if no GCD lands there. On a tie, the GCD at the cutoff
        // counts, matching the inclusive boundary used by Forecast.
        float nextGcd = a.FirstGcdSeconds;
        float at = 0;
        while (nextWindow <= finalSlot + .01f)
        {
            var deadline = nextWindow - QueenLead(a.GcdSeconds);
            var cutoff = Math.Max(0, deadline);
            var untilWindow = nextWindow - at;
            if (!oddUsed && IsOffBurstSpendOpportunity(untilWindow, battery) &&
                CountUntil(tools, nextGcd, cutoff, nextWindow, a.GcdSeconds, 0) == 100)
            {
                battery = 0;
                oddUsed = true;
                odd++;
            }

            // A past deadline is processed at t=0, but a pending GCD at t=0
            // cannot retroactively supply Battery for that window.
            if (nextGcd <= at && nextGcd <= deadline)
            {
                battery = Math.Min(100, battery + tools.Advance(at, untilWindow, battery, a.GcdSeconds, out var interval));
                nextGcd = at + interval;
            }

            if (at >= cutoff)
            {
                windows++;
                lastAbsolute = combatElapsed + nextWindow;
                if (battery == 100)
                {
                    full++;
                    battery = 0;
                }
                nextWindow += BurstInterval;
                oddUsed = false;
            }
            var nextCutoff = Math.Max(0, nextWindow - QueenLead(a.GcdSeconds));
            // Also visit the beginning of the odd-minute eligibility band
            // without requiring a GCD at that instant.
            var nextOdd = nextWindow - 80;
            var nextEvent = Math.Min(nextGcd, nextCutoff);
            if (!oddUsed && nextOdd > at) nextEvent = Math.Min(nextEvent, nextOdd);
            at = nextEvent;
        }

        return new(true, windows, full, odd, firstAbsolute, lastAbsolute);
    }

    public static bool ObservedQueenSpend(int previousBattery, int battery, bool robotActive, bool nativeSubmissionPending) =>
        previousBattery is >= 50 and <= 100 && battery is >= 0 and <= 100 && battery < previousBattery &&
        (robotActive || nativeSubmissionPending);

    // A Queen can finish before the active burst ends. Keep the observed spend
    // until that burst actually ends instead of keying only on the pet lifetime.
    public static bool KeepActiveWindowSpend(bool windowActive, bool previousSpend, bool observedSpend) =>
        windowActive && (previousSpend || observedSpend);

    // Live decision still uses its current-window forecast. For the next Queen,
    // use its real observed recast after the current robot spends the gauge.
    public static XaiverBatteryInputs NextCycleInputs(XaiverBatteryInputs current, float? nativeRecast,
        bool runningCurrentWindow, bool spendConfirmed) =>
        runningCurrentWindow && spendConfirmed
            ? current with { NextBurstSeconds = nativeRecast is > 0 and <= 120 ? nativeRecast : null }
            : current;

    public static XaiverBatteryProducer[] ForecastProducers(XaiverBatteryInputs input) =>
        ForecastRefill(input)?.Producers ?? [];

    // Report the complete route until 100 or until the observed burst clock expires.
    // Every simulated slot starts from the current gauge, combo, statuses and recasts.
    public static XaiverBatteryRefill? ForecastRefill(XaiverBatteryInputs input)
    {
        if (input.Battery is < 0 or > 100 || !TryReadClock(input, out var burst) || burst <= 0) return null;
        var tools = new ToolTimeline(input);
        var result = new List<XaiverBatteryProducer>(10);
        var battery = input.Battery;
        var gcds = 0;
        float? fullAt = battery == 100 ? 0 : null;
        for (var at = input.FirstGcdSeconds; at < burst && battery < 100;)
        {
            var gain = tools.Advance(at, burst - at, battery, input.GcdSeconds, out var interval, out var producer);
            gcds++;
            battery = Math.Min(100, battery + gain);
            if (producer != XaiverBatteryProducer.None) result.Add(producer);
            if (battery == 100) fullAt = at;
            at += interval;
        }
        return new(battery, gcds, fullAt, result.ToArray());
    }

    public static bool ExcavatorSurvivesToGcd(float remaining, float nextGcd) =>
        remaining is > 0 and <= 31 && nextGcd is >= 0 and <= 5 && remaining > nextGcd;

    // The gauge describes *now*, not the weaponskill at the end of this weave.
    // A known overheat exit can expose a +20 tool. Do not infer a tool from a
    // later slot, bypass the two-GCD refill deadline, or assume a Queen debit.
    public static XaiverBatteryProducer OverheatExitTool(XaiverBatteryInputs input, float ownStatusSeconds)
    {
        var heat = input.Heat;
        var at = input.FirstGcdSeconds;
        const float margin = .25f;
        if (input.NextGain != 0 || input.Battery is not (90 or 100) || heat.Area ||
            !TryReadClock(input, out var burst) || burst is < 36 or >= 90 ||
            at < XaiverMachinistLivePolicy.MinimumWeaveSeconds || at > input.GcdSeconds ||
            heat.RemainingShots is < 1 or > 5 ||
            !float.IsFinite(ownStatusSeconds) || ownStatusSeconds <= 0 ||
            !float.IsFinite(heat.OverheatUntil) || heat.OverheatUntil <= 0 ||
            Math.Abs(ownStatusSeconds - heat.OverheatUntil) > margin ||
            Math.Max(ownStatusSeconds, heat.OverheatUntil) + margin >= at)
            return XaiverBatteryProducer.None;

        var tools = new ToolTimeline(input);
        var gain = tools.Advance(at, burst - at, input.Battery, input.GcdSeconds, out _, out var first);
        if (gain != 20 || (first == XaiverBatteryProducer.Excavator &&
            (!input.ObservedExcavatorReady || input.ExcavatorProcSeconds <= at + margin)))
            return XaiverBatteryProducer.None;
        return Forecast(input).CanRebuild ? first : XaiverBatteryProducer.None;
    }

    // Only reconsider a rejected second transition. Never manufacture a spend
    // from the projection: the live adapter still needs native acceptance and debit.
    public static int? TransitionOverflowRefill(XaiverQueenSchedule schedule, XaiverBatteryInputs input,
        float? barrelRecast)
    {
        var at = input.FirstGcdSeconds;
        if (schedule.Cycle < 2 || schedule.OffWindowSpends != 1 ||
            input.Battery is not (90 or 100) || input.NextGain is not (10 or 20) ||
            input.Battery + input.NextGain <= 100 || !TryReadClock(input, out var burst) ||
            // A five-shot sequence can push the first capped finisher past
            // 36s. Reserve the extra room (>28s) for an actual cap only.
            burst is <= 28 or > 78 || (input.Battery < 100 && burst < 36) ||
            at < XaiverMachinistLivePolicy.MinimumWeaveSeconds || at > input.GcdSeconds ||
            !input.CanBuildCombo || input.ComboStep is < 0 or > 2 || !input.CanFollowWithExcavator ||
            input.AirAnchorReady is not (>= 0 and <= 41) || input.ChainSawReady is not (>= 0 and <= 61) ||
            input.DrillReady is not (>= 0 and <= 21) || input.DrillCharges is < 0 or > 2 ||
            !input.Heat.Enabled || input.Heat.Area || input.Heat.RemainingShots != 0 ||
            input.Heat.OverheatUntil != 0 || input.Heat.Gauge is < 0 or > 100 ||
            input.Heat.ReadyAt is not (>= 0 and <= 11) || input.Heat.FreeUntil != 0 ||
            input.ExcavatorProcSeconds != 0 || input.ObservedExcavatorReady)
            return null;

        // Account for the same paid Heat hold as the live recurring burst.
        // An unknown/late Barrel grants no extra paid-Heat reservation.
        var tools = new ToolTimeline(input, barrelRecast);
        var probe = tools;
        if (probe.Advance(at, burst - at, 0, input.GcdSeconds, out _) != input.NextGain)
            return null;
        var late = CountUntil(tools, at, burst - XaiverMachinistLivePolicy.MinimumWeaveSeconds,
            burst, input.GcdSeconds, 0);
        // An imminent, verified generator is already a deadline. Don't wait
        // for a cap timer, but keep enough projected for a legal next Queen.
        // A partial refill can delay her and must never be reported as full.
        return late >= 50 ? late : null;
    }

    private static bool TryReadClock(XaiverBatteryInputs a, out float next)
    {
        next = a.NextBurstSeconds.GetValueOrDefault(float.NaN);
        return float.IsFinite(next) && next is >= 0 and <= BurstInterval &&
            float.IsFinite(a.GcdSeconds) && a.GcdSeconds is >= 1.9f and <= 3.5f &&
            float.IsFinite(a.FirstGcdSeconds) && a.FirstGcdSeconds is >= 0 and <= 15;
    }

    private static int CountUntil(ToolTimeline tools, float first, float horizon, float burst, float gcd, int battery)
    {
        for (var at = first; at <= horizon && battery < 100;)
        {
            battery = Math.Min(100, battery + tools.Advance(at, burst - at, battery, gcd, out var interval));
            at += interval;
        }
        return battery;
    }

    public static bool PreferExactCombo(XaiverBurstForecast window, int observedBattery, bool comboReady) =>
        comboReady && observedBattery == 90 &&
        (window.Phase is XaiverBurstPhase.Ready or XaiverBurstPhase.Active || window.SecondsToWindow is > 0 and <= 12);

    // Compare both paths near the burst: delay only a voluntary Hypercharge whose shot sequence
    // would block a route that otherwise fills the Queen on time.
    public static bool ShouldDeferHypercharge(XaiverBatteryInputs input)
    {
        if (input.Battery is < 80 or >= 100 || !input.Heat.Enabled || input.Heat.RemainingShots != 0 ||
            !TryReadClock(input, out var burst) || burst is <= 0 or > 12 ||
            input.Heat.ReadyAt != 0 || (input.Heat.Gauge < 50 && input.Heat.FreeUntil <= 0))
            return false;
        var cast = input with { Heat = input.Heat with {
            Enabled = false, RemainingShots = HyperchargeShots, OverheatUntil = input.FirstGcdSeconds + 10
        }};
        var wait = input with { Heat = input.Heat with { Enabled = false }};
        var deadline = burst - QueenLead(input.GcdSeconds);
        // Prefer the early target, but keep the old before-burst rescue if it is impossible.
        var cutoff = CountUntil(new ToolTimeline(wait), input.FirstGcdSeconds, deadline, burst,
            input.GcdSeconds, input.Battery) == 100 ? deadline : MathF.BitDecrement(burst);
        return CountUntil(new ToolTimeline(wait), input.FirstGcdSeconds, cutoff, burst, input.GcdSeconds, input.Battery) == 100 &&
               CountUntil(new ToolTimeline(cast), input.FirstGcdSeconds, cutoff, burst, input.GcdSeconds, input.Battery) < 100;
    }

    private struct ToolTimeline
    {
        private float air, saw, drill, expiringExcavator;
        private readonly bool hasExcavator, hasCombo;
        private int combo, heat, shots, drillCharges;
        private readonly bool chargedDrill;
        private float hyper, freeUntil, overheatUntil;
        private readonly bool canHypercharge, area;

        private readonly float? bankBarrel;

        public ToolTimeline(XaiverBatteryInputs a, float? bankBarrel = null)
        {
            this.bankBarrel = bankBarrel;
            air = ReadyAt(a.AirAnchorReady);
            saw = ReadyAt(a.ChainSawReady);
            chargedDrill = a.DrillCharges is >= 0 and <= 2;
            drillCharges = chargedDrill ? a.DrillCharges : 0;
            drill = chargedDrill && drillCharges == 2 ? float.PositiveInfinity : ReadyAt(a.DrillReady);
            hasExcavator = a.CanFollowWithExcavator;
            hasCombo = a.CanBuildCombo;
            expiringExcavator = (hasExcavator || a.ObservedExcavatorReady) && float.IsFinite(a.ExcavatorProcSeconds) &&
                a.ExcavatorProcSeconds is > 0 and <= 31 ? a.ExcavatorProcSeconds : -1;
            combo = Math.Clamp(a.ComboStep, 0, 2);
            canHypercharge = a.Heat.Enabled;
            area = a.Heat.Area;
            heat = Math.Clamp(a.Heat.Gauge, 0, 100);
            shots = Math.Clamp(a.Heat.RemainingShots, 0, HyperchargeShots);
            hyper = ReadyAt(a.Heat.ReadyAt);
            freeUntil = ClampDuration(a.Heat.FreeUntil, 60);
            overheatUntil = ClampDuration(a.Heat.OverheatUntil, 25);
        }

        public int Advance(float at, float secondsToBurst, int battery, float gcd, out float interval) =>
            Advance(at, secondsToBurst, battery, gcd, out interval, out _);

        public int Advance(float at, float secondsToBurst, int battery, float gcd, out float interval,
            out XaiverBatteryProducer producer)
        {
            producer = XaiverBatteryProducer.None;
            interval = gcd;
            if (at >= overheatUntil) shots = 0;
            var prepareQueen = secondsToBurst is >= 0 and <= 12 && battery is >= 80 and < 100;
            while (chargedDrill && drillCharges < 2 && at >= drill)
            {
                drillCharges++;
                drill = drillCharges == 2 ? float.PositiveInfinity : drill + 20;
            }
            var holdForTool = XaiverMachinistLivePolicy.ShouldProtectExcavator(expiringExcavator - at, 0, hasExcavator) ||
                XaiverMachinistLivePolicy.ShouldHoldHyperchargeForTools(
                Math.Max(0, drill - at), Math.Max(0, air - at), Math.Max(0, saw - at),
                chargedDrill ? drillCharges : -1);
            var free = freeUntil > at;
            if (shots == 0 && canHypercharge && at >= hyper && !prepareQueen && !holdForTool && (free || heat >= 50) &&
                !(bankBarrel is float barrel && barrel is >= 0 and <= 120 &&
                  XaiverMachinistLivePolicy.ShouldBankHeatForDouble(XaiverBurstWindow.Forecast(secondsToBurst, 0),
                      heat, Math.Max(0, freeUntil - at), Math.Max(0, barrel - at), recurring: true)))
            {
                if (free) freeUntil = 0;
                else heat -= 50;
                shots = HyperchargeShots;
                overheatUntil = at + 10;
                hyper = at + 10;
            }
            if (shots > 0)
            {
                // Mirror the live priority: save the expiring proc without spending an Overheat shot.
                if (XaiverMachinistLivePolicy.IsExcavatorExpiring(expiringExcavator - at, shortCycle: true))
                {
                    expiringExcavator = -1;
                    producer = XaiverBatteryProducer.Excavator;
                    return 20;
                }
                shots--;
                interval = ShortGcd;
                return 0;
            }

            if (hasCombo && combo == 2 && battery == 90 && prepareQueen)
                return AdvanceCombo(out producer);


            if (expiringExcavator > at)
            {
                expiringExcavator = -1;
                producer = XaiverBatteryProducer.Excavator;
                return 20;
            }
            if (at >= saw)
            {
                saw = at + 60;
                if (hasExcavator) expiringExcavator = at + 30;
                producer = XaiverBatteryProducer.ChainSaw;
                return 20;
            }
            if (at >= air)
            {
                air = at + 40;
                producer = XaiverBatteryProducer.AirAnchor;
                return 20;
            }
            if (chargedDrill && drillCharges > 0)
            {
                if (drillCharges == 2) drill = at + 20;
                drillCharges--;
                return 0;
            }
            if (!chargedDrill && at >= drill)
            {
                drill = at + 20;
                return 0;
            }
            if (hasCombo) return AdvanceCombo(out producer);
            if (area) heat = Math.Min(100, heat + 10);
            return 0;
        }

        private int AdvanceCombo(out XaiverBatteryProducer producer)
        {
            producer = XaiverBatteryProducer.None;
            heat = Math.Min(100, heat + 5);
            if (++combo < 3) return 0;
            combo = 0;
            producer = XaiverBatteryProducer.CleanShot;
            return 10;
        }

        private static float ClampDuration(float seconds, float maximum) =>
            float.IsFinite(seconds) ? Math.Clamp(seconds, 0, maximum) : 0;

        private static float ReadyAt(float? when) => when is float time && float.IsFinite(time) && time is >= 0 and <= 120
            ? time : float.PositiveInfinity;
    }

    // Model the standard odd-minute split, adapted to live recasts and confirmed spends.
    // No clock (e.g. reconnect without a verified first Wildfire) means no prescribed split.
    public static int StandardOddCycle(float elapsedSinceFirstWildfire, XaiverBurstForecast window)
    {
        if (window.Phase != XaiverBurstPhase.Building || window.SecondsToWindow is not float seconds ||
            !float.IsFinite(seconds) || seconds is < 36 or > 100 ||
            !float.IsFinite(elapsedSinceFirstWildfire) || elapsedSinceFirstWildfire < 0)
            return 0;
        var anchor = elapsedSinceFirstWildfire + seconds;
        if (anchor < 80 || anchor > MaxCombatHorizonSeconds + BurstInterval) return 0;
        var cycle = (int)MathF.Round(anchor / BurstInterval);
        // A large displacement from the original clock is not a stable standard cycle.
        return cycle > 0 && MathF.Abs(anchor - cycle * BurstInterval) <= 25 ? cycle : 0;
    }

    public static int StandardOddQueenTarget(int cycle, int spent, XaiverBurstForecast window)
    {
        if (cycle <= 0 || spent < 0 || window.Phase != XaiverBurstPhase.Building ||
            window.SecondsToWindow is not float seconds || !float.IsFinite(seconds)) return 0;
        if (cycle == 1) return spent == 0 && seconds is >= 36 and <= 100 ? 90 : 0;
        if (spent == 0 && seconds is >= 74 and <= 100) return 50;
        // If the early split was missed, fall back to measured overflow protection.
        return spent == 1 && seconds is >= 38 and <= 78 ? 60 + ((cycle - 2) % 3) * 10 : 0;
    }

    public static bool CanUseStandardOddQueen(int target, int observedBattery, XaiverBatteryPlan plan) =>
        target is 50 or 60 or 70 or 80 or 90 && observedBattery == target && plan.CanRebuild;

    public static bool IsOddMinuteQueen(XaiverBurstForecast window, int observedBattery, XaiverBatteryPlan plan) =>
        window.Phase == XaiverBurstPhase.Building &&
        window.SecondsToWindow is float secondsToBurst &&
        IsOffBurstSpendOpportunity(secondsToBurst, observedBattery) && plan.CanRebuild;

    // Spend off-window only in a bounded band when the observed tools and combo
    // independently project a return to full. The same gate drives live and replay.
    private static bool IsOffBurstSpendOpportunity(float secondsToBurst, int battery) =>
        secondsToBurst is >= 50 and <= 80 && battery is >= 80 and < 100;

    // 'Spend Resources' cannot spend a Queen that the observed rotation cannot refill on time.
    // A confirmed overflow and the special opener are handled by their own priority gates.
    public static bool AllowsOptionalQueenSpend(int observedBattery, XaiverBatteryPlan plan) =>
        observedBattery is >= 50 and <= 100 && plan.CanRebuild;

    public static bool ShouldFillBeforeQueen(XaiverBurstForecast window, int observedBattery) =>
        observedBattery is >= 50 and < 100 &&
        (window.Phase == XaiverBurstPhase.Ready ||
         (window.SecondsToWindow is > 0 and <= 12 && window.Phase is (XaiverBurstPhase.Preparing or XaiverBurstPhase.Building)));

    public static bool RecastFinishesBeforeNextGcd(float remaining, float secondsUntilGcd) =>
        float.IsFinite(remaining) && remaining >= 0 &&
        float.IsFinite(secondsUntilGcd) && secondsUntilGcd is > 0 and <= 5 &&
        remaining <= secondsUntilGcd;

    public static bool CanFillExactOddQueenWithCombo(int target, int battery, bool cleanShotReady,
        bool excavatorCanWait) =>
        (target is 60 or 70 or 80 or 90) && target - battery == 10 && cleanShotReady && excavatorCanWait;

    // Model the earliest legal opportunity after the +10 finisher, with a fresh
    // combo and empty gauge once the transition Queen's spend is confirmed.
    public static bool CanRefillAfterFirstTransitionCombo(XaiverBatteryInputs current) =>
        Forecast(current with
        {
            Battery = 0,
            ComboStep = 0,
            FirstGcdSeconds = current.FirstGcdSeconds + current.GcdSeconds,
            NextGain = 0,
            Heat = current.Heat with { Gauge = Math.Min(100, current.Heat.Gauge + 5) },
        }).CanRebuild;

    public static bool CanUseFirstTransitionQueen(XaiverQueenSchedule schedule, XaiverBurstForecast window,
        int battery, XaiverBatteryPlan plan) =>
        schedule.Cycle == 1 && schedule.OpeningQueenConfirmed && schedule.OffWindowSpends == 0 &&
        StandardOddQueenTarget(schedule.Cycle, schedule.OffWindowSpends, window) == 90 &&
        battery is >= 90 and <= 100 && plan.HasForecast &&
        (plan.CanRebuild || plan.RebuildBeforeBurstWeave == 100);

    public static bool AllowsObservedQueenSchedule(XaiverQueenSchedule schedule, XaiverBurstForecast window,
        int battery, XaiverBatteryPlan plan)
    {
        if (schedule.Cycle == 0) return true; // No observed opener: use adaptive defaults without inventing a cycle.
        if (window.Phase != XaiverBurstPhase.Building)
        {
            // Full is the first-burst target, not an indefinite veto. Once there
            // is a confirmed burst, permit the best actually reachable gauge.
            if (window.Phase == XaiverBurstPhase.Active && schedule.Cycle <= 2)
                return battery == 100 || LivePartialBurstQueen(window, battery, plan);
            return schedule.Cycle != 1 || battery == 100 &&
                window.Phase is (XaiverBurstPhase.Preparing or XaiverBurstPhase.Ready);
        }

        if (schedule.Cycle == 1) return CanUseFirstTransitionQueen(schedule, window, battery, plan);
        if (schedule.OffWindowSpends >= 2) return false;
        // At a measured overcap, a later transition may use the last real pre-burst weave,
        // even when the usual two-GCD setup deadline cannot be met. Keep the fallback
        // out of Preparing and do not count a producer after this weave cutoff.
        if (window.SecondsToWindow is >= 36 and <= 100 && plan.HasForecast &&
            ShouldSpendBeforeOverflow(battery, plan) && plan.RebuildBeforeBurstWeave == 100)
            return true;
        if (!LiveOffWindowQueen(window, battery, plan)) return false;
        int target = StandardOddQueenTarget(schedule.Cycle, schedule.OffWindowSpends, window);
        if (target != 0 && battery == target) return true;

        // If a later intended threshold was skipped, prevent measured overcap only
        // when the same live forecast still guarantees enough battery to refill.
        return schedule.Cycle > 1 && ShouldSpendBeforeOverflow(battery, plan);
    }

    // A known overcap always wins once the applicable transition gate is satisfied.
    public static bool LiveOffWindowQueen(XaiverBurstForecast window, int battery, XaiverBatteryPlan plan) =>
        window.Phase == XaiverBurstPhase.Building &&
        window.SecondsToWindow is >= 36 and <= 100 && battery is >= 50 and <= 100 && plan.CanRebuild;

    // Don't let the generic overflow override deploy a 90 Queen just before a
    // legal +20 GCD, when the higher gauge still leaves time for Queen's attacks.
    public static bool WaitForHigherBurstQueen(XaiverBurstForecast window, int battery, XaiverBatteryPlan plan) =>
        window.Phase == XaiverBurstPhase.Active && battery is >= 50 and < 100 &&
        plan.BatteryByActiveDeadline is int reachable && reachable > battery;

    public static bool LivePartialBurstQueen(XaiverBurstForecast window, int battery, XaiverBatteryPlan plan) =>
        window.Phase == XaiverBurstPhase.Active && battery is >= 50 and < 100 &&
        plan.BatteryByActiveDeadline is int reachable && battery >= reachable;

    public static bool ShouldSpendBeforeOverflow(int observedBattery, XaiverBatteryPlan plan) =>
        observedBattery is > 80 and <= 100 && plan.FirstOverflow > 0;

    public static bool QueenTakesNextLegalWeave(XaiverBurstForecast window, int observedBattery,
        XaiverBatteryPlan plan, bool allowGenericOdd = true) =>
        ShouldSpendBeforeOverflow(observedBattery, plan) ||
        (allowGenericOdd && IsOddMinuteQueen(window, observedBattery, plan)) ||
        observedBattery == 100 && (window.Phase is XaiverBurstPhase.Ready or XaiverBurstPhase.Active ||
            window.Phase == XaiverBurstPhase.Preparing && window.SecondsToWindow is > 0 and <= 6);
}
