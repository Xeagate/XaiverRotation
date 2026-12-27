namespace XaiverRotation.Engine;

/// <summary>A named observation snapshot from the object table. Absence is never a death or HP observation.</summary>
public readonly record struct XaiverTeaActor(ulong Instance, uint Oid, bool Targetable, bool Dead,
    uint Hp, uint MaxHp, bool IsCasting, uint Cast, long CastOnset, bool SuppressHint = false, bool NativeCombat = false, long NativeCastLength = 0, ulong NativeCastTarget = 0, bool NativeSampleValid = true);
public readonly record struct XaiverTeaSignal(string Label, uint Action = 0, XaiverRaidBossCast? ExecutableBossCast = null);

/// <summary>Bounded TEA observer. BMR 30dea8fa pins actor/transition evidence. AIDs and Traditional Chinese
/// names are independently cross-checked in WfNrAg8D1B3KQmyt/F4 and the pinned TC Action sheet.</summary>
public sealed class XaiverTeaRaidPreview
{
    public const uint Territory = 887;
    public const string Kind = "tea-observed-raid-v1";
    public const uint LivingLiquid = 0x2C47, LiquidHand = 0x2C48, BruteJustice = 0x2C4C,
        CruiseChaser = 0x2C4E, AlexanderPrime = 0x2C53, PerfectAlexander = 0x2C55;
    private readonly Dictionary<(ulong, uint), long> seen = new();
    private ulong liquid, hand, bruteJustice, cruiseChaser, prime, perfect;
    private long lastElapsed = -1;
    private bool transitionReady;
    private readonly XaiverRaidNativeBossWindow executionBoss = new();
    public XaiverRaidAttackableBoss? CurrentAttackableBoss => executionBoss.Current;
    public static uint ExecutablePhaseForCast(uint action) => action == 18557 ? 4u : 0u;
    public int Phase { get; private set; }
    // During a verified handover retain state, not queued cues.
    public bool MayObserveIntermission => Phase is >= 1 and <= 3 && transitionReady;

    public static bool ObservesActor(uint oid) => oid is LivingLiquid or LiquidHand or BruteJustice or
        CruiseChaser or AlexanderPrime or PerfectAlexander;
    public void Reset()
    {
        Phase = 0;
        executionBoss.Reset();
        liquid = hand = bruteJustice = cruiseChaser = prime = perfect = 0;
        lastElapsed = -1;
        transitionReady = false;
        seen.Clear();
    }

    public IReadOnlyList<XaiverTeaSignal> Observe(long elapsed, IReadOnlyList<XaiverTeaActor> actors,
        bool suppressCues = false, bool cutscene = false)
    {
        if (elapsed < 0 || elapsed < lastElapsed) return [];
        lastElapsed = elapsed;
        var signals = new List<XaiverTeaSignal>();
        void Emit(string label, uint action = 0, XaiverRaidBossCast? executable = null)
        {
            if (!suppressCues && !cutscene) signals.Add(new(label, action, executable));
        }
        XaiverTeaActor? Find(uint oid, ulong instance = 0, bool targetable = false)
        {
            XaiverTeaActor? result = null;
            foreach (var actor in actors)
            {
                if (actor.Oid != oid || actor.Instance == 0 || instance != 0 && actor.Instance != instance ||
                    targetable && (!actor.Targetable || actor.Dead || actor.Hp == 0)) continue;
                if (result.HasValue) return null; // Same-OID ambiguity cannot identify a boss.
                result = actor;
            }
            return result;
        }
        void Enter(int phase, string name)
        {
            Phase = phase;
            transitionReady = false;
            Emit(name + "｜已觀察到可選取");
        }

        if (Phase == 0 && !cutscene && Find(LivingLiquid, targetable: true) is { } start)
        {
            liquid = start.Instance;
            Enter(1, "P1 液體");
        }

        if (Phase == 1)
        {
            if (Find(LivingLiquid, liquid) is { Dead: true }) transitionReady = true;
            if (transitionReady && !cutscene &&
                Find(BruteJustice, targetable: true) is { } bj && Find(CruiseChaser, targetable: true) is { } cc)
            {
                bruteJustice = bj.Instance;
                cruiseChaser = cc.Instance;
                Enter(2, "P2 雙體");
            }
            else if (hand == 0 && Find(LiquidHand) is { Dead: false } h) hand = h.Instance;
        }
        if (Phase == 2)
        {
            if (Find(BruteJustice, bruteJustice) is { Targetable: false, MaxHp: > 0 } bj &&
                Find(CruiseChaser, cruiseChaser) is { Targetable: false, MaxHp: > 0 } cc &&
                (bj.Hp < bj.MaxHp || cc.Hp < cc.MaxHp))
                transitionReady = true;
            if (transitionReady && !cutscene && Find(AlexanderPrime, targetable: true) is { } ap)
            {
                prime = ap.Instance;
                Enter(3, "P3 亞歷山大");
            }
        }
        if (Phase == 3)
        {
            if (Find(AlexanderPrime, prime) is { Hp: <= 1, MaxHp: > 0, IsCasting: false })
                transitionReady = true;
            if (transitionReady && !cutscene &&
                Find(PerfectAlexander, targetable: true) is { } pa)
            {
                perfect = pa.Instance;
                Enter(4, "P4 完美亞歷山大");
            }
        }

        // Stasis is a cue. Only a positively entered Perfect phase can bind.
        executionBoss.Observe(elapsed, Phase == 4 && !cutscene ? 4u : 0u, PerfectAlexander, perfect,
            actors.Select(a => new XaiverRaidBossView(a.Instance, a.Oid, a.Targetable, a.Dead || a.Hp == 0)));
        foreach (var actor in actors)
        {
            if (actor.Instance == 0 || !actor.IsCasting || actor.Dead ||
                actor.Hp == 0 || actor.CastOnset < 0 || elapsed - actor.CastOnset is < 0 or > 900)
                continue;
            var tracked = (Phase, actor.Oid) switch
            {
                (1, LivingLiquid) => liquid, (1, LiquidHand) => hand,
                (2, BruteJustice) => bruteJustice, (2, CruiseChaser) => cruiseChaser,
                (3, AlexanderPrime) => prime, (4, PerfectAlexander) => perfect,
                _ => 0UL,
            };
            string? label = null;
            if (tracked != 0 && actor.Instance == tracked)
                label = CastLabel(Phase, actor.Oid, actor.Cast);
            else if (Phase == 2 && transitionReady && actor.Oid == AlexanderPrime && actor.Cast == 18522 &&
                Find(AlexanderPrime) is { } stasis && stasis.Instance == actor.Instance)
                label = "時間停止（過場，不代表可打）";
            if (label is null) continue;
            var key = (actor.Instance, actor.Cast);
            if (seen.TryGetValue(key, out var prior) && actor.CastOnset <= prior + 180) continue;
            seen[key] = actor.CastOnset;
            if (!actor.SuppressHint) Emit(label + "｜讀條開始", actor.Cast,
                executionBoss.Bind(ExecutablePhaseForCast(actor.Cast), actor.Instance, actor.Oid, actor.Cast, actor.CastOnset));
        }
        return signals;
    }

