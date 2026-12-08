namespace XaiverRotation.Engine;

[Flags]
public enum XaiverPictomancerQuickOption
{
    None = 0,
    NoSubtractive = 1 << 0,
    ImmediateLandscape = 1 << 1,
    ImmediateCreature = 1 << 2,
    ImmediateWeapon = 1 << 3,
    SwiftLandscape = 1 << 4,
    Opener = 1 << 5,
    QuickHammer = 1 << 6,
    SpendResources = 1 << 7,
    SpendPalette = 1 << 8,
    SpendPaint = 1 << 9,
    PaintDuringDowntime = 1 << 10,
}

public static class XaiverPictomancerQuickPolicy
{
    public static bool Has(this XaiverPictomancerQuickOption options, XaiverPictomancerQuickOption option) =>
        (options & option) != 0;

    public static bool PrepareOpener(long elapsedMilliseconds) =>
        elapsedMilliseconds is >= 0 and <= 15_000;

    public static bool PrepareOpener(long now, long encounterStartedAt) =>
        encounterStartedAt >= 0 && now >= encounterStartedAt && PrepareOpener(now - encounterStartedAt);

    public static bool MaySwiftcastLandscape(bool option, bool landscapeDrawn, bool swiftcastActive,
        bool insideStarryMuse, bool hyperphantasia, float? secondsToStarry, float gcdRemaining) =>
        option && !landscapeDrawn && !swiftcastActive && !insideStarryMuse && !hyperphantasia &&
        secondsToStarry is >= 0 and <= 1 && float.IsFinite(gcdRemaining) && gcdRemaining >= 1.2f;

    public static bool PreferHammerNow(bool option, bool rainbowReady, float rainbowSeconds, float gcdSeconds) =>
        option && (!rainbowReady || float.IsFinite(rainbowSeconds) && float.IsFinite(gcdSeconds) &&
            gcdSeconds > 0 && rainbowSeconds > gcdSeconds + .3f);

    public static bool PrioritizeSubtractive(XaiverPictomancerQuickOption options, int gauge, bool spectrum,
        bool paletteActive, bool monochromeActive) =>
        !options.Has(XaiverPictomancerQuickOption.NoSubtractive) &&
        (options.Has(XaiverPictomancerQuickOption.SpendResources) ||
            options.Has(XaiverPictomancerQuickOption.SpendPalette)) &&
        XaiverCasterLivePolicy.CanSpendSubtractivePalette(gauge, spectrum, paletteActive, monochromeActive);
}
