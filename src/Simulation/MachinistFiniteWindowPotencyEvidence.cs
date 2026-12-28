using XaiverRotation.Engine;

namespace XaiverRotation.Simulation;

/// <summary>Independent game-data identity, not a playable plan or readiness assertion.</summary>
public sealed record MchLv70PotencyEvidence(uint Row, string Name, int AcquiredAt, uint QuestUnlock,
    uint ComboPredecessorRoot, bool PreservesCombo, int BaseRecastMs, int MaxChargesAt70,
    int? SourcedDirectPotencyAt70, string Limitation);

public sealed record MchUnresolvedPotencyDelta(uint Row, int BaselineCount, int ProposedCount);
public sealed record MchReplayPotencyComparison(bool Available, string Reason,
    int KnownBaselineSubtotal, int KnownProposedSubtotal,
    IReadOnlyList<MchUnresolvedPotencyDelta> UnresolvedRows,
    int? ExactDifferenceForThesePaths);

/// <summary>
/// Source-limited adjudication of two already generated *synthetic* legal paths.
/// No optimization, damage formula, external runtime dependency, or live target lifetime.
/// Refuses to invent synced tool/combination potency from trait-modified Lv100 descriptions.
/// </summary>
public static class MachinistFiniteWindowPotencyEvidence
{
    // Official 7.5 Machinist job guide, Action.csv blob 515b6738,
    // ActionTransient.csv blob a89cfb6d, Trait.csv blob 06f0c0f3 and TraitTransient.csv blob 24abfbe.
    // Raw descriptions are max-level. The three unupgraded potency rows below are unaffected
    // by the listed potency traits. Every uncertain synced potency is intentionally null.
    public static IReadOnlyList<MchLv70PotencyEvidence> Catalog { get; } = Array.AsReadOnly<MchLv70PotencyEvidence>(
    [
        new(7411, "Heated Split Shot", 54, 67243, 0, false, 2500, 0, null, "Lv84/94 Marksman's Mastery changes potency; Lv70 synced tooltip not captured."),
        new(7412, "Heated Slug Shot", 60, 67248, 2866, false, 2500, 0, null, "Lv84/94 Marksman's Mastery changes potency; exact Lv70 combo potency not captured."),
        new(7413, "Heated Clean Shot", 64, 0, 2868, false, 2500, 0, null, "Lv84/94 Marksman's Mastery changes potency; exact Lv70 combo potency not captured."),
        new(16498, "Drill", 58, 67246, 0, true, 20000, 1, null, "Lv94 potency/charge upgrade; 7.4 explicitly raises Lv94 potency only. Lv70 potency not determined."),
        new(2872, "Hot Shot", 4, 0, 0, true, 40000, 1, 240, "Old action before Lv76 replacement; no potency change from the listed traits. One ordinary cooldown, not a charge trait."),
        new(2874, "Gauss Round", 15, 0, 0, true, 30000, 2, 130, "Third charge at Lv74; replaced at Lv92. Direct hit potency from guide and ActionTransient."),
        new(2890, "Ricochet", 50, 67240, 0, true, 30000, 2, 130, "Third charge at Lv74; replaced at Lv92. First target only; no splash damage scored."),
    ]);

    public static MchReplayPotencyComparison CompareSyntheticPaths(MchReplayResult replay)
    {
        if (!replay.Available || !replay.Synthetic || replay.LastSafeHitBefore is not long limit)
            return new(false, "Only an available labelled synthetic path pair may be audited here.", 0, 0, [], null);
        var catalog = Catalog.ToDictionary(x => x.Row);
        // Do not accept injected unknown rows or fabricated counts/timestamps. These are
        // already bounded simulation plans, not an importer for arbitrary combat logs.
        bool Valid(IReadOnlyList<MchReplayHit> hits) => hits.Count <= 10 &&
            hits.Count(x => !x.OffGcd) <= 5 && hits.Count(x => x.OffGcd) <= hits.Count(x => !x.OffGcd) &&
            hits.Select(x=> x.StartAt).SequenceEqual(hits.Select(x=> x.StartAt).Distinct().Order()) &&
            hits.All(h => catalog.TryGetValue(h.Row, out var evidence) && h.StartAt >= 0 && h.HitAt >= h.StartAt &&
                h.HitAt < limit && h.OffGcd == (evidence.Row is 2874 or 2890) &&
                XaiverMachinistActionRows.Matches(evidence.Row, evidence.Name, 31, 96, false));
        if (!Valid(replay.Baseline) || !Valid(replay.Search))
            return new(false, "Paths violate replay identity, timing or depth bounds.", 0, 0, [], null);
        // Ignore the synthetic scores entirely. Known direct tooltips only.
        int Known(IReadOnlyList<MchReplayHit> hits) => hits.Sum(h => catalog[h.Row].SourcedDirectPotencyAt70 ?? 0);
        var before = Known(replay.Baseline);
        var after = Known(replay.Search);
        var missing = Catalog.Where(x => !x.SourcedDirectPotencyAt70.HasValue)
            .Select(x => new MchUnresolvedPotencyDelta(x.Row,
                replay.Baseline.Count(h => h.Row == x.Row), replay.Search.Count(h => h.Row == x.Row)))
            .Where(x => x.BaselineCount != 0 || x.ProposedCount != 0)
            .ToArray();
        // Because the same exact row has the same direct unbuffed score and combo legality
        // in both paths, equal unknown counts cancel. Unequal counts cannot establish a
        // numerical difference; do not pick a winner based on an assumed missing value.
        int? exactDelta = missing.All(x => x.BaselineCount == x.ProposedCount) ? after - before : null;
        return new(true, exactDelta is null
            ? "Indeterminate: unknown level-70 potency coefficients differ; no sourced improvement claimed."
            : "The same unresolved rows cancel; exact direct-tooltip difference for these hypothetical paths only.",
            before, after, Array.AsReadOnly(missing), exactDelta);
    }
}
