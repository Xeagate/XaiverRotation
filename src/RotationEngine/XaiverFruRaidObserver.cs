namespace XaiverRotation.Engine;

public readonly record struct XaiverFruActor(ulong Instance, uint Oid, bool Targetable, bool Dead,
    uint CastAction = 0, long CastOnset = -1, bool SuppressHint = false, uint Hp = 100, long NativeCastLength = 0, ulong NativeCastTarget = 0, bool NativeSampleValid = true);

/// <summary>Converts read-only native battle NPC samples into bounded FRU observations.</summary>
public sealed class XaiverFruRaidObserver
{
    public const uint Territory = 1238;
    public const string Kind = "fru-live";
    private readonly XaiverFruRaidPreview tracker = new();
    private readonly XaiverRaidNativeBossWindow executionBoss = new();
    private readonly Dictionary<ulong, (uint Action, long Onset)> castSamples = new();
    private bool doubleCue;
    private long run, castId;

    private static readonly uint[] BossOids =
        [XaiverFruRaidPreview.Fatebreaker, XaiverFruRaidPreview.ShivaP2, XaiverFruRaidPreview.GaiaP3,
         XaiverFruRaidPreview.ShivaP4, XaiverFruRaidPreview.GaiaP4, XaiverFruRaidPreview.Pandora];

    public FruReadOnlyPhase Phase => tracker.Phase;
    public XaiverRaidAttackableBoss? CurrentAttackableBoss => executionBoss.Current;

    // Source: PR a2caabed DawntrailUltimate timeline L83, L360–361, L589–591.
    // No P2 departure or dual-boss/rewind P4 cast is an executable anchor.
    public static uint ExecutablePhaseForCast(uint action) => action switch
    {
        40144 => 1,
        40265 => 3,
        40306 => 5,
        _ => 0
    };
    public bool MayHoldIntermission => Phase is FruReadOnlyPhase.CrystalIntermission or FruReadOnlyPhase.P3 or FruReadOnlyPhase.P4;

    public static bool ObservesActor(uint oid) => oid == XaiverFruRaidPreview.IceVeil || Array.IndexOf(BossOids, oid) >= 0;

    public void Reset()
    {
        tracker.BeginRun(++run);
        executionBoss.Reset();
        doubleCue = false;
        castId = 0;
        castSamples.Clear();
    }

    private void RefreshAttackableBoss(IReadOnlyList<XaiverFruActor> actors, long elapsed)
    {
        var (phase, oid) = tracker.Phase switch
        {
            FruReadOnlyPhase.P1 => (1u, XaiverFruRaidPreview.Fatebreaker),
            FruReadOnlyPhase.P3 => (3u, XaiverFruRaidPreview.GaiaP3),
            FruReadOnlyPhase.P5 => (5u, XaiverFruRaidPreview.Pandora),
            _ => (0u, 0u)
        };
        executionBoss.Observe(elapsed, phase, oid, tracker.Boss(oid)?.InstanceId ?? 0,
            actors.Select(a => new XaiverRaidBossView(a.Instance, a.Oid, a.Targetable, a.Dead)));
    }

    public IReadOnlyList<FruReadOnlyCue> Observe(long elapsed, IReadOnlyList<XaiverFruActor> actors, bool hideHints)
    {
        var result = new List<FruReadOnlyCue>();
        if (run == 0 || elapsed < 0) return result;
        void Cue(uint action, string label)
        {
            if (!hideHints) result.Add(new(action, label, elapsed));
        }

        // An absent object is not proof of death or despawn. All actual terminal input here is positive IsDead.
        var ice = tracker.IceVeilInstance;
        if (ice != 0)
        {
            if (actors.Any(x => x.Oid == XaiverFruRaidPreview.IceVeil && x.Instance == ice && x.Dead) &&
                !actors.Any(x => x.Oid == XaiverFruRaidPreview.IceVeil && x.Instance == ice && !x.Dead))
                tracker.ObserveIceVeil(run, elapsed, ice, true);
        }
        else if (tracker.Phase == FruReadOnlyPhase.CrystalIntermission)
        {
            ulong unique = 0;
            foreach (var actor in actors)
            {
                if (actor.Oid != XaiverFruRaidPreview.IceVeil || actor.Instance == 0 || actor.Dead) continue;
                if (unique != 0 && unique != actor.Instance) { unique = 0; break; }
                unique = actor.Instance;
            }
            if (unique != 0 && !actors.Any(x => x.Oid == XaiverFruRaidPreview.IceVeil && x.Instance == unique && x.Dead))
                tracker.ObserveIceVeil(run, elapsed, unique, false);
        }

        // Lock only a unique, directly observed and targetable battle NPC. Do not replace locked instances.
        foreach (var oid in BossOids)
        {
            var locked = tracker.Boss(oid);
            foreach (var actor in actors)
            {
                if (actor.Oid != oid || actor.Instance == 0 ||
                    (locked is { } old && actor.Instance != old.InstanceId) || tracker.Boss(oid) != locked)
                    continue;
                if (locked is null && actors.Count(x => x.Oid == oid && x.Targetable && !x.Dead && x.Instance != 0) != 1)
                    break;
                tracker.ObserveTargetable(run, elapsed, oid, actor.Instance, actor.Targetable && !actor.Dead);
            }
            if (locked is { } known && !actors.Any(x => x.Oid == oid && x.Instance == known.InstanceId))
                tracker.ObserveTargetable(run, elapsed, oid, known.InstanceId, false);
            if (locked is null && tracker.Boss(oid) is not null)
                Cue(0, oid switch
                {
                    XaiverFruRaidPreview.Fatebreaker => "P1｜王可選取",
                    XaiverFruRaidPreview.ShivaP2 => "P2｜希瓦可選取",
                    XaiverFruRaidPreview.GaiaP3 => "P3｜蓋婭可選取",
                    XaiverFruRaidPreview.ShivaP4 => "P4｜希瓦可選取",
                    XaiverFruRaidPreview.GaiaP4 => "P4｜蓋婭可選取",
                    _ => "P5｜潘朵拉可選取"
                });
        }
        if (!doubleCue && tracker.BothCurrentlyTargetable)
        {
            doubleCue = true;
            Cue(0, "P4｜雙王目前皆可選取");
        }

        RefreshAttackableBoss(actors, elapsed);
        foreach (var actor in actors)
        {
            if (actor.Instance == 0 || actor.Dead || actor.CastAction == 0 || actor.CastOnset < 0 ||
                actor.CastOnset > elapsed || tracker.Boss(actor.Oid)?.InstanceId != actor.Instance)
                continue;
            if (castSamples.TryGetValue(actor.Instance, out var prior) && prior.Action == actor.CastAction &&
                Math.Abs(actor.CastOnset - prior.Onset) <= 200)
                continue;
            castSamples[actor.Instance] = (actor.CastAction, actor.CastOnset);
            var cue = tracker.ObserveCast(run, elapsed, actor.Oid, actor.Instance, actor.CastAction,
                FruCastObservation.Started, ++castId);
            if (cue is { } observedCue)
            {
                RefreshAttackableBoss(actors, elapsed);
                if (!hideHints && !actor.SuppressHint)
                    result.Add(observedCue with { ExecutableBossCast = executionBoss.Bind(ExecutablePhaseForCast(actor.CastAction),
                        actor.Instance, actor.Oid, actor.CastAction, actor.CastOnset) });
            }
        }
        return result;
    }
}
