namespace XaiverRotation.Engine;

public readonly record struct XaiverDmuActorSample(ulong Instance, uint Oid, bool Targetable, bool Defeated, uint Cast);
public enum XaiverDmuP4Evidence { None, P4Kefka, EarlierUpsurge, Tsunami, Hold, TerminalUpsurge, P5 }

/** Observes only the source-pinned P4→P5 transition. A clock cannot create evidence. */
public sealed class XaiverDmuMachinistBurstGate
{
    public const uint Territory = 1363;
    private const uint P4Oid = 0x482B, P5Oid = 0x4C37, P4OtherBosses = 49884, UltimaUpsurge = 49738;
    public const string DropReason = "絕妖星後段轉場：不送出舊的野火、超荷或女王。";
    private Dictionary<ulong, uint> previousCasts = new(), currentCasts = new();
    private ulong p4Instance, p5Instance;
    private bool p5Targetable, returnQueenSpent;
    public ulong ObservedP5Instance => p5Instance;
    public bool IsP5Targetable => p5Targetable;
    public long? P5FirstTargetableAt { get; private set; }
    public XaiverDmuP4Evidence Evidence { get; private set; }

    public void Reset()
    {
        previousCasts.Clear();
        currentCasts.Clear();
        p4Instance = p5Instance = 0;
        p5Targetable = returnQueenSpent = false;
        P5FirstTargetableAt = null;
        Evidence = XaiverDmuP4Evidence.None;
    }

    public void Observe(uint territory, ReadOnlySpan<XaiverDmuActorSample> actors, long now)
    {
        if (territory != Territory)
        {
            Reset();
            return;
        }

        // A cast that merely remains visible cannot become evidence for a later marker.
        currentCasts.Clear();
        ulong p4Marker = 0, availableP5 = 0;
        var p4CanStillBeHit = false;
        var p4Present = false;
        var p4MarkerAmbiguous = false;
        var p5Ambiguous = false;
        var earlierUpsurge = false;
        var tsunami = false;
        var lightning = false;
        foreach (var actor in actors)
        {
            if (actor.Instance == 0) continue;
            if (p4Instance != 0 && actor.Instance == p4Instance && actor.Oid == P4Oid && !actor.Defeated)
            {
                p4Present = true;
                p4CanStillBeHit |= actor.Targetable;
            }
            if (actor.Oid == P5Oid && actor.Instance != p4Instance && actor.Targetable && !actor.Defeated)
            {
                p5Ambiguous |= availableP5 != 0 && availableP5 != actor.Instance;
                availableP5 = actor.Instance;
            }
            if (actor.Defeated || actor.Cast == 0) continue;
            currentCasts[actor.Instance] = actor.Cast;
            if (previousCasts.TryGetValue(actor.Instance, out var old) && old == actor.Cast) continue;
            if (actor.Oid == P4Oid && actor.Cast == P4OtherBosses && actor.Targetable)
            {
                p4MarkerAmbiguous |= p4Marker != 0 && p4Marker != actor.Instance;
                p4Marker = actor.Instance;
            }
            // 0x482B also appears earlier in this duty. Only the instance
            // which cast the P4 opening marker can supply either 49738 edge.
            earlierUpsurge |= actor.Instance == p4Instance && actor.Oid == P4Oid && actor.Cast == UltimaUpsurge;
            tsunami |= actor.Cast is 47908 or 47909;
            lightning |= actor.Cast is 47775 or 47776 or 47777;
        }
        (previousCasts, currentCasts) = (currentCasts, previousCasts);
        // Pinned MasterPlayer a2caabed: timeline DMU L514–515, 591–643;
        // DMUP4 L243–259 verifies these predecessor casts. Do not advance twice
        // from events first seen in the same object-table sample.
        switch (Evidence)
        {
            case XaiverDmuP4Evidence.None when p4Marker != 0 && !p4MarkerAmbiguous:
                p4Instance = p4Marker;
                Evidence = XaiverDmuP4Evidence.P4Kefka;
                break;
            case XaiverDmuP4Evidence.P4Kefka when earlierUpsurge:
                Evidence = XaiverDmuP4Evidence.EarlierUpsurge;
                break;
            case XaiverDmuP4Evidence.EarlierUpsurge when p4Present && tsunami:
                Evidence = XaiverDmuP4Evidence.Tsunami;
                break;
            case XaiverDmuP4Evidence.Tsunami when p4Present && lightning:
                Evidence = XaiverDmuP4Evidence.Hold;
                break;
            case XaiverDmuP4Evidence.Hold when earlierUpsurge:
                Evidence = XaiverDmuP4Evidence.TerminalUpsurge;
                break;
        }

        // Like the reference's targetability condition, only positive targetability
        // of the live P5 actor can release. Merely losing P4, or a countdown, is not enough.
        if (p5Instance == 0 && p4Instance != 0 && !p4CanStillBeHit && availableP5 != 0 && !p5Ambiguous)
        {
            p5Instance = availableP5;
            P5FirstTargetableAt = now;
            Evidence = XaiverDmuP4Evidence.P5;
        }
        p5Targetable = p5Instance != 0 && availableP5 == p5Instance && !p5Ambiguous;
    }

    public void MarkObservationUnavailable() => p5Targetable = false;

    public static bool IsMachinistStart(uint job, uint row) => job == 31 && row is 2878 or 17209 or 16501 or 2864;

    public bool BlocksStart(uint job, uint row, ulong target) =>
        IsMachinistStart(job, row) &&
        (Evidence is XaiverDmuP4Evidence.Hold or XaiverDmuP4Evidence.TerminalUpsurge ||
            Evidence == XaiverDmuP4Evidence.P5 && (!p5Targetable || target != p5Instance));

    public bool CanAlignReturnQueen(ulong target, int battery, float observedRaidBuffSeconds) =>
        P5FirstTargetableAt.HasValue && p5Targetable && target == p5Instance &&
        !returnQueenSpent && battery == 100 && float.IsFinite(observedRaidBuffSeconds) && observedRaidBuffSeconds is >= 7 and <= 60;

    public void ObserveConfirmedQueenSpend(ulong target)
    {
        if (p5Targetable && target == p5Instance) returnQueenSpent = true;
    }
}
