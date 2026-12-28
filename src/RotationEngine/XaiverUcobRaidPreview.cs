namespace XaiverRotation.Engine;

/// <summary>Observed game objects only. An absent actor is not proof of death or of targetability.</summary>
public readonly record struct XaiverUcobActor(ulong Instance, uint Oid, bool Targetable, bool Dead, uint Cast, long CastOnset, bool SuppressHint = false, ulong NativeCastTarget = 0, long NativeCastLength = 0, bool NativeActionCast = false, XaiverNativeDamageObservation DamageObservation = XaiverNativeDamageObservation.Unknown);
public readonly record struct XaiverUcobSignal(string Label, uint Action = 0, XaiverUcobActor? Source = null);

/// <summary>Read-only UCoB live preview. OID and cast identities are pinned to BMR 30dea8fa.
/// No nominal editor time, phase estimate, or effect-only row can emit a live cue.</summary>
public sealed class XaiverUcobRaidPreview
{
    public const uint Territory = 733;
    public const string Kind = "ucob-observed-raid-v1";
    public const uint Twintania = 0x1FDF, Nael = 0x1FE1, Bahamut = 0x1FE8;
    private const uint GrandOctet = 9959;
    private readonly XaiverUcobP3Downtime downtime = new();
    private readonly XaiverUcobObservedOutputWindow outputWindow = new();
    public XaiverUcobObservedOutputWindow.Snapshot ReadOutputWindow(long elapsed)=>outputWindow.Read(elapsed);
    // Only a continuously observed native trio on the same bound Bahamut can
    // preserve an ordinal through a legitimate no-target interval.
    public bool P3VerifiedDowntime => Phase == 3 && downtime.Verified;
    private readonly Dictionary<(ulong, uint), long> seenCasts = new();
    private ulong twinOpening, naelOpening, bahamut, twinAdd, naelAdd;
    private bool grandOctet, twinDead, naelDead, transitionSeen;
    private long transitionObservedAt = -1;
    private long lastTime = -1;
    // Independent, stricter observation for ordinary rotation continuity.
    // It cannot alter the existing preview phase, hints or mitigation.
    private bool rotationGrandOctet, rotationP4Valid, rotationAddsDead, rotationGolden;
    private long rotationP4Sample=-1,rotationGrandOctetEnd=-1;
    internal XaiverUcobRotationTransition? ReadRotationTransition(long elapsed)
        => rotationP4Valid && Phase is 4 or 5 && rotationP4Sample>=0 &&
            elapsed>=rotationP4Sample && elapsed-rotationP4Sample<=500
            ? new(twinAdd,naelAdd,bahamut,Phase,rotationAddsDead,rotationGolden,rotationP4Sample) : null;
    public int Phase { get; private set; }
    public bool MayObserveIntermission => Phase == 4;

    public static bool ObservesActor(uint oid) => oid is Twintania or Nael or Bahamut;

    public void Reset()
    {
        Phase = 0;
        twinOpening = naelOpening = bahamut = twinAdd = naelAdd = 0;
        grandOctet = twinDead = naelDead = transitionSeen = false;
        transitionObservedAt = lastTime = -1;
        rotationGrandOctet=rotationP4Valid=rotationAddsDead=rotationGolden=false;rotationP4Sample=rotationGrandOctetEnd=-1;
        seenCasts.Clear();
        downtime.Reset();
        outputWindow.Reset();
    }

