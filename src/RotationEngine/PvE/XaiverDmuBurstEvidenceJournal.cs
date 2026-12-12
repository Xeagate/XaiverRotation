namespace XaiverRotation.Engine;

public enum XaiverDmuEvidenceOrigin { NativeSubmissionTrace, ObjectTable, NativeStatus, FFLogs }
public enum XaiverDmuEvidenceKind
{
    MedicineAccepted, WildfireAccepted, MedicatedApplied, MedicatedRemoved,
    WildfireApplied, WildfireRemoved, WildfireObserved, WildfireNoLongerObserved, WildfireDamage, P5Targetable, P5Untargetable
}

// Normalized evidence only. The source adapter must resolve spell/item rows, self
// identity and phase mapping before emitting these typed observations.
public readonly record struct XaiverDmuBurstEvidence(
    XaiverDmuEvidenceOrigin Origin, XaiverDmuEvidenceKind Kind, long Sequence, long ElapsedMs,
    uint Territory, ulong Source, ulong Target = 0, uint ActorOid = 0, uint StatusRow = 0);

/// <summary>Bounded pull-local evidence, not an actuator or a medicine receipt correlator.</summary>
public sealed class XaiverDmuBurstEvidenceJournal(ulong player, ulong p5Boss, uint verifiedMedicatedStatus = 0, int capacity = 96,
    IReadOnlyCollection<ulong>? verifiedPrecedingBosses = null)
{
    private ulong anchoredBoss = p5Boss;
    private readonly Queue<XaiverDmuBurstEvidence> entries = new();
    private readonly Dictionary<XaiverDmuEvidenceOrigin, long> latest = new();
    private readonly HashSet<ulong> precedingBosses = verifiedPrecedingBosses is null ? [] : new(verifiedPrecedingBosses);
    private readonly int limit = Math.Clamp(capacity, 1, 512);
    public int Evicted { get; private set; }
    public long? FirstObservedP5TargetableMs { get; private set; }
    public bool BindVerifiedP5Boss(ulong actor)
    {
        if (actor == 0 || anchoredBoss != 0 && anchoredBoss != actor) return false;
        anchoredBoss = actor;
        return true;
    }

    public IReadOnlyList<XaiverDmuBurstEvidence> Snapshot() => entries.ToArray();

    public bool TryRecord(in XaiverDmuBurstEvidence row)
    {
        if (player == 0 || row.Territory != XaiverDmuMachinistBurstGate.Territory ||
            row.Sequence <= 0 || row.ElapsedMs < 0 ||
            (latest.TryGetValue(row.Origin, out var last) && row.Sequence <= last) ||
            !MatchesEvidence(row))
            return false;

        latest[row.Origin] = row.Sequence;
        if (entries.Count == limit)
        {
            entries.Dequeue();
            if (Evicted < int.MaxValue) Evicted++;
        }
        entries.Enqueue(row);
        if (row.Kind == XaiverDmuEvidenceKind.P5Targetable)
            FirstObservedP5TargetableMs ??= row.ElapsedMs;
        return true;
    }

    private bool MatchesEvidence(in XaiverDmuBurstEvidence row)
    {
        var own = row.Source == player;
        var boss = anchoredBoss != 0 && row.Target == anchoredBoss;
        var wildfireBoss = boss || row.Target != 0 && precedingBosses.Contains(row.Target);
        var observedStatus = row.Origin is XaiverDmuEvidenceOrigin.NativeStatus or XaiverDmuEvidenceOrigin.FFLogs;
        return row.Kind switch
        {
            XaiverDmuEvidenceKind.MedicineAccepted or XaiverDmuEvidenceKind.WildfireAccepted =>
                own && row.Origin == XaiverDmuEvidenceOrigin.NativeSubmissionTrace,
            XaiverDmuEvidenceKind.MedicatedApplied or XaiverDmuEvidenceKind.MedicatedRemoved =>
                own && row.Target == player && observedStatus && verifiedMedicatedStatus != 0 && row.StatusRow == verifiedMedicatedStatus,
            XaiverDmuEvidenceKind.WildfireApplied or XaiverDmuEvidenceKind.WildfireRemoved =>
                own && wildfireBoss && row.Origin == XaiverDmuEvidenceOrigin.FFLogs && row.StatusRow == 861,
            XaiverDmuEvidenceKind.WildfireObserved or XaiverDmuEvidenceKind.WildfireNoLongerObserved =>
                own && wildfireBoss && row.Origin == XaiverDmuEvidenceOrigin.NativeStatus && row.StatusRow == 861,
            XaiverDmuEvidenceKind.WildfireDamage =>
                own && wildfireBoss && row.Origin == XaiverDmuEvidenceOrigin.FFLogs,
            XaiverDmuEvidenceKind.P5Targetable or XaiverDmuEvidenceKind.P5Untargetable =>
                boss && row.ActorOid == 0x4C37 && row.Origin == XaiverDmuEvidenceOrigin.ObjectTable,
            _ => false
        };
    }
}
