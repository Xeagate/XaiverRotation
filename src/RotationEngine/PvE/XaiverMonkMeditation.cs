namespace XaiverRotation.Engine;

/// <summary>Fill a safe empty weaponskill window; Meditation is an ability that shares the weapon recast.</summary>
public static class XaiverMonkMeditation
{
    public const int UnlockLevel = 15, ChakraCap = 5;
    public const uint Steeled = 36940, Forbidden = 36942;

    public static bool OutOfReach(float distanceToHitbox, bool area) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox > (area ? 5f : XaiverMeleeUptime.MeleeReach);

    // Out-of-combat preparation deliberately needs no hostile or distance input.
    // Keep it separate from the in-combat ranged-filler rule and protect the countdown.
    public static bool CanPrepare(bool enabled, uint job, bool inCombat, int level, int chakra,
        long? countdownMilliseconds) => enabled && job == XaiverMonkFormShift.JobRow && !inCombat &&
        level >= UnlockLevel && chakra is >= 0 and < ChakraCap && (countdownMilliseconds is null or > 3000);

    public static bool CanMeditate(bool enabled, bool inCombat, bool gcdReady, int level, int chakra,
        float distanceToHitbox, bool area, bool hasReadyRangedAttack) =>
        enabled && inCombat && gcdReady && level >= UnlockLevel && chakra is >= 0 and < ChakraCap &&
        OutOfReach(distanceToHitbox, area) && !hasReadyRangedAttack;
}
