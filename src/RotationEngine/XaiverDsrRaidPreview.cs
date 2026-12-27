namespace XaiverRotation.Engine;

public readonly record struct XaiverDsrActor(ulong Id, uint Oid, bool Dead, uint Cast, long CastOnset,
    bool SuppressHint = false, bool Targetable = false, bool NativeSnapshot = false, uint Hp=0,uint MaxHp=0,bool IsCasting=false,bool NativeCombat=false, long NativeCastLength=0,ulong NativeCastTarget=0,bool NativeSampleValid=false);
public readonly record struct XaiverDsrSignal(int Phase, uint Action, string Label, XaiverRaidBossCast? ExecutableBossCast = null);

/// <summary>Exact timed cast observations, not a replacement for the complete encounter state machine.</summary>
public sealed class XaiverDsrRaidPreview
{
    // TerritoryType row, not the 788 ContentFinderCondition row.
    public const uint Territory = 968;
    public const string Kind = "dsr-raid-observed-v1";
    public const uint Adelphel = 0x3139, Grinnaux = 0x313A, Charibert = 0x313B, Thordan = 0x313C,
        Nidhogg = 0x313D, LeftEye = 0x3141, RightEye = 0x3142, ThordanP5 = 0x3143,
        NidhoggP6 = 0x3144, Hraesvelgr = 0x3145, DragonKing = 0x3148;

    private readonly Dictionary<(ulong Instance, uint Action), long> casts = [];
    private readonly Dictionary<uint, ulong> sources = [];
    private readonly XaiverDsrNativeRescueObservation rescue = new();
    public XaiverRaidAttackableBoss? CurrentAttackableBoss => rescue.CurrentAttackableBoss;
    public bool MayHoldIntermission => rescue.MayHoldIntermission;
    // PR a2caabed EndwalkerUltimate timeline L784: P5 Thordan casts the scoped native trigger.
    public static uint ExecutablePhaseForCast(uint action) => action == 27526 ? 5u : 0u;
    public int LatestObservedPhase { get; private set; }

    public static bool ObservesActor(uint oid) => oid is Adelphel or Grinnaux or Charibert or Thordan or Nidhogg or
        LeftEye or RightEye or ThordanP5 or NidhoggP6 or Hraesvelgr or DragonKing or
        0x3147 or XaiverDsrRescueEvidence.Spear;

    public void Reset()
    {
        rescue.Reset();
        casts.Clear();
        sources.Clear();
        LatestObservedPhase = 0;
    }

    public IReadOnlyList<XaiverDsrSignal> Observe(long elapsed, IReadOnlyList<XaiverDsrActor> actors, bool quiet)
    {
        rescue.Observe(elapsed, actors);
        List<XaiverDsrSignal> signals = [];
        // Stable if two dragons cast together. Old stages cannot resurface after a newer stage was observed.
        var ordered = actors.Select(a => (Actor: a, Entry: Identify(a.Oid, a.Cast)))
            .Where(a => a.Entry.Phase > 0 && a.Actor.Id != 0 && !a.Actor.Dead && a.Actor.CastOnset >= 0 &&
                       elapsed - a.Actor.CastOnset is >= 0 and <= 900)
            .OrderByDescending(a => a.Entry.Phase).ThenBy(a => a.Actor.CastOnset).ThenBy(a => a.Actor.Oid);
        foreach (var (actor, entry) in ordered)
        {
            if (entry.Phase < LatestObservedPhase ||
                (sources.TryGetValue(actor.Oid, out var first) && first != actor.Id))
                continue;

            var key = (actor.Id, actor.Cast);
            if (casts.TryGetValue(key, out var onset) && actor.CastOnset - onset < 300)
                continue;

            sources.TryAdd(actor.Oid, actor.Id);
            casts[key] = actor.CastOnset;
            LatestObservedPhase = entry.Phase;
            if (!quiet && !actor.SuppressHint)
                signals.Add(new(entry.Phase, actor.Cast, $"P{entry.Phase}｜{entry.Name}",
                    rescue.Bind(actor, ExecutablePhaseForCast(actor.Cast))));
        }
        return signals;

    }

    private static (int Phase, string Name) Identify(uint oid, uint action) => (oid, action) switch
    {
        (Adelphel, 25300) => (1, "至聖"),
        (Grinnaux, 25306) => (1, "無維空間"),
        (Grinnaux, 25302) => (1, "多維空間斬"),
        (Charibert, 25310) => (1, "天火"),
        (Thordan, 25544) => (2, "阿斯卡隆之仁・隱秘"),
        (Thordan, 25555) => (2, "蒼天之陣：雷槍"),
        (Thordan, 25569) => (2, "蒼天之陣：聖杖"),
        (Nidhogg, 26381) => (3, "墮天龍炎衝"),
        (LeftEye or RightEye, 26814) => (4, "邪龍爪牙"),
        (ThordanP5, 27526) => (5, "聖徒洗禮"),
        (ThordanP5, 27529) => (5, "至天之陣：風槍"),
        (ThordanP5, 27538) => (5, "至天之陣：死刻"),
        (NidhoggP6, 27954 or 27955) => (6, "邪龍的吐息"),
        (Hraesvelgr, 27956 or 27957) => (6, "聖龍的吐息"),
        (DragonKing, 28059) => (7, "百京火光劍"),
        (DragonKing, 28051) => (7, "死亡輪迴劍"),
        (DragonKing, 28057) => (7, "十億火光劍"),
        (DragonKing, 28206) => (7, "無盡頓悟劍（開始讀條）"),
        _ => (0, ""),
    };
}
