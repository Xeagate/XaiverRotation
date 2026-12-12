namespace XaiverRotation.Engine;

/// <summary>Current-pull snapshots from the object table. No lookup of selected target or synthesis of hit events.</summary>
public readonly record struct XaiverTopActor(ulong Instance, uint Oid, bool Targetable, uint CastAction = 0, long CastOnset = -1,
    bool Dead = false);

public sealed class XaiverTopLiveObservation
{
    private readonly XaiverTopRaidPreview tracker = new();
    private readonly Dictionary<(ulong Actor, uint Aid), long> casts = new();
    private ulong pull, sequence;
    private bool armed, wasDown;

    public XaiverTopStage Stage => tracker.Stage;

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
        casts.Clear();
        sequence = 0;
        armed = wasDown = false;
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
                yield return hint;
        }
    }
}