    public IReadOnlyList<XaiverUcobSignal> Observe(long elapsed, IReadOnlyList<XaiverUcobActor> actors, bool downForCount,
        bool cutscene, bool suppressCues)
    {
        if (elapsed < 0 || elapsed < lastTime)
        {
            outputWindow.RejectOutOfOrder();
            rotationP4Valid=rotationGrandOctet=false;rotationGrandOctetEnd=-1;
            return []; // existing native phase and occurrence paths unchanged
        }
        lastTime = elapsed;
        var previousPhase = Phase;
        var signals = new List<XaiverUcobSignal>();
        void Hint(string label, uint action = 0, XaiverUcobActor? source = null)
        {
            if (!suppressCues && !cutscene) signals.Add(new(label, action, source));
        }
        XaiverUcobActor? Unique(uint oid)
        {
            XaiverUcobActor? one = null;
            foreach (var actor in actors)
            {
                if (actor.Oid != oid || actor.Instance == 0) continue;
                if (one is not null) return null;
                one = actor;
            }
            return one;
        }
        var twin = Unique(Twintania);
        var nael = Unique(Nael);
        var baha = Unique(Bahamut);
        if (Phase == 0 && twin is { Targetable: true, Dead: false } startTwin)
        {
            twinOpening = startTwin.Instance;
            Phase = 1;
            Hint("P1 雙塔尼亞｜已觀察到可選取");
        }
        if (Phase == 1 && nael is { Targetable: true, Dead: false } startNael && !IsLive(twin))
        {
            naelOpening = startNael.Instance;
            Phase = 2;
            Hint("P2 奈爾｜已觀察到可選取");
        }
        if (Phase == 2 && baha is { Targetable: true, Dead: false } prime && !IsLive(nael))
        {
            bahamut = prime.Instance;
            Phase = 3;
            Hint("P3 巴哈姆特｜已觀察到可選取");
        }
        if (Phase == 3 && grandOctet && twin is { Targetable: true, Dead: false } t &&
            nael is { Targetable: true, Dead: false } n)
        {
            twinAdd = t.Instance;
            naelAdd = n.Instance;
            Phase = 4;
            Hint("P4 雙子階段｜雙塔尼亞、奈爾皆可選取");
        }
        if (Phase == 4)
        {
            if (twin is { Dead: true } td && td.Instance == twinAdd) twinDead = true;
            if (nael is { Dead: true } nd && nd.Instance == naelAdd) naelDead = true;
            if (!transitionSeen && ((twinDead && naelDead) || downForCount))
            {
                transitionSeen = true;
                transitionObservedAt = elapsed;
                Hint("P4 → P5 過場已觀察到；不代表巴哈姆特已可打");
            }
        }

        // Exact native source: UCOBStates.cs (3d0f3531) Phase34 both
        // adds dead, then first Golden Morn Afah. Missing actors before death
        // and ambiguous/replaced actors never establish this new proof.
        if(Phase==4)
        {
            if(previousPhase!=4) rotationP4Valid=rotationGrandOctet&&rotationGrandOctetEnd>=0&&elapsed>=rotationGrandOctetEnd-150;
            if(actors.Count(a=>a.Oid==Twintania&&a.Instance!=0)>1 ||
                actors.Count(a=>a.Oid==Nael&&a.Instance!=0)>1 ||
                actors.Count(a=>a.Oid==Bahamut&&a.Instance!=0)>1 ||
                twin is {} t4 && t4.Instance!=twinAdd ||
                nael is {} n4 && n4.Instance!=naelAdd ||
                baha is {} b4 && b4.Instance!=bahamut ||
                rotationP4Sample>=0 && elapsed-rotationP4Sample>500)
                rotationP4Valid=false;
            // This strict witness requires both bound corpses in the SAME
            // sample; Down for the Count alone is not an offensive permission.
            if(rotationP4Valid && twin is {Dead:true} td4 && td4.Instance==twinAdd &&
                nael is {Dead:true} nd4 && nd4.Instance==naelAdd)
                rotationAddsDead=true;
            if(!rotationAddsDead && (twin is null || nael is null) ||
                rotationAddsDead && (twin is {Dead:false} || nael is {Dead:false}))
                rotationP4Valid=false;
            rotationP4Sample=elapsed;
        }

        if (Phase == 3) downtime.Observe(elapsed, bahamut, baha, cutscene);
        else downtime.Reset();

        foreach (var actor in actors)
        {
            // A recast found after flicker may have a slightly different estimated onset.
            if (actor.Instance == 0 || actor.Dead || !ObservesActor(actor.Oid) || actor.Cast == 0 ||
                actor.CastOnset < 0 || elapsed - actor.CastOnset is < 0 or > 900)
                continue;
            var stamp = (actor.Instance, actor.Cast);
            if (seenCasts.TryGetValue(stamp, out var prior) && actor.CastOnset <= prior + 300) continue;
            seenCasts[stamp] = actor.CastOnset;

            if (Phase == 3 && actor.Oid == Bahamut && actor.Instance == bahamut && actor.Cast == GrandOctet)
            {
                grandOctet = true;
                if(baha is {} nativeBaha && nativeBaha.Instance==actor.Instance && actor.Targetable &&
                    actor.NativeActionCast&&actor.NativeCastLength is >=3850 and <=4150)
                { rotationGrandOctet=true;rotationGrandOctetEnd=actor.CastOnset+actor.NativeCastLength; }
            }
            // Golden-exclusive cast confirms the live phase but is not proof of the
            // prior Teraflare/Phoenix effect packets, which this observer does not read.
            if (Phase == 4 && transitionSeen && actor.CastOnset >= transitionObservedAt && !cutscene &&
                actor.Oid == Bahamut && actor.Instance == bahamut && actor.Targetable && IsGolden(actor.Cast))
            {
                Phase = 5;
                if (!actor.SuppressHint) Hint("P5 黃金巴哈姆特｜已觀察到可選取與本階段讀條");
            }
            var label = CastLabel(Phase, actor.Oid, actor.Cast);
            if (label is null || actor.Oid == Bahamut && actor.Instance != bahamut ||
                Phase == 1 && actor.Oid == Twintania && actor.Instance != twinOpening ||
                Phase == 2 && actor.Oid == Nael && actor.Instance != naelOpening ||
                Phase == 4 && actor.Oid == Twintania && actor.Instance != twinAdd ||
                Phase == 4 && actor.Oid == Nael && actor.Instance != naelAdd)
                continue;
            if (!actor.SuppressHint) Hint(label + "｜讀條開始", actor.Cast, actor);
        }

        if(Phase==5)
        {
            if(previousPhase==4)
                rotationGolden=rotationP4Valid&&rotationAddsDead&&!cutscene &&
                    baha is {Targetable:true,Dead:false,NativeActionCast:true,Cast:9964,NativeCastLength:>=5850 and <=6150} gold &&
                    gold.Instance==bahamut&&gold.CastOnset>=transitionObservedAt&&elapsed-gold.CastOnset is >=0 and <=900;
            if(!rotationGolden || cutscene || baha is not {Targetable:true,Dead:false} currentGold ||
                currentGold.Instance!=bahamut || elapsed-rotationP4Sample>500)
                rotationP4Valid=false;
            rotationP4Sample=elapsed;
        }

        // Keep interval display strictly independent of the raid observer's
        // existing hint, phase and executable-event decisions.
        outputWindow.Observe(elapsed,Phase,previousPhase,bahamut,baha,
            downtime.NativeEvidence,cutscene||suppressCues);
        return signals;
    }

