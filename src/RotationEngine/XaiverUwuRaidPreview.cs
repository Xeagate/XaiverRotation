namespace XaiverRotation.Engine;

public readonly record struct XaiverUwuActor(ulong Id, uint BaseId, bool Targetable, bool Dead, uint Hp,
    uint Cast = 0, long CastOnset = -1, bool SuppressHint = false, long NativeCastLength = 0, ulong NativeCastTarget = 0);
public readonly record struct XaiverUwuSignal(string Label, uint Action = 0, XaiverRaidBossCast? ExecutableBossCast = null);

/// <summary>Read-only observer for a positively identified same-pull UWU actor and cast subset.</summary>
public sealed class XaiverUwuRaidPreview
{
    public const uint Territory = 777;
    public const string Kind = "uwu-raid-observe-v1";
    public const uint Garuda = 0x2212, Ifrit = 0x221A, Titan = 0x2217, Ultima = 0x221E;
    private ulong garuda, ifrit, titan, ultima;
    private bool garudaEnded, ifritEnded, titanEnded, ultimaTargetable, suppression, boom;
    private readonly Dictionary<(ulong Actor, uint Cast), long> last = new();

    private readonly XaiverRaidNativeBossWindow executionBoss = new();
    public XaiverRaidAttackableBoss? CurrentAttackableBoss => executionBoss.Current;
    public static uint ExecutablePhaseForCast(uint action) => action == 11143 ? 4u : 0u;
    public int Phase { get; private set; }
    public bool MayHoldIntermission => Phase == 1 && garudaEnded || Phase == 2 && ifritEnded ||
        Phase == 3 && titanEnded || Phase == 4 && !ultimaTargetable;
    public static bool ObservesActor(uint id) => id is Garuda or Ifrit or Titan or Ultima;

    public void Reset()
    {
        Phase = 0;
        executionBoss.Reset();
        garuda = ifrit = titan = ultima = 0;
        garudaEnded = ifritEnded = titanEnded = ultimaTargetable = suppression = boom = false;
        last.Clear();
    }

