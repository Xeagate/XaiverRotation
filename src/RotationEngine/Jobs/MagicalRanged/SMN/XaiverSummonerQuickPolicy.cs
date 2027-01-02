namespace XaiverRotation.Engine;

[Flags]
public enum XaiverSummonerQuickOption
{
    None = 0, NoPrimals = 1, PreferIfritCast = 2, NoDemi = 4,
    PreferTitan = 8, PreferIfrit = 16, PreferGaruda = 32,
    SwiftIfrit = 64, SwiftSlipstream = 128, FastPrimals = 256,
    NoAetherflow = 512, NoCrimsonGapCloser = 1024, SpendResources = 2048,
    CrimsonCyclone = 4096, NoCarbuncle = 8192,
}

public enum XaiverSummonerPrimal { Titan, Garuda, Ifrit }

public static class XaiverSummonerQuickPolicy
{
    private const XaiverSummonerQuickOption Preferred = XaiverSummonerQuickOption.PreferTitan |
        XaiverSummonerQuickOption.PreferGaruda | XaiverSummonerQuickOption.PreferIfrit;
    public static XaiverSummonerQuickOption Toggle(XaiverSummonerQuickOption previous, XaiverSummonerQuickOption flag)
    {
        var updated = previous ^ flag;
        if ((updated & flag) == 0) return updated;
        if ((Preferred & flag) != 0) return (updated & ~Preferred) | flag;
        if (flag == XaiverSummonerQuickOption.NoCrimsonGapCloser) return updated & ~XaiverSummonerQuickOption.CrimsonCyclone;
        if (flag == XaiverSummonerQuickOption.CrimsonCyclone) return updated & ~XaiverSummonerQuickOption.NoCrimsonGapCloser;
        return updated;
    }

    public static XaiverSummonerPrimal PreferredPrimal(XaiverSummonerQuickOption options) =>
        (options & XaiverSummonerQuickOption.PreferIfrit) != 0 ? XaiverSummonerPrimal.Ifrit :
        (options & XaiverSummonerQuickOption.PreferGaruda) != 0 ? XaiverSummonerPrimal.Garuda :
        XaiverSummonerPrimal.Titan;

    public static bool MayStartCrimsonCyclone(XaiverSummonerQuickOption options, float targetDistance, bool ifritFavor) =>
        (options & (XaiverSummonerQuickOption.CrimsonCyclone | XaiverSummonerQuickOption.NoCrimsonGapCloser)) ==
            XaiverSummonerQuickOption.CrimsonCyclone &&
        ifritFavor && float.IsFinite(targetDistance) && targetDistance <= 3;

    public static bool MaySwiftcast(bool optedIn, bool swiftcastActive, bool demiActive,
        int castMilliseconds, float timeUntilGcd, float sourceSeconds, bool observedUntimed = false) =>
        optedIn && !swiftcastActive && !demiActive && castMilliseconds is > 0 and <= 10000 &&
        float.IsFinite(timeUntilGcd) && timeUntilGcd is > 0 and <= 3.5f &&
        float.IsFinite(sourceSeconds) && (observedUntimed && sourceSeconds == 0 || sourceSeconds >= timeUntilGcd + .2f);
}
