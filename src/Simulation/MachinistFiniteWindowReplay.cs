using XaiverRotation.Engine;

namespace XaiverRotation.Simulation;

// Offline replay only. Never consume these results from a game action executor.
public sealed record MchReplayFrame(long At, ulong Boss, uint Npc, bool? Targetable, bool? StopDamage);
public sealed record MchReplayWindow(uint Territory, uint Phase, ulong Pull, XaiverUcobActor Anchor,
    IReadOnlyList<MchReplayFrame> Frames, long Now, int SafetyMs, bool Synthetic);

public enum MchReplayCombo { None, Split, Slug }
public sealed record MchReplayAction(uint Row, string Name, int UnlockLevel, int Score, int HeatGain, int BatteryGain,
    MchReplayCombo? RequiredCombo, MchReplayCombo? NextCombo, int RecastMs, int MaxCharges,
    int HitDelayMs, int LockMs, bool OffGcd, int BaselinePriority);
public sealed record MchReplayCharge(uint Row, int Charges, long? NextChargeAt);
public sealed record MchReplayState(int Level, int Heat, int Battery, MchReplayCombo Combo,
    long ComboExpiresAt, int ComboDurationMs, int GcdMs, long FirstGcdAt, long InitialAnimationBusyUntil,
    bool SingleTarget, bool OtherEffectsAbsent, bool ReadySnapshotComplete,
    IReadOnlyList<MchReplayCharge> Charges);
public sealed record MchReplayHit(uint Row, long StartAt, long HitAt, int Score, bool OffGcd);
public sealed record MchReplayResult(bool Available, string Reason, bool Synthetic, long? LastSafeHitBefore,
    IReadOnlyList<MchReplayHit> Baseline, IReadOnlyList<MchReplayHit> Search, int BaselineScore, int SearchScore);

/// <summary>
/// Exhaustive, deterministic 3-5 GCD replay micro-search of a small supplied MCH subset.
/// It scores only explicit direct-hit benefits. Recorded lookahead is not a live lifetime prediction.
/// Unsupported buffs, delayed damage, hypercharge, pet effects and unknown mechanics invalidate the input.
/// </summary>
public static class MachinistFiniteWindowReplay
{
    private sealed record Node(long Gcd, long Busy, int Heat, int Battery, MchReplayCombo Combo,
        long ComboEnd, Dictionary<uint, MchReplayCharge> Charges, List<MchReplayHit> Hits, int Score);
    private static readonly HashSet<uint> AllowedRows = [7411, 7412, 7413, 16498, 2872, 2874, 2890];

