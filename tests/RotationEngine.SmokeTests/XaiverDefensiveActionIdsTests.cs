using XaiverRotation.Engine;

internal static class XaiverDefensiveActionIdsTests
{
    public static void Run()
    {
        if (XaiverDefensiveActionIds.TankbusterCount != 593 ||
            XaiverDefensiveActionIds.RaidwideCandidateCount != 844 ||
            XaiverDefensiveActionIds.AmbiguousCount != 6)
            throw new Exception("Pinned hostile ID coverage changed without review.");
        foreach (uint row in new uint[] { 24522, 30710, 33077, 36093, 36384, 41138 })
            if (!XaiverDefensiveActionIds.IsAmbiguous(row) || XaiverDefensiveActionIds.IsTankbuster(row) ||
                XaiverDefensiveActionIds.IsRaidwideCandidate(row))
                throw new Exception($"Conflicting AID {row} must not trigger either automatic route.");
        foreach (uint row in new uint[] { 584, 9405, 10542, 26040, 42785 })
            if (!XaiverDefensiveActionIds.IsTankbuster(row))
                throw new Exception($"Known pinned tank candidate missing: {row}.");
        foreach (uint row in new uint[] { 458, 651, 9414, 9407 })
        {
            if (!XaiverDefensiveActionIds.IsRaidwideCandidate(row))
                throw new Exception($"Known pinned area candidate missing: {row}.");
        }
        foreach (uint row in new uint[] { 0, 9897, 9910, 9941, uint.MaxValue })
            if (XaiverDefensiveActionIds.IsTankbuster(row) || XaiverDefensiveActionIds.IsAmbiguous(row))
                throw new Exception($"Unknown or scoped UCOB ID was included in general tank candidates: {row}.");
        Console.WriteLine("PASS: pinned hostile AID catalog (593 tank candidates, 844 area candidates, six conflicts excluded; scoped UCOB unchanged).");
    }
}
