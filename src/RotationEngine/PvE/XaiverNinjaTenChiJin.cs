namespace XaiverRotation.Engine;

/// <summary>Exact Ninja PvE transformations; names overlap the ordinary Ninjutsu button.</summary>
public static class XaiverNinjaTenChiJin
{
    public const uint ActionRow = 7403;
    public const uint ActiveStatus = 1186;
    public const uint FinishStatus = 3851;
    public const uint TrickStatus = 2014;
    public const uint KunaiStatus = 3906;
    public const uint DotonStatus = 501;
    public const uint Ten = 2259, Chi = 2261, Jin = 2263;
    public const uint FumaTen = 18873, FumaJin = 18875, Katon = 18876, Raiton = 18877, Doton = 18880, Suiton = 18881;
    public const float MaxTargetDistance = 20f;
    public const float DotonDistance = 5f;

    public static bool FinishExpiresBeforeNextWeave(float seconds, float gcdSeconds)
    {
        var gcd = float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.5f and <= 3.5f ? gcdSeconds : 2.5f;
        return float.IsFinite(seconds) && seconds > 0 && seconds <= gcd + .4f;
    }

    public static string? VariantName(uint row) => row switch
    {
        FumaTen or FumaJin => "Fuma Shuriken",
        Katon => "Katon", Raiton => "Raiton", Doton => "Doton", Suiton => "Suiton", _ => null,
    };

    public static bool VerifyVariant(uint row, string name, uint category, bool pvp) =>
        !pvp && category == 92 && VariantName(row) is { } native && native == name;

    public static uint Slot(uint row) => row switch
    {
        FumaTen or Katon => Ten,
        Raiton or Doton => Chi,
        FumaJin or Suiton => Jin,
        _ => 0,
    };

    public static bool HoldForKassatsu(bool routeEnabled, bool nativeReady, bool awaitingStatus,
        bool statusActive, float? cooldown) =>
        statusActive || awaitingStatus || routeEnabled && (nativeReady || cooldown is > 0 and <= 2.5f);

    public static bool PrioritizeOpening(bool openerEnabled, long elapsedMilliseconds, float personalBurstSeconds) =>
        openerEnabled && elapsedMilliseconds is >= 0 and <= 23_000 &&
        float.IsFinite(personalBurstSeconds) && personalBurstSeconds >= 3.25f;

    // The opener may wait for a confirmed personal debuff, but must not defer TCJ to the next minute.
    public static bool AllowUnalignedAfterOpeningDelay(bool openerEnabled, long elapsedMilliseconds,
        float? strikeRecast, bool strikeSetupPossible) =>
        openerEnabled && elapsedMilliseconds is >= 18_000 and <= 28_000 &&
        !strikeSetupPossible && (strikeRecast is null || strikeRecast > 8);

    // Starting the entire, immobile TCJ sequence too near a real Kunai/Trick
    // recast can miss the strike window. Only reserve when the single-target
    // target and the setup are still usable. No encounter-clock guesses.
    public static bool ShouldYieldToStrike(bool singleTarget, bool near, bool strikeEnabled,
        bool strikeCooldownActive, float? strikeCooldown, float shadowRemaining,
        bool canPrepareShadow, bool strikeEffectPending)
    {
        if (!singleTarget || !near || !strikeEnabled || strikeEffectPending ||
            !float.IsFinite(shadowRemaining) || shadowRemaining < 0)
            return false;
        var cooldown = 0f;
        if (strikeCooldownActive)
        {
            if (strikeCooldown is not float seconds || !float.IsFinite(seconds) || seconds <= 0 || seconds > 7)
                return false;
            cooldown = seconds;
        }
        // Reserve a real, surviving effect or an actually available paid/free
        // mudra route. Don't hold TCJ based on a disabled route or empty gauge.
        return shadowRemaining > cooldown + .7f || canPrepareShadow;
    }

    public static bool CanStart(int level, bool mudraActive, bool kassatsu, bool area, bool canAlign,
        float targetDistance, float burstSeconds, float? strikeRecast) =>
        level >= 70 && !mudraActive && !kassatsu && float.IsFinite(targetDistance) &&
        targetDistance <= MaxTargetDistance && (area || !canAlign || burstSeconds >= 4.5f ||
            strikeRecast is > 22 and <= 60);

    public static bool CanConvertShadowWalker(int ninki, float shadowWalker, bool strikeEnabled, float? strikeRecast) =>
        XaiverNinjaNinkiPolicy.HasRoom(ninki, XaiverNinjaNinkiPolicy.MeisuiGain) &&
        MeisuiShadowWindow(shadowWalker, strikeEnabled, strikeRecast);

    public static bool MeisuiShadowWindow(float shadowWalker, bool strikeEnabled, float? strikeRecast) =>
        float.IsFinite(shadowWalker) && shadowWalker > 0 &&
        (!strikeEnabled || strikeRecast is > 18 and <= 60);

    /// <summary>Never invent a stage. The client reveals permitted next actions in the three slots.</summary>
    public static uint Next(uint ten, uint chi, uint jin, bool areaRoute, uint submitted)
    {
        if (areaRoute)
            return submitted switch
            {
                0 when jin == FumaJin => FumaJin,
                FumaJin when ten == Katon => Katon,
                Katon when chi == Doton => Doton,
                _ => 0,
            };
        return submitted switch
        {
            0 when ten == FumaTen => FumaTen,
            FumaTen when chi == Raiton => Raiton,
            Raiton when jin == Suiton => Suiton,
            _ => 0,
        };
    }
}
