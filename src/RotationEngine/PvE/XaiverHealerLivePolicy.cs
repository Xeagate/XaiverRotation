namespace XaiverRotation.Engine;

public readonly record struct XaiverHealerAlly(ulong Id, uint Hp, uint MaxHp, float Distance);
public readonly record struct XaiverHealingNeed(ulong Target, bool Group, double TargetHpPercent = 100);

public static class XaiverHealerLivePolicy
{
    public static bool MayRecoverFairy(long absentMilliseconds, long sinceAcceptedSummonMilliseconds) =>
        absentMilliseconds >= 1_000 && sinceAcceptedSummonMilliseconds >= 6_000;

    public static bool UsesSageShortNativeGcd(uint job, string? name) =>
        job == 40 && (name == "Eukrasia" || name?.StartsWith("Eukrasian ", StringComparison.Ordinal) == true);

    public static bool TryObserveSageShortNativeGcd(float cycle, float elapsed, out float remaining)
    {
        remaining = cycle - elapsed;
        return float.IsFinite(remaining) && float.IsFinite(cycle) && cycle is > 0 and <= 2.05f &&
            elapsed >= 0 && remaining > 0;
    }

    // An explicitly requested, already verified friendly focus needs no hostile anchor.
    // Never steal a pending healing or attack action, and never run outside a usable slot.
    public static bool MayPlayTargetlessCard(bool hasEnemy, bool hasTriageNeed, bool hasAction,
        bool gcdReady, bool weave, ulong requestedFocus) =>
        !hasEnemy && !hasTriageNeed && !hasAction && requestedFocus != 0 && (gcdReady || weave);

    public static bool UseBenediction(double hpPercent) => double.IsFinite(hpPercent) && hpPercent is > 0 and <= 25;

    public static bool PrioritizeCriticalRecipient(bool groupNeedsHealing, double recipientHpPercent) =>
        groupNeedsHealing && UseBenediction(recipientHpPercent);

    public static bool MultipleTargetsForAreaDamage(bool areaEnabled, int verifiedTargets) =>
        areaEnabled && verifiedTargets >= 3;

    public static float AreaDamageEdge(float centerDistance, float hitboxRadius) =>
        float.IsFinite(centerDistance) && centerDistance >= 0 &&
        float.IsFinite(hitboxRadius) && hitboxRadius >= 0
            ? Math.Max(0, centerDistance - hitboxRadius) : float.PositiveInfinity;

    public static bool HasExtraHealingCharge(uint job, string action, int effectiveLevel) => (job, action) switch
    {
        (24, "Tetragrammaton") => effectiveLevel >= 98,
        (33, "Essential Dignity") => effectiveLevel >= 78,
        (33, "Celestial Intersection") => effectiveLevel >= 88,
        _ => false
    };

    public static bool InSelfAreaDamageRange(float enemyEdgeDistance, float radius) =>
        float.IsFinite(enemyEdgeDistance) && float.IsFinite(radius) && radius > 0 && enemyEdgeDistance <= radius;

    public static bool CanSpendLordOfCrowns(float enemyEdgeDistance, bool divinationActive,
        bool divinationEnabled, bool nextDrawReady) =>
        InSelfAreaDamageRange(enemyEdgeDistance, 20) &&
        (divinationActive || !divinationEnabled || nextDrawReady);

    public static XaiverHealingNeed Observe(IEnumerable<XaiverHealerAlly> allies)
    {
        var seen = new HashSet<ulong>();
        var priority = 100.0;
        ulong target = 0;
        var groupCount = 0;
        foreach (var ally in allies)
        {
            if (ally.Id == 0 || ally.Hp == 0 || ally.MaxHp == 0 || ally.Hp > ally.MaxHp ||
                !float.IsFinite(ally.Distance) || ally.Distance is < 0 or > 28 ||
                !seen.Add(ally.Id))
                continue;
            var hp = 100.0 * ally.Hp / ally.MaxHp;
            if (hp < 70 && ally.Distance <= 15) groupCount++;
            if (hp < 70 && (hp < priority || (hp == priority && ally.Id < target)))
            {
                priority = hp;
                target = ally.Id;
            }
        }
        return new(target, groupCount >= 2, priority);
    }
}
