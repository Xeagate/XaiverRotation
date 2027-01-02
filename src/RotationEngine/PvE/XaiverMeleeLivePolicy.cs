namespace XaiverRotation.Engine;

public enum XaiverMudraProgress { Inactive, AwaitingFirst, AwaitingSecond, AwaitingSingle, AwaitingThird, AwaitingRabbit }
public enum XaiverMudraDecision { Wait, EnterTen, EnterChi, Cast, Reject, EnterJin }

public enum XaiverMudraRoute { Fuma, Raiton, Katon, Hyosho, Goka, Suiton, Huton }

public static class XaiverMeleeLivePolicy
{
    public static bool CanGainNinkiFromMug(int ninki) => ninki is >= 0 and <= 60;

    public const float ViperBuffFloorSeconds = 11f;
    public const float ReaperDesignFloorSeconds = 9f;
    private const float ImminentBuffSeconds = 8f;
    private const float ExpiringFreeSpenderSeconds = 4f;

    // Only hold for a confirmed, enabled cooldown that's actively ticking; never infer a window
    // from elapsed combat time, an unknown cooldown, or a skill the player has disabled.
    private static bool BuffComingSoon(float? seconds) => seconds is > 0 and <= ImminentBuffSeconds;

    public static bool CanStartViperReawaken(int offering, float freeSeconds,
        float? serpentIreCooldown, float? huntersInstinctSeconds, float? swiftscaledSeconds)
    {
        if (offering < 50 && freeSeconds <= 0) return false;
        // Refresh buff coverage before starting a sequence. Null means the player has
        // disabled the selected route's refresh action, not that the status has expired.
        bool freeExpiring = freeSeconds is > 0 and <= ExpiringFreeSpenderSeconds;
        var coverage = freeExpiring ? 1f : ViperBuffFloorSeconds;
        if ((huntersInstinctSeconds is float hunters && hunters < coverage) ||
            (swiftscaledSeconds is float swift && swift < coverage)) return false;
        return freeSeconds > 0 || offering >= 100 || !BuffComingSoon(serpentIreCooldown);
    }

    public static bool CanStartReaperEnshroud(int shroud, float freeSeconds,
        float? arcaneCircleCooldown, float arcaneCircleSeconds, float? deathsDesignSeconds,
        bool hasSoulFinisher, bool hasPerfectio)
    {
        if (shroud < 50 && freeSeconds <= 0 || hasSoulFinisher || hasPerfectio) return false;
        if (deathsDesignSeconds is float design && design < ReaperDesignFloorSeconds) return false;
        return arcaneCircleSeconds > 0 || shroud >= 100 ||
            freeSeconds is > 0 and <= ExpiringFreeSpenderSeconds || !BuffComingSoon(arcaneCircleCooldown);
    }

    // These weaponskills have their own short/long recast gate in addition to the
    // ordinary combo reference. Exclude charged initiators such as Vicewinder.
    public static bool HasMeleeSpecialRecast(uint job, string? weaponskill) => job switch
    {
        39 => weaponskill is "Void Reaping" or "Cross Reaping" or "Grim Reaping",
        41 => weaponskill is "Reawaken" or "First Generation" or "Second Generation" or "Third Generation" or
            "Fourth Generation" or "Ouroboros" or "Uncoiled Fury" or
            "Hunter's Coil" or "Swiftskin's Coil" or "Hunter's Den" or "Swiftskin's Den",
        _ => false,
    };

    public static bool HoldNinjaMudraForStrike(bool strikeEnabled, bool sameTarget,
        float shadowWalkerSeconds, bool strikeOnCooldown) =>
        !strikeOnCooldown && CanFinishSuitonBurst(strikeEnabled, sameTarget, shadowWalkerSeconds > 0);

    public static bool CanUseSamuraiMeikyo(bool alreadyActive, bool nativeComboFinisherNext) =>
        !alreadyActive && !nativeComboFinisherNext;

    public static bool CanUseDragoonLanceCharge(float? litanyCooldown) =>
        litanyCooldown is not (> 0 and <= 6f);

    public static bool ShouldPrioritizeMonkChakra(int chakra, float meditativeBrotherhoodSeconds) =>
        meditativeBrotherhoodSeconds > 0 && chakra >= 8 ||
        chakra > 5 && meditativeBrotherhoodSeconds is > 0 and <= 2.5f;

