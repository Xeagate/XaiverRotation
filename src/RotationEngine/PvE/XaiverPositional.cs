using System.Numerics;

namespace XaiverRotation.Engine;

public enum XaiverEnemyArc { Unknown, Any, Front, Flank, Rear }
public enum XaiverPositionalNeed { None, Flank, Rear }

/// <summary>Read-only positional estimates on the horizontal plane. Uncertain positions never spend True North.</summary>
public static class XaiverPositional
{
    public const uint TrueNorthAction = 7546;
    public const uint TrueNorthStatus = 1250;
    public const uint DirectionalDisregardStatus = 3808;
    private const float SectorCos = .70710677f;
    private const float BoundaryMargin = .018f;

    public static XaiverEnemyArc Classify(Vector2 targetToPlayer, float enemyRotation,
        bool? targetNeedsPositionals, bool bypass)
    {
        if (bypass || targetNeedsPositionals == false) return XaiverEnemyArc.Any;
        var distanceSquared = targetToPlayer.LengthSquared();
        if (targetNeedsPositionals != true || !float.IsFinite(enemyRotation) ||
            !float.IsFinite(distanceSquared) || distanceSquared < .01f)
            return XaiverEnemyArc.Unknown;

        // FFXIV faces +Z at rotation 0. Sector edges (45°/135°) are intentionally treated as uncertain.
        var facing = new Vector2(MathF.Sin(enemyRotation), MathF.Cos(enemyRotation));
        var dot = Vector2.Dot(Vector2.Normalize(targetToPlayer), facing);
        if (!float.IsFinite(dot) || Math.Abs(Math.Abs(dot) - SectorCos) <= BoundaryMargin)
            return XaiverEnemyArc.Unknown;
        if (dot > SectorCos) return XaiverEnemyArc.Front;
        if (dot < -SectorCos) return XaiverEnemyArc.Rear;
        return XaiverEnemyArc.Flank;
    }

    public static bool Matches(XaiverEnemyArc observed, XaiverPositionalNeed required) =>
        required == XaiverPositionalNeed.None || observed == XaiverEnemyArc.Any ||
        observed == XaiverEnemyArc.Flank && required == XaiverPositionalNeed.Flank ||
        observed == XaiverEnemyArc.Rear && required == XaiverPositionalNeed.Rear;

    public static bool NeedsTrueNorth(XaiverEnemyArc observed, XaiverPositionalNeed required) =>
        observed is (XaiverEnemyArc.Front or XaiverEnemyArc.Flank or XaiverEnemyArc.Rear) && !Matches(observed, required);

    public static bool MayUseTrueNorthInWindow(int used, float remaining, bool shortGcd,
        float animationLock, bool beforeAbility = false)
    {
        if (!XaiverWeaveBudget.CanWeave(used, remaining, shortGcd, animationLock)) return false;
        if (beforeAbility) return !shortGcd && used == 0 && XaiverWeaveBudget.CanFitTwo(remaining);

        // Prefer the last safe weave, but don't defer when this GCD can only fit one ability.
        return shortGcd || used > 0 || remaining <= 1.35f || !XaiverWeaveBudget.CanFitTwo(remaining);
    }

    public static bool PreferNinjaArmorCrush(int kazematoi, XaiverEnemyArc observed) =>
        kazematoi == 0 || (kazematoi is >= 1 and <= 3 && observed == XaiverEnemyArc.Flank);

    public static XaiverPositionalNeed ForAction(string? name) => name switch
    {
        "Fang and Claw" or "Snap Punch" or "Pouncing Coeurl" or "Armor Crush" or "Gibbet" or "Executioner's Gibbet" or
        "Kasha" or "Flanksting Strike" or "Flanksbane Fang" or "Hunter's Coil" => XaiverPositionalNeed.Flank,
        "Wheeling Thrust" or "Chaos Thrust" or "Chaotic Spring" or "Demolish" or "Trick Attack" or "Aeolian Edge" or
        "Gallows" or "Executioner's Gallows" or "Gekko" or "Hindsting Strike" or "Hindsbane Fang" or
        "Swiftskin's Coil" => XaiverPositionalNeed.Rear,
        _ => XaiverPositionalNeed.None,
    };
}
