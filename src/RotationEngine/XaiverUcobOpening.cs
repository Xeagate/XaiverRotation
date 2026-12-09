namespace XaiverRotation.Engine;

// Pure read-only state for the opening of UCoB. A caller must provide an
// observed start-of-pull boundary and stable entity instance IDs, not infer
// a new pull from a missing actor, time estimate, or single-player death.
public sealed class XaiverUcobOpening
{
    public const uint TwintaniaOid = 0x1FDF;
    public const uint NaelOid = 0x1FE1;
    public const uint DeathSentence = 9897;
    public const uint Ravensbeak = 9910;

    private readonly HashSet<(uint Action, long Start)> consumed = [];
    private long? pull;
    private long last;
    private ulong twin;
    private ulong nael;
    private bool twinAway;

    public int Phase => pull == null ? 0 : nael == 0 ? 1 : 2;
    public long? PhaseTwoAnchor { get; private set; }

    public void Begin(long pullId)
    {
        if (pull == pullId) return;
        pull = pullId;
        last = 0;
        twin = nael = 0;
        twinAway = false;
        PhaseTwoAnchor = null;
        consumed.Clear();
    }

    public void ObserveActor(long pullId, long tick, uint oid, ulong instance, bool targetable)
    {
        if (!ObserveTick(pullId, tick) || instance == 0 || Phase != 1) return;
        if (oid == TwintaniaOid)
        {
            if (twin == 0 && targetable) twin = instance;
            if (instance == twin) twinAway = !targetable;
        }
        else if (oid == NaelOid && targetable && twin != 0 && twinAway)
        {
            nael = instance;
            PhaseTwoAnchor = tick;
            consumed.Clear();
        }
    }

    public bool ObserveCast(long pullId, long received, long start, ulong source, uint action)
    {
        if (!ObserveTick(pullId, received) || source == 0 || start < 0 || start > received) return false;
        bool matches = Phase == 1
            ? !twinAway && source == twin && action == DeathSentence
            : PhaseTwoAnchor is long anchor && start >= anchor && source == nael && action == Ravensbeak;
        return matches && consumed.Add((action, start));
    }

    private bool ObserveTick(long pullId, long tick)
    {
        if (pull != pullId || tick < last) return false;
        last = tick;
        return true;
    }
}