    public static MchReplayResult Evaluate(MchReplayWindow window, MchReplayState state,
        IReadOnlyList<MchReplayAction> actions, int maxGcds = 5)
    {
        MchReplayResult Invalid(string reason) => new(false, reason, window.Synthetic, null, [], [], 0, 0);
        // A boolean cannot authenticate a real fight trace or synced tooltip.
        // Until a validated capture importer exists, only labelled fixture research is executable.
        if (!window.Synthetic) return Invalid("No authenticated native fight/level-70 potency capture supplied; non-synthetic scoring is unavailable.");
        if (!TryEnd(window, out var end)) return Invalid("No continuous, uniquely scoped replay anchor and known stop boundary.");
        if (maxGcds is < 3 or > 5 || state.Level != 70 || !state.SingleTarget ||
            !state.OtherEffectsAbsent || !state.ReadySnapshotComplete || state.Heat is < 0 or > 100 ||
            state.Battery is < 0 or > 100 || !Enum.IsDefined(state.Combo) ||
            state.FirstGcdAt < window.Now || state.FirstGcdAt - window.Now > state.GcdMs ||
            state.InitialAnimationBusyUntil < window.Now || state.InitialAnimationBusyUntil - window.Now > 5000 ||
            state.GcdMs is < 1500 or > 3000 || state.ComboDurationMs is < 1000 or > 60000)
            return Invalid("Unsupported or incomplete job snapshot.");
        if (actions.Count != AllowedRows.Count || actions.Select(x => x.Row).Distinct().Count() != actions.Count ||
            actions.Count(x => x.OffGcd) > 2 || actions.Any(a => !ActionValid(a, state.Level)) ||
            state.Charges.Select(x => x.Row).Distinct().Count() != state.Charges.Count)
            return Invalid("Action model is missing, ambiguous, out of scope, or illegal at effective level.");
        var chargeMap = state.Charges.ToDictionary(x => x.Row);
        var charged = actions.Where(a => a.MaxCharges > 0).ToArray();
        if (chargeMap.Count != charged.Length || charged.Any(a => !chargeMap.TryGetValue(a.Row, out var c) ||
            c.Charges < 0 || c.Charges > a.MaxCharges ||
            (c.Charges == a.MaxCharges) != (c.NextChargeAt is null) ||
            c.NextChargeAt is long at && (at <= window.Now || at - window.Now > a.RecastMs)))
            return Invalid("Cooldown/charge evidence is incomplete or invalid.");
        var root = new Node(state.FirstGcdAt, state.InitialAnimationBusyUntil, state.Heat, state.Battery,
            state.Combo, state.ComboExpiresAt, chargeMap, [], 0);
        var gcds = actions.Where(a => !a.OffGcd).OrderBy(a => a.BaselinePriority).ThenBy(a => a.Row).ToArray();
        var weaves = actions.Where(a => a.OffGcd).OrderBy(a => a.BaselinePriority).ThenBy(a => a.Row).ToArray();
        // Empty branch is intentional: stop, do not manufacture a hit beyond the observed boundary.
        Node Search(Node node, int depth)
        {
            if (depth >= maxGcds) return node;
            var best = node;
            foreach (var gcd in gcds)
            {
                var after = TryHit(node, gcd, node.Gcd, end);
                if (after is null) continue;
                var next = after with { Gcd = node.Gcd + state.GcdMs };
                var plain = Search(next, depth + 1);
                if (plain.Score > best.Score) best = plain;
                foreach (var weave in weaves)
                {
                    var woven = TryHit(next, weave, next.Busy, end);
                    // No clipping, even on last GCD: keep native GCD schedule invariant.
                    if (woven is null || woven.Busy > next.Gcd) continue;
                    var branch = Search(woven, depth + 1);
                    if (branch.Score > best.Score) best = branch;
                }
            }
            return best;
        }
        Node? TryHit(Node node, MchReplayAction action, long start, long boundary)
        {
            if (start < node.Busy || start + action.HitDelayMs >= boundary ||
                node.Heat + action.HeatGain is < 0 or > 100 || node.Battery + action.BatteryGain is < 0 or > 100 ||
                action.RequiredCombo is MchReplayCombo required &&
                    ((node.ComboEnd > start ? node.Combo : MchReplayCombo.None) != required))
                return null;
            var charges = new Dictionary<uint, MchReplayCharge>(node.Charges);
            // Advance each charge independently; never create a charge while already at cap.
            foreach (var model in charged)
            {
                var c = charges[model.Row];
                while (c.NextChargeAt is long due && due <= start && c.Charges < model.MaxCharges)
                {
                    var count = c.Charges + 1;
                    c = c with { Charges = count, NextChargeAt = count == model.MaxCharges ? null : due + model.RecastMs };
                }
                if (model.Row == action.Row)
                {
                    if (c.Charges == 0) return null;
                    c = c with { Charges = c.Charges - 1, NextChargeAt = c.NextChargeAt ?? start + model.RecastMs };
                }
                charges[model.Row] = c;
            }
            var hits = new List<MchReplayHit>(node.Hits) { new(action.Row, start, start + action.HitDelayMs, action.Score, action.OffGcd) };
            return node with { Busy = start + action.LockMs, Heat = node.Heat + action.HeatGain,
                Battery = node.Battery + action.BatteryGain, Combo = action.NextCombo ?? node.Combo,
                ComboEnd = action.NextCombo.HasValue ? start + state.ComboDurationMs : node.ComboEnd,
                Charges = charges, Hits = hits, Score = node.Score + action.Score };
        }
        var baseline = root;
        for (int i = 0; i < maxGcds; ++i)
        {
            var next = gcds.Select(a => TryHit(baseline, a, baseline.Gcd, end)).FirstOrDefault(n => n is not null);
            if (next is null) break;
            baseline = next with { Gcd = baseline.Gcd + state.GcdMs };
            var weave = weaves.Select(a => TryHit(baseline, a, baseline.Busy, end))
                .FirstOrDefault(n => n is not null && n.Busy <= baseline.Gcd);
            if (weave is not null) baseline = weave;
        }
        var best = Search(root, 0);
        return new(true, "Offline direct-hit score; not a complete job or live DPS model.", window.Synthetic, end,
            baseline.Hits.AsReadOnly(), best.Hits.AsReadOnly(), baseline.Score, best.Score);
    }

