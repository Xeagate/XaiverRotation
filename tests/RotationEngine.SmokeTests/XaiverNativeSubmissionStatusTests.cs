using Gate = XaiverRotation.Engine.XaiverNativeSubmissionStatus;

internal static class XaiverNativeSubmissionStatusTests
{
    internal static void Run()
    {
        foreach (var a in new uint[] { 0, 1, 2, 3, 4, 5, 9, 16 })
        foreach (var s in new uint[] { 0, 2, 5, 6, 7, 13, 620, 1384, 5546 })
        {
            var expect = a == 2 && s == 7 || a == 3 && (s is 6 or 620) || a == 4 && s == 5;
            Check(Gate.Blocks(a, s, 3f, true) == expect, $"category {a} status {s}");
            Check(!Gate.Blocks(a, s, 3f, false), "other player cannot veto");
            foreach (var ttl in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Check(!Gate.Blocks(a, s, ttl, true), $"no stale timer {ttl}");
        }
        Check(Gate.IsSpecialFallback(14414) && Gate.IsSpecialFallback(14415) &&
            !Gate.IsSpecialFallback(18558), "explicit native special actions only");
        Console.WriteLine("PASS: local Silence, Pacification and Amnesia veto only their native action categories.");
    }

    private static void Check(bool condition, string caseName)
    {
        if (!condition) throw new InvalidOperationException("Native submission status: " + caseName);
    }
}
