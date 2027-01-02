namespace XaiverRotation.Engine;

public enum XaiverTargetPriority
{
    Manual,
    HighestHp,
    LowestHp,
    HighestHpPercent,
    LowestHpPercent,
}

public readonly record struct XaiverTargetSample(ulong Id, uint CurrentHp, uint MaxHp)
{
    public bool IsValid => !XaiverTargetRanking.IsNoTarget(Id) && CurrentHp != 0 && CurrentHp <= MaxHp;
}

public static class XaiverTargetRanking
{
    public const ulong NoNativeTarget = 0xE0000000;
    public static bool IsNoTarget(ulong target) => target is 0 or NoNativeTarget;

    // Dummy fallback is deliberately narrower than ordinary combat target ranking.
    // The game must already report PvE combat and a fighting, manually selected dummy.
    public static bool AllowsEngagedDummy(bool enabledCombat, bool selectedByPlayer, bool isFighting,
        uint bNpcName, ulong targetOfEnemy) =>
        enabledCombat && selectedByPlayer && isFighting && bNpcName == 541 && IsNoTarget(targetOfEnemy);

    public static bool AllowsAutoCandidate(bool inCombat, bool targetingLocalOrParty,
        float distanceToHitbox)
        => inCombat && targetingLocalOrParty &&
           float.IsFinite(distanceToHitbox) && distanceToHitbox is >= 0 and <= 25;

    // The group toggle can fall back to single-target in the live planner. Do not
    // let a target in the outer group-only band outrank an in-melee enemy by HP.
    public static int RangeBand(float distance, float ordinaryRange, bool meleeArea, bool dragonLine) =>
        distance <= ordinaryRange ? 0 :
        meleeArea && distance <= 5f ? 1 :
        dragonLine && distance <= 10f ? 2 : 3;

    public static bool Prefers(XaiverTargetPriority priority, XaiverTargetSample candidate,
        XaiverTargetSample incumbent, ulong previousTarget)
    {
        if (!candidate.IsValid || priority == XaiverTargetPriority.Manual || !Enum.IsDefined(priority))
            return false;
        if (!incumbent.IsValid)
            return true;
        var comparison = priority is XaiverTargetPriority.HighestHpPercent or XaiverTargetPriority.LowestHpPercent
            ? ((ulong)candidate.CurrentHp * incumbent.MaxHp).CompareTo((ulong)incumbent.CurrentHp * candidate.MaxHp)
            : candidate.CurrentHp.CompareTo(incumbent.CurrentHp);
        if (comparison != 0)
            return priority is XaiverTargetPriority.HighestHp or XaiverTargetPriority.HighestHpPercent
                ? comparison > 0 : comparison < 0;
        if ((candidate.Id == previousTarget) != (incumbent.Id == previousTarget))
            return candidate.Id == previousTarget;
        return candidate.Id < incumbent.Id;
    }
}
