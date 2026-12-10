namespace XaiverRotation.Engine;

// Pure read-only state for the opening of UCoB. A caller must provide an
// observed start-of-pull boundary and stable entity instance IDs, not infer
// a new pull from a missing actor, time estimate, or single-player death.
public sealed class XaiverUcobOpening
{
    public const uint TwintaniaOid = 0x1FDF;
    public const uint NaelOid = 0x1FE1;
    public const uint BahamutPrimeOid = 0x1FE8;
    public const uint TransitionHelperOid = 0x18D6;
    public const uint SeventhUmbralEra = 9937;
    public const uint Flatten = 9941;
    public const uint QuickmarchTrio = 9954;
    public const uint DeathSentence = 9897;
    public const uint Ravensbeak = 9910;

    private readonly HashSet<(uint Action, long Start)> consumed = [];
    private long? pull;
    private long last;
    private ulong twin;
    private ulong nael;
    private bool twinAway;
    private long? naelRetiredAt;
    private ulong bahamut;

    public int Phase => pull == null ? 0 : bahamut != 0 ? 3 : nael != 0 ? 2 : 1;
    public long? PhaseTwoAnchor { get; private set; }

    public long? PhaseThreeTransitionAnchor { get; private set; }
    public long? PhaseThreeAnchor { get; private set; }

    public void Begin(long pullId)
    {
        if (pull == pullId) return;
        pull = pullId;
        last = 0;
        twin = nael = bahamut = 0;
        twinAway = false;
        naelRetiredAt = null;
        PhaseTwoAnchor = PhaseThreeTransitionAnchor = PhaseThreeAnchor = null;
        consumed.Clear();
    }

    public void ObserveActor(long pullId, long tick, uint oid, ulong instance, bool targetable, uint? currentHp = null)
    {
        if (!ObserveTick(pullId, tick) || instance == 0) return;
        if (Phase == 2)
        {
            if (instance == nael && oid == NaelOid && PhaseThreeTransitionAnchor == null)
                naelRetiredAt = !targetable && currentHp is <= 1 ? naelRetiredAt ?? tick : null;
            if (oid == BahamutPrimeOid && targetable && PhaseThreeTransitionAnchor is long transition && tick >= transition)
            {
                bahamut = instance;
                PhaseThreeAnchor = tick;
                consumed.Clear();
            }
            return;
        }
        if (Phase != 1) return;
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

    // This is an observed action effect, not a cast start.
    public bool ObserveEffect(long pullId, long received, long occurred, uint sourceOid, uint action)
    {
        if (!ObserveTick(pullId, received) || Phase != 2 || naelRetiredAt is not long retiredAt ||
            PhaseThreeTransitionAnchor != null || PhaseTwoAnchor is not long anchor ||
            occurred < anchor || occurred < retiredAt || occurred > received ||
            sourceOid != TransitionHelperOid || action != SeventhUmbralEra) return false;
        PhaseThreeTransitionAnchor = occurred;
        return true;
    }

    public bool ObserveCast(long pullId, long received, long start, ulong source, uint action)
    {
        if (!ObserveTick(pullId, received) || source == 0 || start < 0 || start > received) return false;
        bool matches = Phase switch
        {
            1 => !twinAway && source == twin && action == DeathSentence,
            2 => naelRetiredAt == null && PhaseTwoAnchor is long naelAnchor && start >= naelAnchor && source == nael && action == Ravensbeak,
            3 => PhaseThreeAnchor is long bahaAnchor && start >= bahaAnchor && source == bahamut && action is Flatten or QuickmarchTrio,
            _ => false,
        };
        return matches && consumed.Add((action, start));
    }

    private bool ObserveTick(long pullId, long tick)
    {
        if (pull != pullId || tick < last) return false;
        last = tick;
        return true;
    }
}