    public static bool CanSpendReaperFillerSoul(int soul, float? gluttonyCooldown, bool gluttonyEnabled, bool builderChargePressure = false) =>
        soul is >= 50 and <= 100 && (soul == 100 || builderChargePressure && soul > 50 || !gluttonyEnabled ||
            gluttonyCooldown is not (> 0 and <= ImminentBuffSeconds));

    public static bool CanUseViperSerpentIre(int coils, int capacity, bool uncoiledEnabled,
        bool reawakenActive, bool alreadyFree) =>
        !reawakenActive && !alreadyFree && (!uncoiledEnabled || coils < capacity);

    public static bool CanLeadNinjaBurstWithDokumori(int ninki, float shadowWalkerSeconds,
        int weavesUsed, float gcdRemaining, bool shortGcd) =>
        CanGainNinkiFromMug(ninki) && shadowWalkerSeconds > 2.5f && weavesUsed == 0 &&
        !shortGcd && XaiverWeaveBudget.CanFitTwo(gcdRemaining);

    public static bool CanSpendSamuraiFillerKenki(int kenki, bool zanshinReady) =>
        kenki >= (zanshinReady ? 75 : 25);

    public const int SamuraiShintenKenkiCost = 25;
    public const int SamuraiShintenKenkiReserve = 10;

    public static bool CanSpendSamuraiShinten(int kenki, bool zanshinReady) =>
        kenki is >= 0 and <= 100 && kenki - SamuraiShintenKenkiCost >= SamuraiShintenKenkiReserve &&
        CanSpendSamuraiFillerKenki(kenki, zanshinReady);

    public static bool PreferViperSwift(float huntersSeconds, float swiftSeconds) =>
        swiftSeconds < huntersSeconds;

    public static bool CanStartViperVice(bool committed, int offering, int coils, int coilCapacity) =>
        !committed && offering <= 90 && coils < coilCapacity;

    public static bool CanUseReaperArcaneCircle(float designSeconds, bool designEnabled,
        bool openedDesign, int soul, bool soulBuilderReady) =>
        (!designEnabled || designSeconds > 0) && !(openedDesign && soul < 50 && soulBuilderReady);

    // Null means the player can't establish that buff through an enabled route.
    // Leave enough observed buff uptime for the Iaijutsu cast instead of
    // committing an unbuffed 60-second damage-over-time effect.
    public static string? ExpiringMonkReply(float fireSeconds, bool fireReady, float windSeconds, bool windReady)
    {
        bool fire = fireReady && fireSeconds is > 0 and <= 3f;
        bool wind = windReady && windSeconds is > 0 and <= 3f;
        return wind && (!fire || windSeconds < fireSeconds) ? "Wind's Reply" : fire ? "Fire's Reply" : null;
    }

    public static bool CanStartSamuraiOgi(float ogiSeconds, float? fugetsuSeconds, float? fukaSeconds) =>
        (fugetsuSeconds is null or > 2f) && (fukaSeconds is null or > 2f) ||
        // Do not lose the native Ogi proc if the player cannot establish both buffs in time.
        ogiSeconds is > 0 and <= 6f;

    public static bool CanRefreshSamuraiHiganbana(int sen, bool area, float dotSeconds,
        float? fugetsuSeconds, float? fukaSeconds) =>
        sen == 1 && !area && dotSeconds is >= 0 and <= 3f &&
        (fugetsuSeconds is null or > 2f) && (fukaSeconds is null or > 2f);

    public static string SamuraiAoeFinisher(float fugetsuSeconds, float fukaSeconds, bool hasGetsu, bool hasKa)
    {
        if (fugetsuSeconds < 5f && fugetsuSeconds <= fukaSeconds) return "Mangetsu";
        if (fukaSeconds < 5f) return "Oka";
        if (!hasGetsu) return "Mangetsu";
        if (!hasKa) return "Oka";
        return fugetsuSeconds <= fukaSeconds ? "Mangetsu" : "Oka";
    }

    public static string? ViperTributeAction(int level, int tribute)
    {
        if (level < 90 || level > 100) return null;
        var total = level >= 96 ? 5 : 4;
        if (tribute < 1 || tribute > total) return null;
        return (total - tribute) switch
        {
            0 => "First Generation", 1 => "Second Generation", 2 => "Third Generation",
            3 => "Fourth Generation", 4 => "Ouroboros", _ => null,
        };
    }

    public static string MudraStarter(XaiverMudraRoute route) => route switch
    {
        XaiverMudraRoute.Huton => "Jin",
        XaiverMudraRoute.Katon or XaiverMudraRoute.Hyosho or XaiverMudraRoute.Goka => "Chi",
        _ => "Ten",
    };

