using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

/// <summary>Frozen-order alternatives, not a claim of server acceptance or increased damage.</summary>
internal static class XaiverDmuP5BatteryVariantReplayTests
{
    internal static void Run()
    {
        // Relative to preceding shared Drill use. The two earlier 50-Queen
        // attempts and all unchanged producer events are upstream assumptions.
        const int cleanOrDrillMs = 20_693, airMs = 23_195, wildfireMs = 24_358,
            lateQueenMs = 26_322, delayedDrillMs = 38_214, nextGcdMs = 40_716;
        float eta = (wildfireMs - cleanOrDrillMs) / 1000f;
        var window = XaiverBurstWindow.Forecast(eta, 0);
        var state = new XaiverBatteryInputs(eta, 2.502f, 0, null, null, null, false, 0,
            true, 2, 90, 10);
        Check(XaiverBatteryPlanner.PreferExactCombo(window, 90, comboReady: true) &&
            !XaiverBatteryPlanner.PreferExactCombo(window, 90, comboReady: false),
            "Variant B can prefer a genuinely ready finisher only; do not invent a combo.");
        Check(XaiverBatteryPlanner.Forecast(state).FirstOverflow == 0 &&
            XaiverBatteryPlanner.Forecast(state with { NextGain = 20 }).FirstOverflow == 10,
            "At 90, B's clean finisher reaches full with no initial overcap; D's Anchor overcaps ten.");
        Check(cleanOrDrillMs < airMs && airMs < wildfireMs && wildfireMs < lateQueenMs,
            "Variant B needs a legally confirmed Queen weave before Anchor; variant D is after Wildfire.");
        // Starting with zero charges after the preceding Drill, a 20 s
        // uninterrupted recharge guarantees at least one by the late slot.
        // This is availability only, not proof a charge was not capped in vivo
        // or that native lock accepted the proposed weave/GCD.
        Check(delayedDrillMs >= 20_000 && delayedDrillMs < 40_000 &&
            delayedDrillMs < nextGcdMs, "Delayed Drill precedes the next modeled GCD with one worst-case recharge.");
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }
}
