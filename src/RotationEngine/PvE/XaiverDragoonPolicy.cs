namespace XaiverRotation.Engine;

public static class XaiverDragoonPolicy
{
    // The AoE line has a native 10-yalm range; do not widen other melee paths.
    public static bool CanUseOuterLine(bool area, bool near, float enemyDistance) =>
        area && !near && float.IsFinite(enemyDistance) && enemyDistance is >= 0 and <= 10f;

    // These actions resolve at the current target without moving the player. Never
    // start the long-leap abilities that create Rise/Starcross just to salvage uptime.
    public static bool MayUseRangedProc(string action, float seconds, float distance, bool engaged)
        => engaged && float.IsFinite(seconds) && seconds > 0 && float.IsFinite(distance) && distance > 0 &&
           (action switch
           {
               "Nastrond" => distance <= 15f,
               "Mirage Dive" or "Rise of the Dragon" or "Starcross" => distance <= 20f,
               _ => false
           });

    // Wyrmwind is a non-displacing 15-yalm ability. Only preserve the
    // existing in-burst spender policy when a melee target is out of reach.
    public static bool MaySpendRangedFocus(int level, int focus, float distance, bool engaged, bool inBurst) =>
        level is >= 90 and <= 100 && focus == 2 && engaged && inBurst &&
        XaiverMeleeUptime.OutsideMeleeReach(distance) && distance <= 15f;

    public static float ActionLock(string? name) => name switch
    {
        "Stardiver" => 1.25f,
        "Dragonfire Dive" => 0.95f,
        "Jump" or "High Jump" => 0.85f,
        _ => XaiverWeaveBudget.DefaultAbilityLockSeconds,
    };

    public static bool CanLeap(bool disabled, bool enabled, float distance, int used,
        float remaining, bool shortGcd, float animationLock, string name) =>
        !disabled && enabled && float.IsFinite(distance) && distance <= 3.5f &&
        XaiverWeaveBudget.CanWeave(used, remaining, shortGcd, animationLock, ActionLock(name));

    public const uint PowerSurge = 2720;
    public const uint LegacyPowerSurge = 120;
    public const uint ChaosThrust = 118;
    public const uint ChaoticSpring = 2719;
    public const uint LanceCharge = 1864;
    public const uint BattleLitany = 786;
    public const uint LifeSurge = 116;
    public const uint DiveReady = 1243;
    public const uint NastrondReady = 3844;
    public const uint DragonsFlight = 3845;
    public const uint StarcrossReady = 3846;

    // Seasoned route alternation preserves Power Surge and the player's own DoT, including a new target.
    public static bool PreferPowerRoute(float surgeSeconds, float ownDotSeconds, bool hasDot, float gcdSeconds)
    {
        var gcd = float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.8f and <= 3.5f ? gcdSeconds : 2.5f;
        return surgeSeconds <= 4 * gcd + .5f || hasDot && ownDotSeconds <= 2 * gcd + .5f;
    }

    public static bool MayCheckDirectDrakesbane(bool hasLiveCombo, bool nativePreviousPositional,
        string? lastAcceptedGcd, long elapsedMilliseconds, bool sameTarget, bool comboStillShowsDamageRoute,
        bool comboStillShowsBuffRoute) =>
        hasLiveCombo && (nativePreviousPositional ||
            sameTarget && elapsedMilliseconds is >= 0 and <= 4000 &&
            (lastAcceptedGcd == "Fang and Claw" && comboStillShowsDamageRoute ||
                lastAcceptedGcd == "Wheeling Thrust" && comboStillShowsBuffRoute));

    // The ready-GCD path cannot start a new 650 ms movement or 200 ms morph
    // timer. Anchor the final settling allowance to the last accepted GCD.
    public static bool WithinGcdHandoff(bool sameTarget, long sinceAcceptedMilliseconds, int recastMilliseconds) =>
        sameTarget && recastMilliseconds is >= 1800 and <= 3500 &&
        sinceAcceptedMilliseconds >= 0 && sinceAcceptedMilliseconds < recastMilliseconds + 100;

    // A still-live, enabled Mirage Dive must be consumed before Jump may
    // recreate its proc, even when Mirage Dive is temporarily not native-ready.
    // Optional short alignment uses only native cooldowns that are actually
    // allowed by the current setup; no guessed combat-clock or party forecast.
    public static bool MayUseJump(bool mirageEnabled, float diveSeconds, bool alignCore,
        float gcdRemaining, float? lanceCharge, float? battleLitany, float? geirskogul)
    {
        if (mirageEnabled && (!float.IsFinite(diveSeconds) || diveSeconds > 0)) return false;
        if (!alignCore) return true;
        var horizon = float.IsFinite(gcdRemaining) && gcdRemaining > 0
            ? Math.Min(3f, gcdRemaining + .6f) : 1.2f;
        bool Imminent(float? seconds) => seconds is float cd && float.IsFinite(cd) && cd > 0 && cd <= horizon;
        return !Imminent(lanceCharge) && !Imminent(battleLitany) && !Imminent(geirskogul);
    }

    public static bool MayWeaveMovementTrueNorth(float remaining) =>
        float.IsFinite(remaining) && remaining is > 0 and <= 1.2f;

    public static int EarliestExpiringFollowup(float gcdSeconds, ReadOnlySpan<float> readyDurations)
    {
        var index = -1;
        var earliest = float.PositiveInfinity;
        for (var i = 0; i < readyDurations.Length; i++)
        {
            var seconds = readyDurations[i];
            if (float.IsFinite(seconds) && seconds < earliest && HasExpiringFollowup(seconds, gcdSeconds))
            {
                earliest = seconds;
                index = i;
            }
        }
        return index;
    }

    public static bool MayUseLifeSurge(string? nextWeaponskill, int level, bool alreadyActive) =>
        !alreadyActive && (nextWeaponskill is ("Full Thrust" or "Heavens' Thrust" or "Drakesbane" or "Coerthan Torment") ||
            level < 26 && nextWeaponskill == "Disembowel" ||
            level is >= 40 and < 62 && nextWeaponskill == "Doom Spike" ||
            level is >= 62 and < 72 && nextWeaponskill == "Sonic Thrust");

    public static bool ShouldSpendFocus(int focus, bool nextAddsFocus, bool inBurst, bool hasBurstTools) =>
        focus >= 2 && (nextAddsFocus || inBurst || !hasBurstTools);

    public static bool HasExpiringFollowup(float seconds, float gcdSeconds)
    {
        var gcd = float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.8f and <= 3.5f ? gcdSeconds : 2.5f;
        return seconds > 0 && seconds <= gcd + .4f;
    }
}
