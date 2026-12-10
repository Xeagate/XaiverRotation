namespace XaiverRotation.Engine;

// Pure read-only stage anchors and selected cues for UCoB. A caller must provide an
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
    public const uint GrandOctet = 9959;
    public const uint Plummet = 9896;
    public const uint BahamutsClaw = 9909;
    public const uint PhoenixOid = 0x1FE9;
    public const uint DownForTheCount = 783;
    public const uint Teraflare = 9961;
    public const uint FlamesOfRebirth = 9970;
    public const uint AkhMorn = 9962;
    public const uint MornAfah = 9964;
    public const uint Exaflare = 9967;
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
    private long? closedPull;
    private bool octetStarted;
    private bool bahamutAwayAfterOctet;
    private bool twinDefeated;
    private bool naelDefeated;
    private long? downForTheCountAt;
    private long? teraflareAt;
    private long? rebirthAt;

    public int Phase => pull == null ? 0 : PhaseFiveAnchor.HasValue ? 5 :
        PhaseFourAnchor.HasValue ? 4 : bahamut != 0 ? 3 : nael != 0 ? 2 : 1;
    public long? PhaseTwoAnchor { get; private set; }

    public long? PhaseThreeTransitionAnchor { get; private set; }
    public long? PhaseThreeAnchor { get; private set; }

    public long? PhaseFourAnchor { get; private set; }
    public long? GoldenTransitionAnchor { get; private set; }
    public long? PhaseFiveAnchor { get; private set; }

    public void Begin(long pullId)
    {
        if (pull == pullId || closedPull == pullId) return;
        pull = pullId;
        ResetObservation();
    }

    public void Stop(long pullId)
    {
        if (pull != pullId) return;
        closedPull = pull;
        pull = null;
        ResetObservation();
    }

    private void ResetObservation()
    {
        last = 0;
        twin = nael = bahamut = 0;
        twinAway = false;
        naelRetiredAt = null;
        PhaseTwoAnchor = PhaseThreeTransitionAnchor = PhaseThreeAnchor = null;
        PhaseFourAnchor = GoldenTransitionAnchor = PhaseFiveAnchor = null;
        octetStarted = bahamutAwayAfterOctet = twinDefeated = naelDefeated = false;
        downForTheCountAt = teraflareAt = rebirthAt = null;
        consumed.Clear();
    }

    public void ObserveActor(long pullId, long tick, uint oid, ulong instance, bool targetable, uint? currentHp = null)
    {
        if (!ObserveTick(pullId, tick) || instance == 0) return;
        if (Phase == 3)
        {
            if (oid == BahamutPrimeOid && instance == bahamut && octetStarted)
                bahamutAwayAfterOctet = !targetable;
            // The pinned BMR timeline waits for Twintania, not a second adds event.
            if (octetStarted && bahamutAwayAfterOctet && oid == TwintaniaOid && instance == twin && targetable)
            {
                PhaseFourAnchor = tick;
                consumed.Clear();
            }
            return;
        }
        if (Phase == 4)
        {
            if (GoldenTransitionAnchor == null && !targetable && currentHp == 0)
            {
                if (oid == TwintaniaOid && instance == twin) twinDefeated = true;
                if (oid == NaelOid && instance == nael) naelDefeated = true;
                if (twinDefeated && naelDefeated) GoldenTransitionAnchor = tick;
            }
            if (oid == BahamutPrimeOid && instance == bahamut && targetable && rebirthAt is long rebirth && tick >= rebirth)
            {
                PhaseFiveAnchor = tick;
                consumed.Clear();
            }
            return;
        }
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

    public bool ObserveStatus(long pullId, long received, long occurred, bool partyMember, uint status)
    {
        if (!ObserveTick(pullId, received) || Phase != 4 || !partyMember || status != DownForTheCount ||
            GoldenTransitionAnchor is not long transition || occurred < transition || occurred > received ||
            downForTheCountAt.HasValue) return false;
        downForTheCountAt = occurred;
        return true;
    }

    // These transition skills have no CastStart. Preserve their observed order
    // and do not confuse the scripted transition with a wipe or the active boss.
    public bool ObserveEffect(long pullId, long received, long occurred, uint sourceOid, uint action, ulong source = 0)
    {
        if (!ObserveTick(pullId, received) || occurred < 0 || occurred > received) return false;
        if (Phase == 4)
        {
            if (GoldenTransitionAnchor.HasValue)
            {
                if (action == Teraflare && sourceOid == BahamutPrimeOid && source == bahamut &&
                    downForTheCountAt is long down && occurred >= down && !teraflareAt.HasValue)
                {
                    teraflareAt = occurred;
                    return true;
                }
                if (action == FlamesOfRebirth && sourceOid == PhoenixOid && source != 0 &&
                    teraflareAt is long flare && occurred >= flare && !rebirthAt.HasValue)
                {
                    rebirthAt = occurred;
                    return true;
                }
                return false;
            }
            if (PhaseFourAnchor is not long adds || occurred < adds) return false;
            bool addsEffect = action == Plummet && sourceOid == TwintaniaOid && source == twin && !twinDefeated ||
                action == BahamutsClaw && sourceOid == NaelOid && source == nael && !naelDefeated;
            return addsEffect && consumed.Add((action, occurred));
        }
        if (Phase != 2 || naelRetiredAt is not long retiredAt ||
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
            3 => PhaseThreeAnchor is long bahaAnchor && start >= bahaAnchor && source == bahamut && action is (Flatten or QuickmarchTrio or GrandOctet),
            4 => GoldenTransitionAnchor == null && PhaseFourAnchor is long addsAnchor && start >= addsAnchor &&
                (source == twin && !twinDefeated && action == DeathSentence ||
                 source == nael && !naelDefeated && action == Ravensbeak),
            5 => PhaseFiveAnchor is long goldenAnchor && start >= goldenAnchor && source == bahamut &&
                action is (AkhMorn or MornAfah or Exaflare),
            _ => false,
        };
        if (!matches || !consumed.Add((action, start))) return false;
        if (Phase == 3 && action == GrandOctet) octetStarted = true;
        return true;
    }

    private bool ObserveTick(long pullId, long tick)
    {
        if (pull != pullId || tick < last) return false;
        last = tick;
        return true;
    }
}
