namespace XaiverRotation.Engine;

public enum XaiverDmuTransitionStage { Idle, PhaseTwo, Intermission, PhaseThreeActive, PhaseFourIntermission, PhaseFourActive, PhaseFiveIntermission, PhaseFiveActive }

// Ordered offline observations only. No timer guessing or action execution.
public sealed class XaiverDmuTransitionReplay
{
    public const uint BossP2 = 0x4C32, Kefka = 0x4C30, Chaos = 0x4C34, Exdeath = 0x4C35;
    public const uint KefkaP4 = 0x482B, KefkaSays = 49884, MysteryMagic = 47764;
    public const uint KefkaP5 = 0x4C37, UltimaRepeater = 47936, ChaoticFlood = 49471, Celestriad = 47938,
        StrayApocalypse = 47931, MaddeningOrchestra = 47952, ForsakenP5 = 47925, ForsakenEnrage = 47930;
    public const uint Forsaken = 47804, AeroAssault = 50167, Definition = 47842, DecisiveBattle = 49890,
        BowelsOfAgony = 47858, ThunderIII = 47890;

    private long? pull, closed;
    private long now, p2At;
    private ulong p2, transitionKefka, chaos, exdeath, kefkaP4, kefkaP5;
    private bool chaosRetired, exdeathRetired, p5OpenerSeen;
    private readonly HashSet<ulong> earlyAttackableP5 = [];
    private readonly HashSet<ulong> earlyAttackableKefka = [];
    private long? aeroAt, definitionAt;
    private readonly HashSet<(uint, long, ulong)> seen = [];

    public XaiverDmuTransitionStage Stage { get; private set; }
    public long? DepartureAnchor { get; private set; }
    public long? DualBossAnchor { get; private set; }

    public long? DualBossExitAnchor { get; private set; }
    public long? PhaseFourAnchor { get; private set; }

    public long? PhaseFourExitAnchor { get; private set; }
    public long? PhaseFiveAnchor { get; private set; }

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
        p2 = transitionKefka = chaos = exdeath = kefkaP4 = kefkaP5 = 0;
        chaosRetired = exdeathRetired = p5OpenerSeen = false;
        PhaseFourExitAnchor = PhaseFiveAnchor = null;
        earlyAttackableP5.Clear();
        DualBossExitAnchor = PhaseFourAnchor = null;
        earlyAttackableKefka.Clear();
        now = p2At = 0;
        seen.Clear();
    }

    public void Actor(long id, long tick, uint oid, ulong instance, bool targetable, uint? hp = null, uint? maxHp = null, bool destroyed = false)
    {
        if (!Advance(id, tick) || instance == 0) return;
        if (oid == KefkaP5 && targetable && !destroyed &&
            Stage is not (XaiverDmuTransitionStage.PhaseFiveIntermission or XaiverDmuTransitionStage.PhaseFiveActive))
            earlyAttackableP5.Add(instance);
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
            if (oid == KefkaP4 && targetable && !destroyed) earlyAttackableKefka.Add(instance);
            if (oid == Chaos && targetable && !destroyed && definitionAt.HasValue && chaos == 0) chaos = instance;
            if (Stage == XaiverDmuTransitionStage.Intermission && oid == Exdeath && targetable && !destroyed &&
                definitionAt is long definition && tick >= definition)
            {
                exdeath = instance;
                DualBossAnchor = tick;
                Stage = XaiverDmuTransitionStage.PhaseThreeActive;
            }
            // A missing actor or a temporarily untargetable actor does not prove defeat.
            if (Stage == XaiverDmuTransitionStage.PhaseThreeActive && (destroyed || hp == 0))
            {
                if (oid == Chaos && instance == chaos) chaosRetired = true;
                if (oid == Exdeath && instance == exdeath) exdeathRetired = true;
                if (chaosRetired && exdeathRetired)
                {
                    DualBossExitAnchor = tick;
                    Stage = XaiverDmuTransitionStage.PhaseFourIntermission;
                }
            }
        }
        else if (Stage == XaiverDmuTransitionStage.PhaseFourIntermission && oid == KefkaP4 &&
            DualBossExitAnchor is long exit && tick > exit)
        {
            if (!targetable || destroyed)
                earlyAttackableKefka.Remove(instance);
            else if (!earlyAttackableKefka.Contains(instance) && hp is > 0)
            {
                kefkaP4 = instance;
                PhaseFourAnchor = tick;
                Stage = XaiverDmuTransitionStage.PhaseFourActive;
            }
        }
        else if (Stage == XaiverDmuTransitionStage.PhaseFourActive && oid == KefkaP4 && instance == kefkaP4 &&
            (destroyed || hp == 0))
        {
            PhaseFourExitAnchor = tick;
            Stage = XaiverDmuTransitionStage.PhaseFiveIntermission;
        }
        else if (Stage == XaiverDmuTransitionStage.PhaseFiveIntermission && oid == KefkaP5 &&
            PhaseFourExitAnchor is long p4End && tick > p4End)
        {
            if (!targetable || destroyed)
                earlyAttackableP5.Remove(instance);
            else if (!earlyAttackableP5.Contains(instance) && hp is > 0)
            {
                kefkaP5 = instance;
                PhaseFiveAnchor = tick;
                Stage = XaiverDmuTransitionStage.PhaseFiveActive;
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
        if (Stage == XaiverDmuTransitionStage.PhaseFourActive)
            return oid == KefkaP4 && instance == kefkaP4 && PhaseFourAnchor is long p4 && started >= p4 &&
                action is (KefkaSays or MysteryMagic) && seen.Add((action, started, instance));
        if (Stage == XaiverDmuTransitionStage.PhaseFiveActive)
        {
            if (oid != KefkaP5 || instance != kefkaP5 || PhaseFiveAnchor is not long p5 || started < p5 ||
                (!p5OpenerSeen && action != UltimaRepeater) ||
                action is not (UltimaRepeater or ChaoticFlood or Celestriad or StrayApocalypse or MaddeningOrchestra or ForsakenP5 or ForsakenEnrage) ||
                !seen.Add((action, started, instance))) return false;
            if (action == UltimaRepeater) p5OpenerSeen = true;
            return true;
        }
        return Stage == XaiverDmuTransitionStage.PhaseThreeActive && DualBossAnchor is long anchor && started >= anchor &&
            (oid == Chaos && instance == chaos && !chaosRetired && action is (DecisiveBattle or BowelsOfAgony) ||
             oid == Exdeath && instance == exdeath && !exdeathRetired && action == ThunderIII) && seen.Add((action, started, instance));
    }

    private bool Advance(long id, long tick)
    {
        if (pull != id || tick < now) return false;
        now = tick;
        return true;
    }
}
