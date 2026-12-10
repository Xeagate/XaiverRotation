namespace XaiverRotation.Engine;

/// <summary>Provisional display-only forecast, superseded by the live next-GCD decision.</summary>
public static class XaiverPositionalForecast
{
    public static string? AfterWeaponskill(uint job, string? prior, int level, bool area,
        bool perfectBalance, int coeurlFury, int kazematoi, XaiverEnemyArc observed)
    {
        if (area || prior is null) return null;
        return job switch
        {
            20 when !perfectBalance && prior is ("True Strike" or "Rising Raptor" or "Twin Snakes") =>
                MonkAfterRaptor(level, coeurlFury),
            22 when level >= 56 && prior is ("Full Thrust" or "Heavens' Thrust") => "Fang and Claw",
            22 when level >= 58 && prior is ("Chaos Thrust" or "Chaotic Spring") => "Wheeling Thrust",
            22 when level >= 86 && prior is ("Disembowel" or "Spiral Blow") => "Chaotic Spring",
            22 when level >= 50 && prior == "Disembowel" => "Chaos Thrust",
            30 when level >= 26 && kazematoi is >= 0 and <= 5 && prior == "Gust Slash" =>
                level >= 54 && XaiverPositional.PreferNinjaArmorCrush(kazematoi, observed) ? "Armor Crush" : "Aeolian Edge",
            34 when level >= 30 && prior == "Jinpu" => "Gekko",
            34 when level >= 40 && prior == "Shifu" => "Kasha",
            _ => null,
        };
    }

    public static string? DragoonCurrentPositional(int level, string? nativePrevious, string? acceptedPrevious) =>
        AfterWeaponskill(22, acceptedPrevious ?? nativePrevious, level, false, false, 0, 0, XaiverEnemyArc.Unknown);

    // This is the next positional in the standard single-target route, not the
    // next button to press. Drakesbane and the first two GCDs can be in between.
    public static string? DragoonUpcomingPositional(int level, string? prior, bool? nextPowerRoute, bool area)
    {
        if (area) return null;
        var immediate = DragoonCurrentPositional(level, prior, null);
        if (immediate is not null) return immediate;
        if (level < 64) return null;
        bool? power = nextPowerRoute ?? (prior switch
        {
            "Fang and Claw" => true,
            "Wheeling Thrust" => false,
            _ => (bool?)null,
        });
        return prior is ("Fang and Claw" or "Wheeling Thrust" or "Drakesbane" or
            "True Thrust" or "Raiden Thrust" or "Vorpal Thrust" or "Lance Barrage") && power.HasValue
            ? prior is ("Vorpal Thrust" or "Lance Barrage") || !power.Value ? "Fang and Claw"
                : level >= 86 ? "Chaotic Spring" : "Chaos Thrust"
            : null;
    }

    public static XaiverPositionalNeed DragoonMovementApproach(string? upcoming, bool sameTarget, bool area, bool allowed) =>
        sameTarget && !area && allowed && DragoonPositionalRow(upcoming) != 0
            ? XaiverPositional.ForAction(upcoming) : XaiverPositionalNeed.None;

    public static uint DragoonPositionalRow(string? skill) => skill switch
    {
        "Chaos Thrust" => 88,
        "Chaotic Spring" => 25772,
        "Fang and Claw" => 3554,
        "Wheeling Thrust" => 3556,
        _ => 0,
    };

    // Chaotic Spring is an upgrade of the Chaos Thrust hotbar root.
    public static uint DragoonPositionalParentRow(uint row) => row == 25772 ? 88u : row;

    public static bool IsDragoonClawOrWheel(uint row) => row is 3554 or 3556;

    public static bool IsExactDragoonPositional(uint expected, uint adjusted, bool nativeReady) =>
        expected is 88 or 25772 or 3554 or 3556 && adjusted == expected && nativeReady;

    public static uint NinjaRearPositionalRow(string? skill) => skill switch
    {
        "Trick Attack" => 2258,
        "Aeolian Edge" => 2255,
        _ => 0,
    };

    public static uint ViperRearPositionalRow(string? skill) => skill switch
    {
        "Hindsting Strike" => 34612,
        "Hindsbane Fang" => 34613,
        "Swiftskin's Coil" => 34622,
        _ => 0,
    };

    public static string? SamuraiMeikyo(int level, bool getsu, bool ka,
        float fugetsu, float fuka, XaiverEnemyArc observed)
    {
        var first = XaiverSamuraiQuickPolicy.MeikyoFinisherOrder(level, getsu, ka, false, fugetsu, fuka, observed)
            .FirstOrDefault();
        return first is "Gekko" or "Kasha" ? first : null;
    }

    public static string? ViperFinisher(string? first, string? second, bool firstBoosted,
        bool secondBoosted, XaiverEnemyArc observed)
    {
        first = VerifiedMorph(41, first);
        second = VerifiedMorph(41, second);
        if (first is null || second is null || first == second) return first ?? second;
        return XaiverViperProcPolicy.PreferSecondFinisher(firstBoosted, secondBoosted,
            XaiverPositional.Matches(observed, XaiverPositional.ForAction(first)),
            XaiverPositional.Matches(observed, XaiverPositional.ForAction(second))) ? second : first;
    }

    private static string? MonkAfterRaptor(int level, int fury) => fury is < 0 or > 2 ? null :
        level >= 30 && fury == 0 ? "Demolish" :
        level >= 92 ? "Pouncing Coeurl" : level >= 6 ? "Snap Punch" : null;

    // These jobs' current finisher depends on a measured transformation, not the previous skill alone.
    public static string? VerifiedMorph(uint job, string? adjusted) => (job, adjusted) switch
    {
        (39, "Gibbet" or "Gallows" or "Executioner's Gibbet" or "Executioner's Gallows") => adjusted,
        (41, "Flanksting Strike" or "Flanksbane Fang" or "Hindsting Strike" or "Hindsbane Fang" or
             "Hunter's Coil" or "Swiftskin's Coil") => adjusted,
        _ => null,
    };
}
