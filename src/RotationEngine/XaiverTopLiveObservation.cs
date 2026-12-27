namespace XaiverRotation.Engine;

/// <summary>Current-pull snapshots from the object table. No lookup of selected target or synthesis of hit events.</summary>
public readonly record struct XaiverTopActor(ulong Instance, uint Oid, bool Targetable, uint CastAction = 0, long CastOnset = -1,
    bool Dead = false, long NativeCastLength = 0, ulong NativeCastTarget = 0, uint Hp = 100);

public sealed class XaiverTopLiveObservation
{
    private readonly XaiverTopRaidPreview tracker = new();
    private readonly XaiverRaidNativeBossWindow executionBoss = new();
    private readonly Dictionary<(ulong Actor, uint Aid), long> casts = new();
    private ulong pull, sequence;
    private bool armed, wasDown;

    public XaiverTopStage Stage => tracker.Stage;
    public XaiverRaidAttackableBoss? CurrentAttackableBoss => executionBoss.Current;

    // Source: PR a2caabed EndwalkerUltimate timeline L146 and L355–356.
    // P5's observed casts start trio/Blind Faith departures; none are opted into execution.
    public static uint ExecutablePhaseForCast(uint action) => action switch
    {
        XaiverTopRaidPreview.HelloWorld => 3,
        XaiverTopRaidPreview.CosmoMemory => 6,
        _ => 0
    };

    public static bool ObservesActor(uint oid) => oid is XaiverTopRaidPreview.OmegaP3 or XaiverTopRaidPreview.OmegaP5
        or XaiverTopRaidPreview.AlphaOmega or XaiverTopRaidPreview.Helper;

    private static bool WatchesCast(uint oid, uint aid) => oid switch
    {
        XaiverTopRaidPreview.OmegaP3 => aid is XaiverTopRaidPreview.HelloWorld or XaiverTopRaidPreview.CriticalError,
        XaiverTopRaidPreview.Helper => aid is XaiverTopRaidPreview.TowerRed or XaiverTopRaidPreview.TowerBlue
            or XaiverTopRaidPreview.BlindFaithPass or XaiverTopRaidPreview.BlindFaithFail,
        XaiverTopRaidPreview.OmegaP5 => aid is XaiverTopRaidPreview.Delta or XaiverTopRaidPreview.Sigma
            or XaiverTopRaidPreview.Omega or XaiverTopRaidPreview.BlindFaith,
        XaiverTopRaidPreview.AlphaOmega => aid == XaiverTopRaidPreview.CosmoMemory,
        _ => false
    };

    public void Reset()
    {
        tracker.Stop();
        executionBoss.Reset();
        casts.Clear();
        sequence = 0;
        armed = wasDown = false;
    }

    private void RefreshAttackableBoss(IReadOnlyList<XaiverTopActor> actors, long elapsed)
    {
        var (phase, oid, instance) = Stage switch
        {
            XaiverTopStage.HelloWorldPhase => (3u, XaiverTopRaidPreview.OmegaP3, tracker.P3Instance),
            XaiverTopStage.Alpha => (6u, XaiverTopRaidPreview.AlphaOmega, tracker.AlphaInstance),
            _ => (0u, 0u, 0ul)
        };
        executionBoss.Observe(elapsed, phase, oid, instance,
            actors.Select(a => new XaiverRaidBossView(a.Instance, a.Oid, a.Targetable, a.Dead)));
    }

    public IEnumerable<XaiverTopSignal> Observe(IReadOnlyList<XaiverTopActor> actors, long elapsed, bool down,
        Func<long, bool> duringDeath)
    {
        if (!armed)
        {
            if (down) yield break;
            armed = tracker.BeginPull(XaiverTopRaidPreview.Territory, ++pull);
            if (!armed) yield break;
        }
        if (wasDown != down)
        {
            wasDown = down;
            tracker.Observe(new(pull, ++sequence, down ? XaiverTopEventKind.PlayerDown : XaiverTopEventKind.PlayerUp));
        }

        // Targetability before cast samples: this also prevents an Alpha already seen
        // in the first Helper-pass sample from being treated as a later transition.
        foreach (var actor in actors)
        {
            if (actor.Dead || actor.Oid is not (XaiverTopRaidPreview.OmegaP3 or XaiverTopRaidPreview.OmegaP5 or XaiverTopRaidPreview.AlphaOmega))
                continue;
            if (tracker.Observe(new(pull, ++sequence, XaiverTopEventKind.Targetability,
                actor.Instance, actor.Oid, Targetable: actor.Targetable)) is { } hint)
                yield return hint;
        }

        RefreshAttackableBoss(actors, elapsed);
        foreach (var actor in actors.Where(a => !a.Dead && a.Instance != 0 && a.CastOnset >= 0 && a.CastOnset <= elapsed &&
            WatchesCast(a.Oid, a.CastAction)).OrderBy(a => a.CastOnset))
        {
            var key = (actor.Instance, actor.CastAction);
            if (!casts.TryGetValue(key, out var prior))
            {
                if (casts.Count == 128) continue;
            }
            else if (actor.CastOnset <= prior + 150) continue;

            casts[key] = actor.CastOnset;
            if (tracker.Observe(new(pull, ++sequence, XaiverTopEventKind.CastStarted, actor.Instance, actor.Oid,
                actor.CastAction, SuppressHint: duringDeath(actor.CastOnset))) is { } hint)
            {
                RefreshAttackableBoss(actors, elapsed);
                yield return hint with { ExecutableBossCast = executionBoss.Bind(ExecutablePhaseForCast(hint.Action),
                    actor.Instance, actor.Oid, hint.Action, actor.CastOnset) };
            }
        }
    }
}
