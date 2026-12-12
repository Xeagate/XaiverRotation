namespace XaiverRotation.Engine;

public readonly record struct XaiverDmuActorSample(ulong Instance, uint Oid, bool Targetable, bool Defeated, uint Cast, uint Hp = 0, uint MaxHp = 0, bool NativeDead = false);
public enum XaiverDmuP4ReleaseEvidence { None, MappedP4AndSelectableP5, OrderedP4AndSelectableP5, NativeP4DeathAndSelectableP5 }
public enum XaiverDmuP4Evidence { None, P4Kefka, EarlierUpsurge, Tsunami, Hold, TerminalUpsurge, P5 }

/** Observes only the source-pinned P4→P5 transition. A clock cannot create evidence. */
public sealed class XaiverDmuMachinistBurstGate
{
    public const uint Territory = 1363;
    private const uint P4Oid = 0x482B, P5Oid = 0x4C37, P4OtherBosses = 49884, UltimaUpsurge = 49738;
    public const string DropReason = "絕妖星轉場：不送出舊的野火、超荷或女王。";
    private Dictionary<ulong, uint> previousCasts = new(), currentCasts = new();
    private ulong p4Instance, p5Instance, p2Instance;
    private ulong p1Instance;
    private uint p1Oid;
    private bool p1FinalMarker, p1Retreat, p2Selectable;
    private bool p2Retreat, p3Selectable;
    private ulong p3Chaos, p3Exdeath;
    private bool chaosNativeDead, exdeathNativeDead, p3TerminalsConfirmed, p4Selectable, p4HistoryAmbiguous;
    private readonly HashSet<ulong> p4OidPreviouslyTargetable = new();
    public bool HoldingP3ToP4 => p3TerminalsConfirmed && !p4Selectable;
    public bool HoldingP1ToP2 => p1Retreat && !p2Selectable;
    public bool TracksP1Actor(ulong id) => p1Instance != 0 && p1Instance == id;
    public static bool IsP1SourceCast(uint cast) => cast is 50179 or 47801;
    public bool HoldingP2ToP3 => p2Retreat && !p3Selectable;
    private bool p5Targetable, returnQueenSpent;
    public ulong ObservedP5Instance => p5Instance;
    public bool IsP5Targetable => p5Targetable;
    public long? P5FirstTargetableAt { get; private set; }
    public long? P4NativeDeathObservedAt { get; private set; }
    public XaiverDmuP4ReleaseEvidence P4ReleaseEvidence { get; private set; }
    public XaiverDmuP4Evidence Evidence { get; private set; }