    internal bool MatchesTankbusterCaster(uint oid, ulong actor, uint cast) => actor != 0 && ((Phase, oid, cast) switch
    {
        (1, Twintania, 9897) => actor == twinOpening,
        (2, Nael, 9910) => actor == naelOpening,
        (3, Bahamut, 9941) => actor == bahamut,
        (4, Twintania, 9897) => actor == twinAdd,
        (4, Nael, 9910) => actor == naelAdd,
        _ => false,
    });

    public bool MatchesMitigationCaster(uint oid, ulong actor, uint cast) =>
        MatchesTankbusterCaster(oid, actor, cast) || actor != 0 && oid == Bahamut && actor == bahamut &&
        (Phase == 3 && cast == 9942 || Phase == 5 && cast is 9962 or 9964);

    private static bool IsLive(XaiverUcobActor? actor) => actor is { Targetable: true, Dead: false };
    internal ulong GoldenBossInstance => Phase == 5 ? bahamut : 0;
    internal static bool IsGolden(uint action) => action is 9962 or 9964 or 9965 or 9967;

    private static string? CastLabel(int phase, uint oid, uint id) => (phase, oid, id) switch
    {
        (1 or 4, Twintania, 9897) => "死刑",
        (1 or 4, Twintania, 9898) => "旋風",
        (1 or 4, Twintania, 9902) => "魔力煉成",
        (4, Twintania, 9907) => "雙塔尼亞之怒",
        (2 or 4, Nael, 9910) => "凶鳥尖喙",
        (2, Nael, 9922) => "龍神的加護",
        (4, Nael, 9914) => "百萬火光",
        (4, Nael, 9924) => "奈爾之怒",
        (3, Bahamut, 9941) => "夷為平地",
        (3, Bahamut, 9942) => "十億火光",
        (3, Bahamut, 9954) => "進軍的三重奏",
        (3, Bahamut, 9955) => "黑炎的三重奏",
        (3, Bahamut, 9956) => "災厄的三重奏",
        (3, Bahamut, 9957) => "天地的三重奏",
        (3, Bahamut, 9958) => "連擊的三重奏",
        (3, Bahamut, 9959) => "群龍的八重奏",
        (5, Bahamut, 9962) => "死亡輪迴",
        (5, Bahamut, 9964) => "Morn Afah｜分攤傷害",
        (5, Bahamut, 9965) => "狂暴",
        (5, Bahamut, 9967) => "Exaflare｜地火預兆",
        _ => null,
    };
}

