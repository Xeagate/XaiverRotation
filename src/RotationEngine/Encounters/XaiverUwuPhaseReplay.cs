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
    private ulong ifritId;
    public XaiverUwuPhase Phase { get; private set; }

    public void Reset()
    {
        scope = null;
        ifritId = 0;
        previous = 0;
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
        if (scope != observed || now < previous || now - previous > 1_000)
        {
            Reset();
            scope = observed;
        }
        previous = now;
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
                if (Ended(Match(actors, Titan))) Phase = XaiverUwuPhase.LahabreaAndUltima;
                break;
            case XaiverUwuPhase.LahabreaAndUltima:
                if (Match(actors, Ultima) is { Cast: Suppression }) Phase = XaiverUwuPhase.UltimaSuppression;
                break;
            case XaiverUwuPhase.UltimaSuppression:
                if (Match(actors, Ultima) is { Hp: 0 }) Phase = XaiverUwuPhase.Finished;
                break;
        }
        return Phase;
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
