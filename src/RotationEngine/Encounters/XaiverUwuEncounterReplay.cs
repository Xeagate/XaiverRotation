namespace XaiverRotation.Engine;

public readonly record struct XaiverUwuReplayReadout(XaiverUwuPhase Phase, XaiverMistralSongHint? OpeningMistralSong);

/// <summary>
/// Entry point for ordered, decoded offline encounter frames. Scope changes and broken continuity
/// never act as a fresh pull. This does not subscribe to the game client or issue movement.
/// </summary>
public sealed class XaiverUwuEncounterReplay
{
    private const uint Duty = 539, Garuda = 0x2212;
    private const long MaximumFrameGapMs = 1_000, MaximumOpenerMs = 15_000;
    private readonly XaiverUwuPhaseReplay phases = new();
    private readonly XaiverUwuMistralSongReplay mistralSong = new();
    private XaiverEncounterScope? previousScope;
    private long previousTime, pullStarted;
    private bool readyBeforePull, openerActive, combatSeen;

    public XaiverUwuReplayReadout Observe(XaiverEncounterScope scope, long now, bool inCombat, bool wipe,
        bool continuous, bool? localIsTank, ulong bossTarget,
        ReadOnlySpan<XaiverEncounterActor> actors, ReadOnlySpan<ulong> party, ReadOnlySpan<XaiverUwuReplayEvent> events)
    {
        if (wipe || scope.Duty != Duty || scope.Territory == 0 || scope.Player == 0 || scope.Boss == 0 || now < 0)
        {
            Reset();
            return default;
        }

        if (previousScope != scope)
            Reset();

        var sameStream = continuous && previousScope == scope && now >= previousTime &&
            now - previousTime <= MaximumFrameGapMs;
        if (!sameStream)
        {
            // Re-corroborate phases following a gap, but never reopen an opener mid-combat.
            openerActive = false;
            readyBeforePull = false;
            mistralSong.Reset();
            if (now < previousTime)
                phases.Reset();
        }
        if (!continuous)
        {
            phases.InvalidateObservation();
            combatSeen |= inCombat;
            previousScope = scope;
            previousTime = now;
            return default;
        }

        var phase = phases.Observe(scope, now, inCombat, wipe: false, actors);
        previousScope = scope;
        previousTime = now;
        if (!inCombat)
        {
            readyBeforePull = !combatSeen && HasGaruda(scope.Boss, actors);
            openerActive = false;
            mistralSong.Reset();
            return new(phase, null);
        }

        if (sameStream && readyBeforePull && phase == XaiverUwuPhase.Garuda)
        {
            pullStarted = now;
            openerActive = true;
        }
        readyBeforePull = false;
        combatSeen = true;

        // This is a fail-closed eligibility limit, not a mechanic timer. The opener normally ends
        // on the boss effect; this cap prevents a missing icon/effect from accepting the later sisters.
        if (!openerActive || phase != XaiverUwuPhase.Garuda || now - pullStarted >= MaximumOpenerMs ||
            !HasGaruda(scope.Boss, actors) || !party.Contains(scope.Player) || events.Length > 64)
        {
            openerActive = false;
            mistralSong.Reset();
            return new(phase, null);
        }

        Span<XaiverUwuReplayEvent> scopedEvents = stackalloc XaiverUwuReplayEvent[events.Length];
        var count = 0;
        foreach (var entry in events)
            if (entry.Kind != XaiverUwuReplayEventKind.TargetIcon || party.Contains(entry.Actor))
                scopedEvents[count++] = entry;

        var hint = mistralSong.Observe(scope, now, phase, openerWindow: true, continuous: true, localIsTank,
            party.Contains(bossTarget) ? bossTarget : 0, scopedEvents[..count]);
        return new(phase, hint);
    }

    public void Reset()
    {
        phases.Reset();
        mistralSong.Reset();
        previousScope = null;
        previousTime = pullStarted = 0;
        readyBeforePull = openerActive = combatSeen = false;
    }

    private static bool HasGaruda(ulong id, ReadOnlySpan<XaiverEncounterActor> actors)
    {
        var found = false;
        foreach (var actor in actors)
        {
            if (actor.Instance != id) continue;
            if (found || actor is not { Base: Garuda, Hp: > 1, Targetable: true }) return false;
            found = true;
        }
        return found;
    }
}
