namespace XaiverRotation.Engine;

public enum XaiverDmuOrderedObservation
{
    P4GrandCrossComponentEntered, GrandCrossFinished, NeoExdeathTruthGained,
    PartyBombGained, PartyBombLost, P4ComponentLeft
}

public enum XaiverDmuEvidenceProvenance { Unknown, ClientStatusSnapshot, BossModAdvisory, VerifiedNativeOrdered }

public readonly record struct XaiverDmuOrderedEvent(XaiverDmuOrderedObservation Kind, long Sequence, long Tick,
    uint Territory, ulong LocalPlayer, ulong Actor, uint Oid, uint Row, uint Param = 0,
    int PartySlot = -1, long StatusToken = 0, long Expiry = 0,
    XaiverDmuEvidenceProvenance Provenance = XaiverDmuEvidenceProvenance.Unknown);

/// <summary>
/// Normalizes an already source-verified ordered event stream. A native status poll
/// must not manufacture component entry, cast completion, gain or loss edges.
/// </summary>
public sealed class XaiverDmuOrderedBombObserver
{
    private readonly Dictionary<int, Bomb> bombs = new();
    private ulong owner, p4Boss, neoExdeath;
    private long previousSequence, previousTick, truthTick, resolved, lastGainTick = -1;
    private int set;
    private bool active, invalid, awaitingNextTruth = true;
    private bool? truth;

    private readonly record struct Bomb(ulong Player, long Token, long Sequence, long Expiry, bool Truth);

    public void Reset()
    {
        bombs.Clear();
        owner = p4Boss = neoExdeath = 0;
        previousSequence = previousTick = truthTick = resolved = 0;
        lastGainTick = -1;
        set = 0;
        active = invalid = false;
        awaitingNextTruth = true;
        truth = null;
    }

    public bool Observe(in XaiverDmuOrderedEvent e)
    {
        if (e.Provenance != XaiverDmuEvidenceProvenance.VerifiedNativeOrdered ||
            e.Territory != XaiverDmuMechanicPolicy.Territory || e.LocalPlayer == 0 ||
            e.Sequence <= previousSequence || e.Tick < previousTick ||
            owner != 0 && owner != e.LocalPlayer) return false;
        previousSequence = e.Sequence;
        previousTick = e.Tick;
        if (e.Kind == XaiverDmuOrderedObservation.P4GrandCrossComponentEntered)
        {
            if (active || owner != 0 || e.Actor == 0 || e.Oid != 0x482B || e.Row != 49884) return false;
            active = true;
            owner = e.LocalPlayer;
            p4Boss = e.Actor;
            return true;
        }
        if (!active || invalid) return false;

        switch (e.Kind)
        {
            case XaiverDmuOrderedObservation.GrandCrossFinished:
                // PR DMUEnums and P4 parity fixture attribute 47892 to Neo
                // Exdeath (0x4C36), not the Kefka 49884 phase marker.
                if (e.Row != 47892 || e.Oid != 0x4C36 || neoExdeath == 0 || e.Actor != neoExdeath) return false;
                if (truth is null || awaitingNextTruth || set >= 3) return RejectAmbiguous();
                ++set;
                // Close this cast, not the assignment record: gains may follow
                // completion and still belong to the last observed truth.
                awaitingNextTruth = set < 3;
                return true;
            case XaiverDmuOrderedObservation.NeoExdeathTruthGained:
                if (e.Oid != 0x4C36 || e.Row != 2056 || e.Param is not (0x461 or 0x462) ||
                    e.Actor == 0 || neoExdeath != 0 && e.Actor != neoExdeath) return false;
                if (!awaitingNextTruth || set >= 3 || e.Tick == lastGainTick) return RejectAmbiguous();
                neoExdeath = e.Actor;
                awaitingNextTruth = false;
                truth = e.Param == 0x462; // PR GrandCrossOrder; actual own gain must follow this set.
                truthTick = e.Tick;
                return true;
            case XaiverDmuOrderedObservation.PartyBombGained:
                if (e.Row != 5546 || e.PartySlot is < 0 or >= 8 || e.Actor == 0 || e.StatusToken <= 0 ||
                    e.Expiry <= e.Tick || e.Expiry - e.Tick > 120_000) return false;
                var bombHolder = e.Actor;
                if (truth is not bool actualTruth || e.Tick <= truthTick || bombs.ContainsKey(e.PartySlot) ||
                    bombs.Values.Any(b => b.Player == bombHolder))
                    return RejectAmbiguous();
                lastGainTick = e.Tick;
                bombs[e.PartySlot] = new(e.Actor, e.StatusToken, e.Sequence, e.Expiry, actualTruth);
                return true;
            case XaiverDmuOrderedObservation.PartyBombLost:
                if (e.Row != 5546 || !bombs.TryGetValue(e.PartySlot, out var lost) ||
                    lost.Player != e.Actor || lost.Token != e.StatusToken) return false;
                bombs.Remove(e.PartySlot);
                if (lost.Player == owner) resolved = lost.Sequence;
                return true;
            case XaiverDmuOrderedObservation.P4ComponentLeft:
                if (e.Actor != p4Boss) return false;
                active = false; // not equivalent to own verified resolution
                return true;
            default: return false;
        }
    }

    public bool EvidenceInvalid => invalid || owner != 0 && !active;

    public XaiverDmuBombReceipt Read(long now)
    {
        if (!active || invalid || now < previousTick) return default;
        // Don't expose a gain until the tick has closed; a following truth
        // in the same sampled frame would make its assignment ambiguous.
        if (now <= lastGainTick) return new(0, 0, null, 0, false, resolved);
        // The four earliest outstanding 5546 rows, including an expired row
        // lacking a verified loss; do not advance from local clock alone.
        var firstWave = bombs.Values.OrderBy(b => b.Expiry).Take(4).ToArray();
        if (firstWave.Length != 4 || bombs.Values.Count(b => b.Expiry == firstWave[^1].Expiry) >
            firstWave.Count(b => b.Expiry == firstWave[^1].Expiry))
            return new(0, 0, null, 0, false, resolved);
        foreach (var b in firstWave)
            if (b.Player == owner)
                return new(b.Sequence, 5546, b.Truth, (b.Expiry - now) / 1000f, true, resolved, true);
        return new(0, 0, null, 0, false, resolved);
    }

    private bool RejectAmbiguous()
    {
        invalid = true;
        return false;
    }
}
