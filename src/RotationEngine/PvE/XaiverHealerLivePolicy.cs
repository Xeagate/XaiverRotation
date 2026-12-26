namespace XaiverRotation.Engine;

public readonly record struct XaiverHealerAlly(ulong Id, uint Hp, uint MaxHp, float Distance);
public readonly record struct XaiverHealingNeed(ulong Target, bool Group, double TargetHpPercent = 100);

public readonly record struct XaiverFeyUnionRecipient(ulong Id, uint Source, float StatusSeconds,
    uint Hp, uint MaxHp, bool Dead);

public static class XaiverHealerLivePolicy
{
    // Blood Lily does not time out; don't trade the last usable Sacred Sight cast for Misery.
    public static bool PrioritizeGlareIV(float remaining, int stacks, float gcdSeconds) =>
        float.IsFinite(remaining) && remaining > 0 && float.IsFinite(gcdSeconds) &&
        gcdSeconds is > 0 and <= 3 && remaining <= gcdSeconds * (stacks is >= 1 and <= 3 ? stacks : 1);

    // Medicine consumes an entire optional weave. Reject incomplete/low-HP party observations,
    // known incoming damage, triage, cleansing, or a ready non-damage utility action.
    public static bool MayUseMedicine(bool hasEnemy, bool triage, bool incomingDamage,
        bool utilityPending, bool healingPreparation, IEnumerable<(uint Hp, uint MaxHp)> party)
    {
        if (!hasEnemy || triage || incomingDamage || utilityPending || healingPreparation) return false;
        var observed = false;
        foreach (var member in party)
        {
            observed = true;
            if (member.Hp == 0 || member.MaxHp == 0 || member.Hp > member.MaxHp ||
                (ulong)member.Hp * 100 < (ulong)member.MaxHp * 90) return false;
        }
        return observed;
    }

    // Regular mitigation uses an ordinary safe weave. In a targetless support
    // session the ready GCD is genuinely idle only after triage and other actions
    // are resolved, with no pending cast/GCD or requested card.
    public static bool PartyMitigationWindow(bool weave, bool shortGcd, bool gcdReady,
        bool noEnemy, bool hasAction, bool triage, bool cardPending, bool pendingGcd) =>
        (weave && !shortGcd) || (gcdReady && noEnemy && !hasAction && !triage && !cardPending && !pendingGcd);

    public static bool MayRefillScholarDuringDowntime(bool hasEnemy, bool triage, bool weave, int flow) =>
        !hasEnemy && !triage && weave && flow == 0;

    // An unknown duration should not authorize overwriting a buff, or spending a held crown under it.
    public static bool DivinationBlocksRecast(float remaining) => !float.IsFinite(remaining) || remaining > 0;
    public static bool DivinationCoversCrown(float remaining) => float.IsFinite(remaining) && remaining > 1;

    // Advance only the preparation, never the actual transformed DoT. Invalid/missing
    // recast data or an already armed Sage keeps the normal refresh threshold.
    public static float SageDotPreparationThreshold(bool armed, int eukrasiaRecastMs) =>
        2.5f + (!armed && eukrasiaRecastMs is > 0 and <= 1500 ? eukrasiaRecastMs / 1000f : 0);

    public static bool MayRecoverFairy(long absentMilliseconds, long sinceAcceptedSummonMilliseconds) =>
        absentMilliseconds >= 1_000 && sinceAcceptedSummonMilliseconds >= 6_000;

    public const uint FeyUnionRecipientStatus = 1223;
    public const uint DissolveUnionRow = 7869;

    // Only an unambiguous currently owned link can authorize auto-release.
    // Unknown or another Scholar's source does not count. If several matching
    // observations arrive, every recipient must be eligible before cancelling.
    public static bool MayDissolveOwnFeyUnion(uint self, uint ownedFairy, bool tankbusterSoon,
        IEnumerable<XaiverFeyUnionRecipient> recipients)
    {
        if (self == 0) return false;
        var found = false;
        foreach (var recipient in recipients)
        {
            if (recipient.Id == 0 || recipient.Source == 0 ||
                (recipient.Source != self && (ownedFairy == 0 || recipient.Source != ownedFairy)) ||
                !float.IsFinite(recipient.StatusSeconds) || recipient.StatusSeconds <= 0)
                continue;
            found = true;
            if (recipient.Dead && recipient.Hp == 0) continue;
            if (tankbusterSoon || recipient.Dead || recipient.Hp == 0 || recipient.MaxHp == 0 ||
                recipient.Hp > recipient.MaxHp || (ulong)recipient.Hp * 100 < (ulong)recipient.MaxHp * 95)
                return false;
        }
        return found;
    }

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
        var ranked = RankInjured(allies);
        return ranked.Count > 0 ? ranked[0] : new(0, false);
    }

    // Keep the same injury and group thresholds. Retain alternate recipients so
    // the live adapter can check actual native readiness for each target.
    public static IReadOnlyList<XaiverHealingNeed> RankInjured(IEnumerable<XaiverHealerAlly> allies)
    {
        var seen = new HashSet<ulong>();
        var injured = new List<(ulong Id, double HpPercent)>();
        var groupCount = 0;
        foreach (var ally in allies)
        {
            if (ally.Id == 0 || ally.Hp == 0 || ally.MaxHp == 0 || ally.Hp > ally.MaxHp ||
                !float.IsFinite(ally.Distance) || ally.Distance is < 0 or > 28 ||
                !seen.Add(ally.Id))
                continue;
            var hp = 100.0 * ally.Hp / ally.MaxHp;
            if (hp >= 70) continue;
            if (ally.Distance <= 15) groupCount++;
            injured.Add((ally.Id, hp));
        }
        var group = groupCount >= 2;
        return injured.OrderBy(x => x.HpPercent).ThenBy(x => x.Id)
            .Select(x => new XaiverHealingNeed(x.Id, group, x.HpPercent)).ToArray();
    }
}