    private static string? CastLabel(int phase, uint oid, uint id) => (phase, oid, id) switch
    {
        (1, LivingLiquid, 18470) => "傾瀉",
        (1, LivingLiquid, 18466) => "萬變水波",
        (1, LiquidHand, 18477) => "苦痛之手",
        (2, CruiseChaser, 18882) => "龍捲風",
        (2, CruiseChaser, 18479) => "制導",
        (2, CruiseChaser, 18486) => "光子砲",
        (2, CruiseChaser, 19058) => "迴旋碎踢",
        (2, CruiseChaser, 18483) => "限制器減檔",
        (2, CruiseChaser, 18482) => "螺旋槳強風",
        (2, BruteJustice, 18494) => "非最終審判",
        (2, BruteJustice, 18495) => "系統連接",
        (2, BruteJustice, 18509) => "飛彈齊發",
        (2, BruteJustice, 18491) => "終審開庭",
        (2, BruteJustice, 18501) => "大火炎放射",
        (2, BruteJustice, 18492) => "終審閉庭",
        (3, AlexanderPrime, 19072) => "神罰射線",
        (3, AlexanderPrime, 18543) => "時空潛行陣列",
        (3, AlexanderPrime, 18523) => "審判結晶",
        (3, AlexanderPrime, 18526) => "時空潛行",
        (3, AlexanderPrime, 18542) => "次元斷絕陣列",
        (3, AlexanderPrime, 18534) => "懺悔區",
        (3, AlexanderPrime, 18519) => "十字聖禮",
        (3, AlexanderPrime, 19025) => "淨化射線",
        (3, AlexanderPrime, 19075) => "百萬神聖",
        (3, AlexanderPrime, 19029) => "召喚亞歷山大",
        (4, PerfectAlexander, 18557) => "終審判決",
        (4, PerfectAlexander, 18559) => "靜止命令",
        (4, PerfectAlexander, 18558) => "行動命令",
        (4, PerfectAlexander, 18570) => "制導",
        (4, PerfectAlexander, 18571) => "制導",
        (4, PerfectAlexander, 18555) => "未來觀測α",
        (4, PerfectAlexander, 18578) => "加重誅罰",
        (4, PerfectAlexander, 18577) => "誅罰",
        (4, PerfectAlexander, 19219) => "未來觀測β",
        (4, PerfectAlexander, 18574) => "神聖大審判",
        (4, PerfectAlexander, 18580) => "株連",
        _ => null,
    };
}