/// <summary>Verified source: UCOBStates.cs 3d0f3531, P3Quickmarch through
/// P3GrandOctet each cast for 4s, then the same Bahamut becomes untargetable.
/// The targetability interval is observed, not extrapolated from a nominal time.
/// A gap, unknown/missing actor, aborted cast or changed instance never proves it.</summary>
internal sealed class XaiverUcobP3Downtime
{
    private long sampledAt = -1, onset = -1, end = -1;
    private ulong actor;
    private uint cast;
    private bool hidden;
    private bool nativeProof;
    internal XaiverUcobTrioEvidence? NativeEvidence => Verified&&nativeProof
        ? new(actor,cast,onset,end):null;
    public bool Verified { get; private set; }
    public void Reset() { sampledAt = onset = end = -1; actor = 0; cast = 0; hidden = Verified = nativeProof = false; }
    private void ClearTrio() { onset = end = -1; actor = 0; cast = 0; hidden = Verified = nativeProof = false; }
    public void Observe(long now, ulong bound, XaiverUcobActor? sample, bool cutscene)
    {
        if (cutscene || now < 0 || sampledAt >= 0 && (now < sampledAt || now - sampledAt > 500) ||
            sample is not { Dead: false } a || bound == 0 || a.Instance != bound)
        { Reset(); sampledAt = now; return; }
        sampledAt = now;
        Verified = false;
        if (hidden)
        {
            if (a.Instance == actor && !a.Targetable && a.Cast == 0) { Verified = true; return; }
            ClearTrio(); // actual return ends the allowance; no carryover.
        }
        if(onset>=0&&a.Cast==cast&&!a.NativeActionCast)nativeProof=false;
        if (onset >= 0 && now < end - 150 &&
            (a.Instance != actor || a.Cast != cast || !a.Targetable || !XaiverUcobDrkMitigation.Within(a.CastOnset, onset)))
        { ClearTrio(); return; } // observed cast aborted/changed; do not reopen on that sample.
        if (onset >= 0 && now >= end - 150)
        {
            if (a.Instance == actor && !a.Targetable && a.Cast == 0 && now <= end + 5000)
            { hidden = Verified = true; return; }
            if (now > end + 5000 || a.Cast != 0 && a.Cast != cast) ClearTrio();
        }
        if (a.Targetable && a.Cast is >= 9954 and <= 9959 && a.CastOnset >= 0 &&
            now - a.CastOnset is >= 0 and <= 900 && XaiverUcobDrkMitigation.Within(a.NativeCastLength, 4000) &&
            (onset < 0 || a.Cast != cast || !XaiverUcobDrkMitigation.Within(a.CastOnset, onset)))
        { actor = a.Instance; cast = a.Cast; onset = a.CastOnset; end = onset + a.NativeCastLength; nativeProof=a.NativeActionCast; }
    }
}
