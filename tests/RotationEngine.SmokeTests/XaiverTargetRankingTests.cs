using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTargetRankingTests
{
    public static void Run()
    {
        var large = new XaiverTargetSample(10, 900, 1800);
        var small = new XaiverTargetSample(20, 400, 500);
        var equalPercent = new XaiverTargetSample(30, 500, 1000);

        Expect(XaiverTargetPriority.HighestHp, large, small, 20, true);
        Expect(XaiverTargetPriority.LowestHp, small, large, 10, true);
        Expect(XaiverTargetPriority.HighestHpPercent, small, large, 10, true);
        Expect(XaiverTargetPriority.LowestHpPercent, large, small, 20, true);
        Expect(XaiverTargetPriority.HighestHpPercent, equalPercent, large, 30, true);
        Expect(XaiverTargetPriority.HighestHpPercent, equalPercent, large, 10, false);
        Expect(XaiverTargetPriority.HighestHpPercent, large, equalPercent, 0, true);
        Expect(XaiverTargetPriority.HighestHp, new(11, 0, 500), large, 0, false);
        Expect(XaiverTargetPriority.HighestHp, new(11, 200, 100), large, 0, false);
        Expect(XaiverTargetPriority.Manual, large, default, 0, false);

        if (XaiverTargetRanking.RangeBand(3.4f, 3.5f, true, false) != 0 ||
            XaiverTargetRanking.RangeBand(4.5f, 3.5f, true, false) != 1 ||
            XaiverTargetRanking.RangeBand(4.5f, 3.5f, false, false) != 3 ||
            XaiverTargetRanking.RangeBand(9f, 3.5f, true, true) != 2 ||
            XaiverTargetRanking.RangeBand(10.1f, 3.5f, true, true) != 3 ||
            XaiverTargetRanking.RangeBand(24f, 25f, false, false) != 0)
            throw new InvalidOperationException("Melee-range ranking must survive group-to-single fallback and retain ranged bands.");

        if (!XaiverTargetRanking.AllowsAutoCandidate(true, true, 25) ||
            XaiverTargetRanking.AllowsAutoCandidate(false, true, 5) ||
            XaiverTargetRanking.AllowsAutoCandidate(true, false, 5) ||
            XaiverTargetRanking.AllowsAutoCandidate(true, true, float.NaN) ||
            XaiverTargetRanking.AllowsAutoCandidate(true, true, 25.1f))
            throw new Exception("Auto target eligibility must require nearby enemies actively engaged with our group.");

        if (!XaiverTargetRanking.AllowsEngagedDummy(true, true, true, 541, 0) ||
            !XaiverTargetRanking.AllowsEngagedDummy(true, true, true, 541, 0xE0000000) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, false, true, 541, 0xE0000000) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, true, false, 541, 0xE0000000) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, true, true, 540, 0xE0000000) ||
            XaiverTargetRanking.AllowsEngagedDummy(false, true, true, 541, 0) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, false, true, 541, 0) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, true, false, 541, 0) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, true, true, 540, 0) ||
            XaiverTargetRanking.AllowsEngagedDummy(true, true, true, 541, 99))
            throw new Exception("Dummy exception must remain restricted to the explicitly selected fighting PvE dummy.");

        static void Expect(XaiverTargetPriority mode, XaiverTargetSample candidate,
            XaiverTargetSample incumbent, ulong previous, bool want)
        {
            if (XaiverTargetRanking.Prefers(mode, candidate, incumbent, previous) != want)
                throw new Exception($"Target priority {mode}, candidate {candidate}, incumbent {incumbent}, previous {previous}.");
        }
    }
}
