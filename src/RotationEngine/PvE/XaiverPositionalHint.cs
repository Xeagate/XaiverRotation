namespace XaiverRotation.Engine;

/// <summary>Time-limited UI forecast. Never authorizes a combat action.</summary>
public sealed class XaiverPositionalHint
{
    private const long Lifetime = 4500;
    private (uint Job, ulong Target, string Skill, XaiverPositionalNeed Required, long Tick)? pending;
    private (uint Job, ulong Target, long Tick)? verified;

    public void Observe(uint job, ulong target, string? skill, long now)
    {
        verified = (job, target, now);
        Publish(job, target, skill, now);
    }

    // A planner poll without a valid GCD cannot suppress a later native probe. Clear a
    // stale verified hint for this target only; an independent UI forecast stays advisory.
    public void InvalidateDecision(uint job, ulong target)
    {
        if (verified is not { } value || value.Job != job || value.Target != target) return;
        verified = null;
        if (pending is { } hint && hint.Job == job && hint.Target == target) pending = null;
    }

    public void Forecast(uint job, ulong target, string? skill, long now, long precedingGcdAt)
    {
        if (now < precedingGcdAt || now - precedingGcdAt > Lifetime ||
            verified is { } v && v.Job == job && v.Target == target && v.Tick >= precedingGcdAt)
            return;
        if (skill is not null) Publish(job, target, skill, now);
    }

    public void ConfirmForecast(uint job, ulong target, string skill, long now, long precedingGcdAt)
    {
        if (now < precedingGcdAt || now - precedingGcdAt > Lifetime ||
            verified is { } v && v.Job == job && v.Target == target && v.Tick >= precedingGcdAt)
            return;
        Observe(job, target, skill, now);
    }

    private void Publish(uint job, ulong target, string? skill, long now)
    {
        var required = XaiverPositional.ForAction(skill);
        pending = job != 0 && target != 0 && skill is not null && required != XaiverPositionalNeed.None
            ? (job, target, skill, required, now)
            : null;
    }

    public (string Skill, XaiverPositionalNeed Required)? Read(uint job, ulong target, long now) =>
        pending is { } value && value.Job == job && value.Target == target && now >= value.Tick &&
        now - value.Tick <= Lifetime ? (value.Skill, value.Required) : null;

    // A freshly verified non-positional action is also a decision. Display forecasts must not contradict it.
    public bool HasVerifiedDecision(uint job, ulong target, long now) =>
        verified is { } v && v.Job == job && v.Target == target && now >= v.Tick && now - v.Tick <= Lifetime;

    public void Clear()
    {
        pending = null;
        verified = null;
    }
}
