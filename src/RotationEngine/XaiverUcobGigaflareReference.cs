namespace XaiverRotation.Engine;

/// <summary>Only verified P3 native Gigaflare, not an executable skill ticket.</summary>
public readonly record struct XaiverUcobGigaflareEvidence(ulong Boss, uint BossOid, int Ordinal,
    long StartedAt, long EndsAt, uint Territory = 733, ulong Companion=0)
{
    public uint Action => XaiverPartyRaidwideSpec.For(Territory)?.Action ?? 0;
    public int Phase => (int)(XaiverPartyRaidwideSpec.For(Territory)?.Phase ?? 0);
}

// Historical type names retained for source compatibility with .395 tests.
public readonly record struct XaiverUcobGigaflareIntent(int Ordinal, uint Territory = 733);
public readonly record struct XaiverUcobGigaflareLease(ulong Boss, uint BossOid, int Ordinal,
    long StartedAt, long EndsAt, long SampledAt, ulong Actor, uint Job, ulong Pull, uint Territory = 733, ulong Companion=0)
{
    public uint Action => XaiverPartyRaidwideSpec.For(Territory)?.Action ?? 0;
}

public readonly record struct XaiverUcobGigaflareReferenceAction(uint Row, uint Level, string Name);

/// <summary>Read-only bridge from existing selector metadata to the existing observed raid journal.
/// Never a native send, consent, lease, reservation, cooldown or actual recipient decision.</summary>
public sealed class XaiverUcobGigaflareReference
{
    private readonly XaiverUcobMitigationOccurrences occurrences = new();
    private bool invalid;
    private int phase;
    private long sampledAt = -1;

    public void Invalidate() => invalid = true;
    public void Reset() { occurrences.Reset(); invalid = false; phase = 0; sampledAt = -1; }

    public XaiverUcobGigaflareEvidence? Observe(XaiverUcobRaidPreview preview, long elapsed,
        IReadOnlyList<XaiverUcobActor> actors, bool nativeCombat, bool suppressed)
    {
        if (invalid) return null;
        var current = preview.Phase;
        if (current == 0) return null; // waiting for initial P1, not a guessed phase.
        if (current > 3) { invalid = true; return null; }
        if (!nativeCombat || suppressed || elapsed < 0 ||
            (sampledAt >= 0 && (elapsed < sampledAt || elapsed - sampledAt > 500)) ||
            current < phase || current > phase + 1)
        {
            invalid = true;
            return null;
        }
        var (oid, action) = current switch
        {
            1 => (XaiverUcobRaidPreview.Twintania, 9897u),
            2 => (XaiverUcobRaidPreview.Nael, 9910u),
            _ => (XaiverUcobRaidPreview.Bahamut, 9941u),
        };
        var members = actors.Where(x => x.Oid == oid && x.Instance != 0).Take(2).ToArray();
        if (members.Length != 1 || members[0].Dead ||
            !preview.MatchesTankbusterCaster(oid, members[0].Instance, action) ||
            !members[0].Targetable && !(current == 3 && preview.P3VerifiedDowntime && members[0].Cast == 0))
        { invalid = true; return null; }
        sampledAt = elapsed;
        phase = current;
        occurrences.Observe(current, elapsed, actors, preview.MatchesMitigationCaster,
            verifiedP3Downtime: preview.P3VerifiedDowntime);
        if (!occurrences.Verified) { invalid = true; return null; }
        return occurrences.Gigaflare(elapsed, actors);
    }

    // Effective encounter sync, not a claim that the character has unlocked the
    // action, that current coverage is enough, or that it is ready to submit.
    public static IReadOnlyList<XaiverUcobGigaflareReferenceAction> Actions(uint job, uint level) => ActionsForScope(job,level,70);
    public static IReadOnlyList<XaiverUcobGigaflareReferenceAction> ActionsForScope(uint job,uint level,uint syncLevel)
    {
        level = Math.Min(level, syncLevel);
        if (XaiverTankDefensePolicy.Supported(job))
            return XaiverTankDefensePolicy.Actions(job, level, XaiverTankDefenseKind.Raidwide)
                .Where(a => a.Level <= level)
                .Select(a => new XaiverUcobGigaflareReferenceAction(a.Row, a.Level, a.Name))
                .Concat(level >= 22 ? new[] { new XaiverUcobGigaflareReferenceAction(7535,22,"Reprisal") } : [])
                .ToArray();
        return XaiverPartyMitigationPolicy.Actions(job).Where(a => a.Level <= level)
            .Select(a => new XaiverUcobGigaflareReferenceAction(a.Row,a.Level,a.Name)).ToArray();
    }
}