    private static bool ActionValid(MchReplayAction a, int level)
    {
        if (!AllowedRows.Contains(a.Row) || !XaiverMachinistActionRows.Matches(a.Row, a.Name, 31, 96, false) ||
            a.UnlockLevel > level || a.Score is < 0 or > 5000 || a.HitDelayMs is < 0 or > 3000 ||
            a.LockMs is < 100 or > 1500) return false;
        // Lv70 forms and resources: official job guide and existing native row guards.
        // Scores and hit/lock timings remain explicitly supplied replay hypotheses.
        var expected = a.Row switch
        {
            7411 => (54, 5, 0, MchReplayCombo.None, MchReplayCombo.Split, 0, 0, false),
            7412 => (60, 5, 0, MchReplayCombo.Split, MchReplayCombo.Slug, 0, 0, false),
            7413 => (64, 5, 10, MchReplayCombo.Slug, MchReplayCombo.None, 0, 0, false),
            16498 => (58, 0, 0, (MchReplayCombo?)null, (MchReplayCombo?)null, 20_000, 1, false),
            2872 => (4, 0, 20, (MchReplayCombo?)null, (MchReplayCombo?)null, 40_000, 1, false),
            2874 => (15, 0, 0, (MchReplayCombo?)null, (MchReplayCombo?)null, 30_000, 2, true),
            2890 => (50, 0, 0, (MchReplayCombo?)null, (MchReplayCombo?)null, 30_000, 2, true),
            _ => throw new InvalidOperationException()
        };
        return expected == (a.UnlockLevel, a.HeatGain, a.BatteryGain, a.RequiredCombo, a.NextCombo,
            a.RecastMs, a.MaxCharges, a.OffGcd);
    }

    private static bool TryEnd(MchReplayWindow w, out long safeEnd)
    {
        safeEnd = 0;
        // Narrow UCoB P3 scope: identity comes from existing native observation, not an editor timestamp.
        // A recorded targetability/stop edge is mandatory: no nominal cast-duration estimate.
        if (w.Territory != XaiverUcobRaidPreview.Territory || w.Phase != 3 || w.Pull == 0 ||
            w.Anchor.Instance == 0 || w.Anchor.Oid != XaiverUcobRaidPreview.Bahamut ||
            !w.Anchor.Targetable || w.Anchor.Dead || w.Anchor.SuppressHint ||
            w.Anchor.Cast is not (>= 9954 and <= 9959) || w.Anchor.CastOnset < 0 ||
            w.Anchor.NativeCastLength is < 3850 or > 4150 ||
            w.Now < w.Anchor.CastOnset || w.Now - w.Anchor.CastOnset > 15000 || w.SafetyMs is < 100 or > 1000 ||
            w.Frames.Count is < 2 or > 128) return false;
        long last = -1;
        bool nowSeen = false;
        foreach (var f in w.Frames)
        {
            if (f.Boss != w.Anchor.Instance || f.Npc != w.Anchor.Oid || f.At < 0 ||
                f.Targetable is null || f.StopDamage is null ||
                (last < 0 ? f.At != w.Anchor.CastOnset : f.At <= last || f.At - last > 500))
                return false;
            if (f.At == w.Now) nowSeen = f.Targetable == true && f.StopDamage == false;
            // Earlier stop or loss of targetability always wins. Never search across a gap.
            if (f.Targetable == false || f.StopDamage == true)
            {
                safeEnd = last - w.SafetyMs; // Last positively safe sample, not the first unsafe sample.
                return nowSeen && safeEnd > w.Now && safeEnd - w.Now <= 15000;
            }
            last = f.At;
        }
        return false;
    }
}
