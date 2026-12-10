namespace XaiverRotation.Engine;

public enum XaiverDmuTransitionStage { Idle, PhaseTwo, Intermission, PhaseThreeActive }

// Ordered offline observations only. No timer guessing or action execution.
public sealed class XaiverDmuTransitionReplay
{
    public const uint BossP2 = 0x4C32, Kefka = 0x4C30, Chaos = 0x4C34, Exdeath = 0x4C35;
    public const uint Forsaken = 47804, AeroAssault = 50167, Definition = 47842, DecisiveBattle = 49890,
        BowelsOfAgony = 47858, ThunderIII = 47890;

    private long? pull, closed;
    private long now, p2At;
    private ulong p2, transitionKefka, chaos, exdeath;
    private long? aeroAt, definitionAt;
    private readonly HashSet<(uint, long, ulong)> seen = [];

    public XaiverDmuTransitionStage Stage { get; private set; }
    public long? DepartureAnchor { get; private set; }
    public long? DualBossAnchor { get; private set; }

    public void Begin(long id)
    {
        if (pull == id || closed == id) return;
        Reset();
        pull = id;
    }

    public void Wipe(long id)
    {
        if (pull != id) return;
        closed = pull;
        pull = null;
        Reset();
    }

    private void Reset()
    {
        Stage = XaiverDmuTransitionStage.Idle;
        DepartureAnchor = DualBossAnchor = aeroAt = definitionAt = null;
        p2 = transitionKefka = chaos = exdeath = 0;
        now = p2At = 0;
        seen.Clear();
    }

    public void Actor(long id, long tick, uint oid, ulong instance, bool targetable, uint? hp = null, uint? maxHp = null)
    {
        if (!Advance(id, tick) || instance == 0) return;
        if (Stage == XaiverDmuTransitionStage.Idle && oid == BossP2 && targetable)
        {
            p2 = instance;
            p2At = tick;
            Stage = XaiverDmuTransitionStage.PhaseTwo;
        }
        else if (Stage == XaiverDmuTransitionStage.PhaseTwo && oid == BossP2 && instance == p2 && !targetable &&
            hp is uint current && maxHp is uint max && max > 0 && current < max)
        {
            DepartureAnchor = tick;
            Stage = XaiverDmuTransitionStage.Intermission;
        }
        else if (Stage is XaiverDmuTransitionStage.Intermission or XaiverDmuTransitionStage.PhaseThreeActive)
        {
            if (oid == Chaos && targetable && definitionAt.HasValue && chaos == 0) chaos = instance;
            if (Stage == XaiverDmuTransitionStage.Intermission && oid == Exdeath && targetable &&
                definitionAt is long definition && tick >= definition)
            {
                exdeath = instance;
                DualBossAnchor = tick;
                Stage = XaiverDmuTransitionStage.PhaseThreeActive;
            }
        }
    }

    public bool Cast(long id, long tick, long started, uint oid, ulong instance, uint action)
    {
        if (!Advance(id, tick) || instance == 0 || started < 0 || started > tick) return false;
        if (Stage == XaiverDmuTransitionStage.PhaseTwo)
            return oid == BossP2 && instance == p2 && started >= p2At && action == Forsaken && seen.Add((action, started, instance));
        if (Stage == XaiverDmuTransitionStage.Intermission && oid == Kefka &&
            DepartureAnchor is long departure && started >= departure)
        {
            if (action == AeroAssault && !aeroAt.HasValue)
            {
                transitionKefka = instance;
                aeroAt = started;
                return true;
            }
            if (action == Definition && instance == transitionKefka && aeroAt is long aero && started > aero && !definitionAt.HasValue)
            {
                definitionAt = started;
                return true;
            }
        }
        return Stage == XaiverDmuTransitionStage.PhaseThreeActive && DualBossAnchor is long anchor && started >= anchor &&
            (oid == Chaos && instance == chaos && action is (DecisiveBattle or BowelsOfAgony) ||
             oid == Exdeath && instance == exdeath && action == ThunderIII) && seen.Add((action, started, instance));
    }

    private bool Advance(long id, long tick)
    {
        if (pull != id || tick < now) return false;
        now = tick;
        return true;
    }
}
