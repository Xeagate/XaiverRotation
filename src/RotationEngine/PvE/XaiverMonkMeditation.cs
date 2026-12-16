namespace XaiverRotation.Engine;

/// <summary>Fill a safe empty weaponskill window; Meditation is an ability that shares the weapon recast.</summary>
public static class XaiverMonkMeditation
{
    public const int UnlockLevel = 15, ChakraCap = 5;
    public const uint Steeled = 36940, Forbidden = 36942;

    public static bool OutOfReach(float distanceToHitbox, bool area) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox > (area ? 5f : XaiverMeleeUptime.MeleeReach);

    public static bool CanMeditate(bool enabled, bool inCombat, bool gcdReady, int level, int chakra,
        float distanceToHitbox, bool area, bool hasReadyRangedAttack) =>
        enabled && inCombat && gcdReady && level >= UnlockLevel && chakra is >= 0 and < ChakraCap &&
        OutOfReach(distanceToHitbox, area) && !hasReadyRangedAttack;
}