    public static string? MudraSecond(XaiverMudraRoute route) => route switch
    {
        XaiverMudraRoute.Fuma => null,
        XaiverMudraRoute.Raiton or XaiverMudraRoute.Suiton or XaiverMudraRoute.Huton => "Chi",
        XaiverMudraRoute.Hyosho => "Jin",
        _ => "Ten",
    };

    public static string? MudraThird(XaiverMudraRoute route) =>
        route switch { XaiverMudraRoute.Suiton => "Jin", XaiverMudraRoute.Huton => "Ten", _ => null };

    public static bool CanBeginSuiton(bool routeEnabled, bool strikeEnabled, bool hasShadowWalker,
        bool hasKassatsu, bool strikeRecastActive, float? strikeRecastLeft) =>
        routeEnabled && strikeEnabled && !hasShadowWalker && !hasKassatsu &&
        (!strikeRecastActive || strikeRecastLeft is > 0 and <= 6f);

    public static bool CanFinishSuitonBurst(bool strikeEnabled, bool sameTarget, bool hasShadowWalker) =>
        strikeEnabled && sameTarget && hasShadowWalker;

    public static string MudraResult(XaiverMudraRoute route) => route switch
    {
        XaiverMudraRoute.Fuma => "Fuma Shuriken",
        XaiverMudraRoute.Raiton => "Raiton",
        XaiverMudraRoute.Katon => "Katon",
        XaiverMudraRoute.Hyosho => "Hyosho Ranryu",
        XaiverMudraRoute.Suiton => "Suiton",
        XaiverMudraRoute.Huton => "Huton",
        _ => "Goka Mekkyaku",
    };

    public static bool IsVerifiedMudraId(string name, uint id) => name switch
    {
        "Ten" => id is 2259 or 18805,
        "Chi" => id is 2261 or 18806,
        "Jin" => id is 2263 or 18807,
        _ => false,
    };

    /// <summary>Requires the actual client-adjusted spell at each confirmed mudra boundary.</summary>
    public static XaiverMudraDecision NextMudra(XaiverMudraProgress progress, XaiverMudraRoute route, string observed)
    {
        if (observed == "Rabbit Medium") return XaiverMudraDecision.Reject;
        return progress switch
        {
            XaiverMudraProgress.AwaitingSingle when observed == MudraResult(route) && route == XaiverMudraRoute.Fuma
                => XaiverMudraDecision.Cast,
            XaiverMudraProgress.AwaitingSingle when observed == "Ninjutsu" => XaiverMudraDecision.Wait,
            XaiverMudraProgress.AwaitingFirst when observed == "Fuma Shuriken" => MudraSecond(route) switch
            {
                "Ten" => XaiverMudraDecision.EnterTen,
                "Chi" => XaiverMudraDecision.EnterChi,
                "Jin" => XaiverMudraDecision.EnterJin,
                _ => XaiverMudraDecision.Reject,
            },
            XaiverMudraProgress.AwaitingSecond when MudraThird(route) is not null && observed == "Raiton"
                => route == XaiverMudraRoute.Suiton ? XaiverMudraDecision.EnterJin : XaiverMudraDecision.EnterTen,
            XaiverMudraProgress.AwaitingSecond when observed == MudraResult(route) &&
                route != XaiverMudraRoute.Fuma && MudraThird(route) is null => XaiverMudraDecision.Cast,
            XaiverMudraProgress.AwaitingThird when MudraThird(route) is not null && observed == MudraResult(route)
                => XaiverMudraDecision.Cast,
            XaiverMudraProgress.AwaitingThird when MudraThird(route) is not null && observed == "Raiton"
                => XaiverMudraDecision.Wait,
            XaiverMudraProgress.AwaitingFirst when observed == "Ninjutsu" => XaiverMudraDecision.Wait,
            XaiverMudraProgress.AwaitingSecond when observed == "Fuma Shuriken" => XaiverMudraDecision.Wait,
            XaiverMudraProgress.Inactive => XaiverMudraDecision.Wait,
            _ => XaiverMudraDecision.Reject,
        };
    }

    public static XaiverMudraDecision NextMudra(XaiverMudraProgress progress, bool area, string observed) =>
        NextMudra(progress, progress == XaiverMudraProgress.AwaitingSingle ? XaiverMudraRoute.Fuma :
            area ? XaiverMudraRoute.Katon : XaiverMudraRoute.Raiton, observed);
}