    public IReadOnlyList<XaiverUwuSignal> Observe(long elapsed, IReadOnlyList<XaiverUwuActor> actors, bool quiet)
    {
        List<XaiverUwuSignal> cues = [];
        bool Valid(XaiverUwuActor a) => a.Id != 0 && !a.Dead && a.Hp > 1;
        bool Selectable(XaiverUwuActor a) => Valid(a) && a.Targetable;
        bool Fresh(XaiverUwuActor a) => a.Cast != 0 && a.CastOnset >= 0 && elapsed - a.CastOnset is >= 0 and <= 900;
        void Cue(string name, uint action = 0, bool suppress = false)
        {
            if (!quiet && !suppress) cues.Add(new(name, action));
        }
        // BMR .3900 UWUStates defines HP <= 1 and untargetable as the
        // primal exit evidence; Garuda and Ifrit also disappear temporarily
        // within their own phases. Absence or ordinary downtime is not exit.
        bool Ended(ulong instance, uint oid) => instance != 0 &&
            actors.Count(a => a.Id == instance && a.BaseId == oid) == 1 &&
            actors.Any(a => a.Id == instance && a.BaseId == oid && (a.Dead || a.Hp <= 1 && !a.Targetable));
        XaiverUwuActor? Unique(uint oid, Func<XaiverUwuActor, bool> condition)
        {
            var valid = actors.Where(a => a.BaseId == oid && condition(a)).Take(2).ToArray();
            return valid.Length == 1 ? valid[0] : null;
        }
        if (Phase == 0 && Unique(Garuda, Selectable) is { } g)
        { Phase = 1; garuda = g.Id; Cue("P1｜迦樓羅可選取"); }
        if (Phase == 1 && !garudaEnded && Ended(garuda, Garuda))
        { garudaEnded = true; Cue("P1 → P2｜已觀察原迦樓羅退場"); }
        // Ifrit OID 0x221A has four actors in the source. Require exactly
        // one living selectable candidate rather than whichever is enumerated first.
        if (Phase == 1 && garudaEnded && Unique(Ifrit, Selectable) is { } i &&
            i.Cast is 11102 or 11097 && Fresh(i))
        { Phase = 2; ifrit = i.Id; Cue("P2｜伊弗利特可選取", suppress: i.SuppressHint); }
        if (Phase == 2 && !ifritEnded && Ended(ifrit, Ifrit))
        { ifritEnded = true; Cue("P2 → P3｜已觀察原伊弗利特退場"); }
        // The first Geocrush can begin before Titan is targetable: this only identifies the phase.
        if (Phase == 2 && ifritEnded && Unique(Titan, Valid) is { } t &&
            t.Cast is 11517 or 11110 && Fresh(t))
        { Phase = 3; titan = t.Id; Cue("P3｜觀察到泰坦讀條", suppress: t.SuppressHint); }
        if (Phase == 3 && Ended(titan, Titan)) titanEnded = true;
        if (Phase == 3 && titanEnded && Unique(Ultima, Valid) is { } u && u.Cast == 11147 && Fresh(u))
        {
            Phase = 4;
            ultima = u.Id;
            Cue("P4｜觀察到究極武器開始讀條", suppress: u.SuppressHint);
        }
        if (Phase == 4 && !ultimaTargetable && actors.Any(a => a.Id == ultima && a.BaseId == Ultima && Selectable(a)))
        {
            ultimaTargetable = true;
            Cue("P4｜究極武器可選取");
        }

        // Same, positively observed Ultima instance only; transition casts still remain cues.
        executionBoss.Observe(elapsed, Phase == 4 && ultimaTargetable ? 4u : 0u, Ultima, ultima,
            actors.Select(a => new XaiverRaidBossView(a.Id, a.BaseId, a.Targetable, a.Dead || a.Hp <= 1)));
        foreach (var a in actors)
        {
            if (!Valid(a) || !Fresh(a)) continue;
            var label = (Phase, a.BaseId, a.Cast) switch
            {
                (1, Garuda, 11091) when a.Id == garuda => "螺旋氣流",
                (1, Garuda, 11093) when a.Id == garuda => "大氣爆發",
                (2, Ifrit, 11102) when a.Id == ifrit => "地獄火焰",
                (2, Ifrit, 11097) when a.Id == ifrit => "噴發",
                (3, Titan, 11517 or 11110) when a.Id == titan => "大地撞擊",
                (4, Ultima, 11147) when a.Id == ultima => "最終究極",
                (4, Ultima, 11143) when a.Id == ultima && ultimaTargetable => "魔導火光",
                (4, Ultima, 11126) when a.Id == ultima && ultimaTargetable => "追擊之究極幻想",
                (4, Ultima, 11596) when a.Id == ultima && ultimaTargetable => "爆擊之究極幻想",
                (4, Ultima, 11597) when a.Id == ultima && ultimaTargetable => "亂擊之究極幻想",
                (4, Ultima, 11144) when a.Id == ultima && suppression => "乙太波動",
                (4, Garuda, 11093) when boom => "大氣爆發",
                (4, Ifrit, 11102) when boom => "地獄火焰",
                (4, Titan, 11152) when boom => "大地之怒",
                _ => null,
            };
            if (label is null || last.Count >= 128 && !last.ContainsKey((a.Id, a.Cast))) continue;
            if (last.TryGetValue((a.Id, a.Cast), out var prior) && a.CastOnset <= prior + 250) continue;
            last[(a.Id, a.Cast)] = a.CastOnset;
            if (a.Cast == 11597) suppression = true;
            if (a.Cast == 11144) boom = true;
            if (!quiet && !a.SuppressHint)
                cues.Add(new(label, a.Cast, a.Cast == 11143 && a.NativeCastLength is >= 3850 and <= 4150
                    ? executionBoss.Bind(ExecutablePhaseForCast(a.Cast), a.Id, a.BaseId, a.Cast, a.CastOnset)
                    : null));
        }
        return cues;
    }
}
