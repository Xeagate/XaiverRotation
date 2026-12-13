namespace XaiverRotation.Engine;

// A single observation, not a queued instruction. The game selects which debuff
// to remove if the recipient has several. A successful request is not a cure.
public readonly record struct XaiverDispelCandidate(
    uint Job, ulong Actor, uint Territory, ulong Target, uint Status, ulong Source,
    float Remaining, float Distance, bool Priority, long SampledAt);

public sealed class XaiverDispelPolicy
{
    public const uint Esuna = 7568, Paean = 3561;
    public static bool Healer(uint job) => job is 24 or 28 or 33 or 40;
    public static bool Enabled(uint job, IReadOnlySet<uint>? saved) =>
        Healer(job) && saved?.Contains(job) == true;

    public static uint ActionFor(uint job, uint level, bool optedIn, bool inCombat, bool pvp) =>
        !optedIn || !inCombat || pvp ? 0u :
        job == 23 && level >= 35 ? Paean : Healer(job) && level >= 10 ? Esuna : 0u;

    public static bool Eligible(ulong id, uint hp, uint maxHp, float distance, bool targetable, bool hostile) =>
        id is not (0 or 0xE0000000) && hp > 0 && hp <= maxHp && targetable && !hostile &&
        float.IsFinite(distance) && distance is >= 0 and <= 30;

    public static bool Removable(bool canDispel, float remaining) =>
        canDispel && float.IsFinite(remaining) && remaining > 1.25f;

    // Rank potentially dangerous effects ahead of routine ones, never turn
    // an icon, stack value or editable watch-list entry into permission.
    public static bool Priority(uint icon, float remaining) =>
        (icon == 215503 && remaining > 3) || remaining > 20;

    public static bool Prefer(XaiverDispelCandidate candidate, XaiverDispelCandidate best) =>
        best.Target == 0 || (candidate.Priority != best.Priority ? candidate.Priority :
            candidate.Distance < best.Distance ||
            (candidate.Distance == best.Distance && candidate.Target < best.Target));

    // Different removable effects can coexist on a recipient. Accepting the
    // second must not clear the duplicate guard for the first.
    private readonly Dictionary<(ulong Target, uint Status, ulong Source), XaiverDispelCandidate> sent = new();
    private long blockedUntil;

    public void Reset()
    {
        sent.Clear();
        blockedUntil = 0;
    }

    public bool Allows(XaiverDispelCandidate candidate)
    {
        if (candidate.Actor is 0 or 0xE0000000 || candidate.Territory == 0 ||
            candidate.Target is 0 or 0xE0000000 || candidate.Status == 0 ||
            candidate.SampledAt < blockedUntil || !Removable(true, candidate.Remaining))
            return false;
        if (!sent.TryGetValue((candidate.Target, candidate.Status, candidate.Source), out var prior) || !SameEffect(prior, candidate))
            return true;
        var elapsed = (candidate.SampledAt - prior.SampledAt) / 1000d;
        // No application serial is available. A new expiry beyond jitter is
        // evidence of a refresh; a stuck timer by itself is not.
        return candidate.Remaining != prior.Remaining &&
            elapsed + candidate.Remaining > prior.Remaining + 1;
    }

    private static bool SameEffect(XaiverDispelCandidate a, XaiverDispelCandidate b) =>
        a.Job == b.Job && a.Actor == b.Actor && a.Territory == b.Territory &&
        a.Target == b.Target && a.Status == b.Status && a.Source == b.Source;

    public bool Confirm(XaiverDispelCandidate plan, XaiverDispelCandidate fresh) =>
        SameEffect(plan, fresh) && Allows(fresh) &&
        fresh.SampledAt - plan.SampledAt is >= 0 and <= 150 &&
        Math.Abs(fresh.Remaining - plan.Remaining) <= 0.25f;

    public void Accepted(XaiverDispelCandidate request, long now)
    {
        sent[(request.Target, request.Status, request.Source)] = request;
        blockedUntil = now + 1_250;
    }
}
