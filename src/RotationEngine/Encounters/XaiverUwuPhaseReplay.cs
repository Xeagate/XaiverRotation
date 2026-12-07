namespace XaiverRotation.Engine;

public enum XaiverUwuPhase { Unknown, Garuda, Ifrit, Titan, LahabreaAndUltima, UltimaSuppression, Finished }
public readonly record struct XaiverEncounterActor(ulong Instance, uint Base, uint Hp, bool Targetable, uint Cast = 0);

/// <summary>Selected transition predicates adapted from BSD BMR UWUStates.cs.
/// This is an offline replay prototype, not an encounter implementation or a live-dependent data source.</summary>
public sealed class XaiverUwuPhaseReplay
{
    private const uint Garuda = 0x2212, Ifrit = 0x221A, Titan = 0x2217, Ultima = 0x221E, Suppression = 11597;
    private XaiverEncounterScope? scope;
    private long previous;
    private ulong ifritId, titanId, ultimaId;
    private bool waitingForFreshEvidence;
    private XaiverUwuPhase confirmedPhase;
    public XaiverUwuPhase Phase { get; private set; }

    public void Reset()
    {
        scope = null;
        ifritId = titanId = ultimaId = 0;
        waitingForFreshEvidence = false;
        confirmedPhase = XaiverUwuPhase.Unknown;
        previous = 0;
        Phase = XaiverUwuPhase.Unknown;
    }

    // Explicit stream loss uses the same corroboration requirement as a timestamp gap.
    internal void InvalidateObservation()
    {
        waitingForFreshEvidence = confirmedPhase is not (XaiverUwuPhase.Unknown or XaiverUwuPhase.Finished);
        Phase = XaiverUwuPhase.Unknown;
    }

    public XaiverUwuPhase Observe(XaiverEncounterScope observed, long now, bool inCombat, bool wipe,
        ReadOnlySpan<XaiverEncounterActor> actors)
    {
        if (wipe || !inCombat || observed.Duty != 539 || observed.Territory == 0 ||
            observed.Player == 0 || observed.Boss == 0 || now < 0)
        {
            Reset();
            return Phase;
        }
        if (scope != observed || now < previous)
        {
            Reset();
            scope = observed;
        }
        else if (now - previous > 1_000)
        {
            InvalidateObservation();
        }
        previous = now;
        if (waitingForFreshEvidence)
        {
            // The same pull can survive a missing snapshot. Do not show the previous phase or infer
            // a missed transition from a different actor. Resume on positive evidence from its own actor.
            if (!CanResume(observed.Boss, actors))
                return Phase = XaiverUwuPhase.Unknown;
            waitingForFreshEvidence = false;
        }
        Phase = confirmedPhase;
        switch (Phase)
        {
            case XaiverUwuPhase.Unknown:
                if (Match(actors, Garuda, observed.Boss) is { Hp: > 1, Targetable: true })
                    Phase = XaiverUwuPhase.Garuda;
                break;
            case XaiverUwuPhase.Garuda:
                if (Ended(Match(actors, Garuda, observed.Boss))) Phase = XaiverUwuPhase.Ifrit;
                break;
            case XaiverUwuPhase.Ifrit:
                if (ifritId == 0)
                    ifritId = Match(actors, Ifrit, targetable: true)?.Instance ?? 0;
                if (ifritId != 0 && Ended(Match(actors, Ifrit, ifritId))) Phase = XaiverUwuPhase.Titan;
                break;
            case XaiverUwuPhase.Titan:
                titanId = titanId == 0 ? Match(actors, Titan, targetable: true)?.Instance ?? 0 : titanId;
                if (titanId != 0 && Ended(Match(actors, Titan, titanId))) Phase = XaiverUwuPhase.LahabreaAndUltima;
                break;
            case XaiverUwuPhase.LahabreaAndUltima:
                var ultima = Match(actors, Ultima, ultimaId);
                if (ultima is { } seen && seen is { Hp: > 1, Targetable: true } or { Cast: Suppression })
                    ultimaId = seen.Instance;
                if (ultima is { Cast: Suppression }) Phase = XaiverUwuPhase.UltimaSuppression;
                break;
            case XaiverUwuPhase.UltimaSuppression:
                if (Match(actors, Ultima, ultimaId) is { Hp: 0 }) Phase = XaiverUwuPhase.Finished;
                break;
        }
        return confirmedPhase = Phase;
    }

    private bool CanResume(ulong garudaId, ReadOnlySpan<XaiverEncounterActor> actors)
    {
        var (type, id) = confirmedPhase switch
        {
            XaiverUwuPhase.Garuda => (Garuda, garudaId),
            XaiverUwuPhase.Ifrit => (Ifrit, ifritId),
            XaiverUwuPhase.Titan => (Titan, titanId),
            XaiverUwuPhase.LahabreaAndUltima or XaiverUwuPhase.UltimaSuppression => (Ultima, ultimaId),
            _ => (0u, 0ul)
        };
        return id != 0 && Match(actors, type, id) is { Hp: > 1, Targetable: true };
    }

    private static bool Ended(XaiverEncounterActor? actor) => actor is { Hp: <= 1, Targetable: false };

    private static XaiverEncounterActor? Match(ReadOnlySpan<XaiverEncounterActor> actors, uint type,
        ulong id = 0, bool targetable = false)
    {
        XaiverEncounterActor? match = null;
        foreach (var actor in actors)
        {
            if (actor.Base != type || actor.Instance == 0 || (id != 0 && actor.Instance != id) ||
                (targetable && !actor.Targetable)) continue;
            if (match.HasValue) return null; // ambiguous snapshots must not advance the stage
            match = actor;
        }
        return match;
    }
}
