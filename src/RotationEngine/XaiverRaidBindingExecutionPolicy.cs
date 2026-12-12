namespace XaiverRotation.Engine;

/// <summary>Identifies one observed executable segment in one pull, without coupling local death to encounter phase.
/// A caller must change AttackWindow for an actor/phase departure, and PersonalEpoch after local death.</summary>
public readonly record struct XaiverRaidExecutionEpoch(uint Territory, ulong Pull, uint Phase, ulong AttackWindow, ulong PersonalEpoch)
{
    public bool IsValid => Territory != 0 && Pull != 0 && Phase != 0 && AttackWindow != 0 && PersonalEpoch != 0;
}

/// <summary>Positive game-object observation, not a log or cast-only guess.</summary>
public readonly record struct XaiverRaidLiveBoss(ulong Instance, uint BaseId, bool Unambiguous, bool Targetable, bool Alive)
{
    public bool Usable => Instance != 0 && BaseId != 0 && Unambiguous && Targetable && Alive;
}

public readonly record struct XaiverRaidBindingObservation(XaiverRaidExecutionEpoch Epoch, XaiverRaidLiveBoss Boss,
    uint Cast, long CastOnset, long SampleAt, bool PlayerAlive, bool InCombat);

public readonly record struct XaiverObservedRaidExecutionTicket(XaiverRaidExecutionEpoch Epoch, ulong BossInstance,
    uint BossBaseId, uint TriggerCast, uint Job, uint Skill, long CueAt);

public readonly record struct XaiverRaidBindingSubmission(XaiverRaidExecutionEpoch Epoch, XaiverRaidLiveBoss Boss,
    ulong SelectedBossInstance, uint Job, uint Skill, long SampleAt, bool PlayerAlive, bool InCombat, bool InCutscene);

public enum XaiverRaidBindingPermit
{
    Permit,
    Invalid,
    OutOfCombat,
    StaleObservation,
    ChangedScope,
    BossUnavailable,
    WrongTarget,
}

/// <summary>Offline admission policy for opt-in boss-dependent bindings. Hints, mitigation without a hostile
/// dependency, job settings, and regular rotation do not consult this draft. Neither this policy nor a permit
/// can prove item effects, gauge, cooldown, weave, action range or game confirmation.</summary>
public static class XaiverRaidBindingExecutionPolicy
{
    public const int MaxCastDiscoveryMs = 900; // existing observed-cast freshness bound
    public const int MaxSnapshotAgeMs = 250; // at most two 125ms polling intervals
    public const int MaxCueAgeMs = 3000; // existing native authored cue lifetime

    public static XaiverObservedRaidExecutionTicket? TryCreate(XaiverRaidBindingObservation observation,
        uint expectedTrigger, uint job, uint skill)
    {
        if (!observation.Epoch.IsValid || !observation.PlayerAlive || !observation.InCombat ||
            !observation.Boss.Usable || expectedTrigger == 0 || observation.Cast != expectedTrigger ||
            job == 0 || skill == 0 || !Fresh(observation.CastOnset, observation.SampleAt, MaxCastDiscoveryMs)) return null;

        return new(observation.Epoch, observation.Boss.Instance, observation.Boss.BaseId,
            expectedTrigger, job, skill, observation.SampleAt);
    }

    public static XaiverRaidBindingPermit Check(XaiverObservedRaidExecutionTicket ticket,
        XaiverRaidBindingSubmission current, long now)
    {
        if (!ticket.Epoch.IsValid || !current.Epoch.IsValid || ticket.BossInstance == 0 || ticket.BossBaseId == 0 ||
            ticket.TriggerCast == 0 || ticket.Job == 0 || ticket.Skill == 0) return XaiverRaidBindingPermit.Invalid;
        if (!current.InCombat || !current.PlayerAlive || current.InCutscene) return XaiverRaidBindingPermit.OutOfCombat;
        if (!Fresh(ticket.CueAt, now, MaxCueAgeMs) || !Fresh(current.SampleAt, now, MaxSnapshotAgeMs) ||
            current.SampleAt < ticket.CueAt) return XaiverRaidBindingPermit.StaleObservation;
        if (current.Epoch != ticket.Epoch || current.Job != ticket.Job || current.Skill != ticket.Skill)
            return XaiverRaidBindingPermit.ChangedScope;
        if (!current.Boss.Usable) return XaiverRaidBindingPermit.BossUnavailable;
        if (current.Boss.Instance != ticket.BossInstance || current.Boss.BaseId != ticket.BossBaseId ||
            current.SelectedBossInstance != ticket.BossInstance) return XaiverRaidBindingPermit.WrongTarget;
        return XaiverRaidBindingPermit.Permit;
    }

    private static bool Fresh(long past, long now, long maxAge) => past >= 0 && now >= past && now - past <= maxAge;
}