    public void Reset()
    {
        previousCasts.Clear();
        currentCasts.Clear();
        p4Instance = p5Instance = p2Instance = p1Instance = 0;
        p1Oid = 0;
        p1FinalMarker = p1Retreat = p2Selectable = false;
        p2Retreat = p3Selectable = false;
        p3Chaos = p3Exdeath = 0;
        chaosNativeDead = exdeathNativeDead = p3TerminalsConfirmed = p4Selectable = p4HistoryAmbiguous = false;
        p4OidPreviouslyTargetable.Clear();
        p5Targetable = returnQueenSpent = false;
        P5FirstTargetableAt = null;
        P4NativeDeathObservedAt = null;
        P4ReleaseEvidence = XaiverDmuP4ReleaseEvidence.None;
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
        ObserveP1ToP2(actors);
        if (!HoldingP1ToP2) ObserveP2ToP3(actors);
        ObserveP3ToP4(actors);
        currentCasts.Clear();
        ulong p4Marker = 0, availableP5 = 0;
        var p4CanStillBeHit = false;
        var p4NativeDead = false;
        var p4NativeAlive = false;
        var p4Present = false;
        var p4MarkerAmbiguous = false;
        var p5Ambiguous = false;
        var earlierUpsurge = false;
        var tsunami = false;
        var lightning = false;
        foreach (var actor in actors)
        {
            if (actor.Instance == 0) continue;
            if (p4Instance != 0 && actor.Instance == p4Instance && actor.Oid == P4Oid)
            {
                p4NativeDead |= actor.NativeDead;
                if (!actor.Defeated && !actor.NativeDead)
                {
                    p4Present = true;
                    p4NativeAlive = true;
                    p4CanStillBeHit |= actor.Targetable;
                }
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

        if (p5Instance == 0)
        {
            if (p4NativeAlive) P4NativeDeathObservedAt = null;
            else if (p4NativeDead) P4NativeDeathObservedAt ??= now;
        }

        // Like the reference's targetability condition, only positive targetability
        // of the live P5 actor can release. Merely losing P4, or a countdown, is not enough.
        if (p5Instance == 0 && p4Instance != 0 && !p4CanStillBeHit && availableP5 != 0 && !p5Ambiguous)
        {
            p5Instance = availableP5;
            P5FirstTargetableAt = now;
            // Distinguish direct IsDead from an event-ordered handoff with a
            // unique new target. Neither timeout nor silence proves destruction.
            P4ReleaseEvidence = P4NativeDeathObservedAt.HasValue
                ? XaiverDmuP4ReleaseEvidence.NativeP4DeathAndSelectableP5
                : Evidence is XaiverDmuP4Evidence.Hold or XaiverDmuP4Evidence.TerminalUpsurge
                    ? XaiverDmuP4ReleaseEvidence.OrderedP4AndSelectableP5
                    : XaiverDmuP4ReleaseEvidence.MappedP4AndSelectableP5;
            Evidence = XaiverDmuP4Evidence.P5;
        }
        p5Targetable = p5Instance != 0 && availableP5 == p5Instance && !p5Ambiguous;
    }

    private void ObserveP1ToP2(ReadOnlySpan<XaiverDmuActorSample> actors)
    {
        if (p2Selectable) return;
        ulong openingSource = 0, selectableP2 = 0;
        uint openingOid = 0;
        var openingAmbiguous = false;
        var p2Ambiguous = false;
        var sawFinalCast = false;
        var p1Visible = false;
        var p1NonSelectable = false;
        foreach (var actor in actors)
        {
            if (actor.Instance == 0 || actor.Defeated || actor.Hp == 0 || actor.Hp > actor.MaxHp) continue;
            if (actor.Oid == 0x4C32 && actor.Targetable && actor.Instance != p1Instance)
            {
                p2Ambiguous |= selectableP2 != 0 && selectableP2 != actor.Instance;
                selectableP2 = actor.Instance;
            }
            if (actor.Cast == 50179 && actor.Oid != 0 && actor.Targetable)
            {
                openingAmbiguous |= openingSource != 0 && openingSource != actor.Instance;
                openingSource = actor.Instance;
                openingOid = actor.Oid;
            }
            if (actor.Instance != p1Instance || actor.Oid != p1Oid) continue;
            p1Visible |= actor.Targetable;
            p1NonSelectable |= !actor.Targetable;
            sawFinalCast |= actor.Targetable && actor.Cast == 47801;
        }
        // Pinned timeline L35, 40/96 and 124: both casts explicitly belong to
        // DmuBossP1; the final cast attests context, not disappearance by clock.
        if (p1Retreat)
        {
            if (!p1Visible && selectableP2 != 0 && !p2Ambiguous) p2Selectable = true;
            return;
        }
        if (p1Instance == 0 && openingSource != 0 && !openingAmbiguous && p2Instance == 0)
        {
            p1Instance = openingSource;
            p1Oid = openingOid;
        }
        else if (sawFinalCast) p1FinalMarker = true;
        else if (p1FinalMarker && p1NonSelectable && !p1Visible) p1Retreat = true;
    }

    private void ObserveP2ToP3(ReadOnlySpan<XaiverDmuActorSample> actors)
    {
        if (p3Selectable) return;
        ulong visibleP2 = 0, visibleExdeath = 0;
        var p2Ambiguous = false;
        var p3Ambiguous = false;
        var livingP2Retreat = false;
        foreach (var actor in actors)
        {
            if (actor.Instance == 0 || actor.Defeated) continue;
            if (actor.Oid == 0x4C32 && actor.Hp > 0 && actor.MaxHp >= actor.Hp)
            {
                if (actor.Targetable)
                {
                    p2Ambiguous |= visibleP2 != 0 && visibleP2 != actor.Instance;
                    visibleP2 = actor.Instance;
                }
                else if (actor.Instance == p2Instance && actor.Hp < actor.MaxHp)
                    livingP2Retreat = true;
            }
            if (actor.Oid == 0x4C35 && actor.Targetable)
            {
                p3Ambiguous |= visibleExdeath != 0 && visibleExdeath != actor.Instance;
                visibleExdeath = actor.Instance;
            }
        }
        // MasterPlayer a2caabed BozjaEncounter.DMU.cs L147–154 separately
        // checks the living, damaged P2 actor. A missing sample is not a death/despawn event.
        if (p2Retreat)
        {
            // Timeline DMU.cs L297/300–306: Exdeath's positive targetable edge
            // is separate from advancing out of P2; don't release on the same sample.
            if (visibleP2 == 0 && visibleExdeath != 0 && !p3Ambiguous)
            {
                p3Selectable = true;
                p3Exdeath = visibleExdeath;
            }
            return;
        }
        if (p2Instance == 0 && visibleP2 != 0 && !p2Ambiguous) p2Instance = visibleP2;
        else if (p2Instance != 0 && livingP2Retreat && visibleP2 == 0) p2Retreat = true;
    }

    private void ObserveP3ToP4(ReadOnlySpan<XaiverDmuActorSample> actors)
    {
        if (!p3Selectable || p4Selectable) return;
        ulong visibleChaos = 0, p4Candidate = 0;
        var chaosAmbiguous = false;
        var p4Ambiguous = false;
        var p4HasOpeningCast = false;
        var seenAliveChaos = false;
        var seenDeadChaos = false;
        var seenAliveExdeath = false;
        var seenDeadExdeath = false;
        foreach (var a in actors)
        {
            if (a.Instance == 0) continue;
            var living = !a.Defeated && !a.NativeDead && a.Hp > 0 && a.Hp <= a.MaxHp;
            if (a.Oid == 0x4C34 && living)
            {
                chaosAmbiguous |= visibleChaos != 0 && visibleChaos != a.Instance;
                visibleChaos = a.Instance;
            }
            if (a.Instance == p3Chaos && a.Oid == 0x4C34)
            {
                seenAliveChaos |= living;
                seenDeadChaos |= a.NativeDead;
            }
            if (a.Instance == p3Exdeath && a.Oid == 0x4C35)
            {
                seenAliveExdeath |= living;
                seenDeadExdeath |= a.NativeDead;
            }
            if (a.Oid != P4Oid || !a.Targetable || !living) continue;
            p4Ambiguous |= p4Candidate != 0 && p4Candidate != a.Instance;
            p4Candidate = a.Instance;
            p4HasOpeningCast = a.Cast == P4OtherBosses;
            if (!p3TerminalsConfirmed)
            {
                if (p4OidPreviouslyTargetable.Count < 16) p4OidPreviouslyTargetable.Add(a.Instance);
                else if (!p4OidPreviouslyTargetable.Contains(a.Instance)) p4HistoryAmbiguous = true;
            }
        }
        if (p3Chaos == 0 && visibleChaos != 0 && !chaosAmbiguous) p3Chaos = visibleChaos;

        // Pinned PR DMU encounter L150–153 waits for both known P3 actors.
        // Native object-table absence is not a Destroyed event. Only explicit IsDead
        // samples may satisfy the corresponding positive terminal, and a living
        // sample from the same actor contradicts an earlier terminal observation.
        if (seenAliveChaos) chaosNativeDead = false;
        else if (seenDeadChaos) chaosNativeDead = true;
        if (seenAliveExdeath) exdeathNativeDead = false;
        else if (seenDeadExdeath) exdeathNativeDead = true;
        if (!p3TerminalsConfirmed)
        {
            p3TerminalsConfirmed = chaosNativeDead && exdeathNativeDead;
            return;
        }
        if (!chaosNativeDead || !exdeathNativeDead) return;
        // PR timeline L513–515: actual Kefka targetability is separate from P3
        // completion. A shared-ID actor already selectable in P3 must additionally
        // prove its P4 role with its own 49884; silence is not a phase marker.
        if (p4Candidate != 0 && !p4Ambiguous &&
            (p4HasOpeningCast || !p4HistoryAmbiguous && !p4OidPreviouslyTargetable.Contains(p4Candidate)))
            p4Selectable = true;
    }

    public void MarkObservationUnavailable() => p5Targetable = false;

    public static bool IsMachinistStart(uint job, uint row) => job == 31 && row is 2878 or 17209 or 16501 or 2864;

    public bool BlocksStart(uint job, uint row, ulong target) =>
        IsMachinistStart(job, row) &&
        (HoldingP1ToP2 || HoldingP2ToP3 || HoldingP3ToP4 || Evidence is XaiverDmuP4Evidence.Hold or XaiverDmuP4Evidence.TerminalUpsurge ||
            Evidence == XaiverDmuP4Evidence.P5 && (!p5Targetable || target != p5Instance));

    public bool CanAlignReturnQueen(ulong target, int battery, float observedRaidBuffSeconds) =>
        P5FirstTargetableAt.HasValue && p5Targetable && target == p5Instance &&
        !returnQueenSpent && battery == 100 && float.IsFinite(observedRaidBuffSeconds) && observedRaidBuffSeconds is >= 7 and <= 60;

    public void ObserveConfirmedQueenSpend(ulong target)
    {
        if (p5Targetable && target == p5Instance) returnQueenSpent = true;
    }
}
