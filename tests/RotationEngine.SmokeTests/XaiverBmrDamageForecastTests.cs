using static XaiverRotation.Engine.XaiverEncounterTiming;

namespace XaiverRotation.SmokeTests;

internal static class XaiverBmrDamageForecastTests
{
    internal static void Run()
    {
        static void Check(bool valid, string label)
        {
            if (!valid) throw new InvalidOperationException("BMR damage forecast: " + label);
        }
        Check(Nearest(Damage.Raidwide, 10, 4, 1, 1, 1) == new Forecast(4, Origin.TypedHint), "wrong type");
        Check(Nearest(Damage.Tankbuster, 8, 9, 1, 2, 1) == new Forecast(2, Origin.GeneralHint), "tank");
        Check(Nearest(Damage.Raidwide, null, null, 2, 2, 2) == new Forecast(2, Origin.GeneralHint), "raid");
        Check(Nearest(Damage.Raidwide, 4, 4, 2, 4, 2) == new Forecast(4, Origin.Timeline), "stable tie");
        Check(Nearest(Damage.Tankbuster, 3, null, null, null, null) == new Forecast(3, Origin.Timeline), "older BMR");
        foreach (int? kind in new int?[] { null, 0, 1, 3, 4, -1 })
        {
            Check(Nearest(Damage.Raidwide, null, null, kind, 2, 2) is null, "inconsistent type before");
            Check(Nearest(Damage.Raidwide, null, null, 2, 2, kind) is null, "inconsistent type after");
            Check(Nearest(Damage.Raidwide, null, null, kind, 2, kind) is null, "other type");
        }
        foreach (float? bad in new float?[] { null, float.NaN, float.PositiveInfinity, float.MaxValue, -1, 0, 121 })
        {
            Check(Nearest(Damage.Raidwide, bad, bad, 2, bad, 2) is null, "invalid");
            Check(Nearest(Damage.Raidwide, bad, 8, 2, bad, 2) == new Forecast(8, Origin.TypedHint), "skip invalid");
        }
        Check(Nearest((Damage)3, 1, 2, 3, 3, 3) is null, "unknown category");
        Check(ReadCountdown(3, 5, 2600) is null && ReadCountdown(.1f, 0, 101) is null, "stale");
        Console.WriteLine("PASS: BMR damage timers are read-only, source-labelled and kind-specific.");
    }
}
