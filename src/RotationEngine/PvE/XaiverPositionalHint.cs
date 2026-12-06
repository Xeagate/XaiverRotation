namespace XaiverRotation.Engine;

/// <summary>Short-lived notice of a planned action's required direction, independent of player facing.</summary>
public sealed class XaiverPositionalHint
{
    private const long Lifetime = 2300;
    private (uint Job, ulong Target, string Skill, XaiverPositionalNeed Required, long Tick)? pending;

    public void Observe(uint job, ulong target, string? skill, long now)
    {
        var required = XaiverPositional.ForAction(skill);
        pending = job != 0 && target != 0 && skill is not null && required != XaiverPositionalNeed.None
            ? (job, target, skill, required, now)
            : null;
    }

    public (string Skill, XaiverPositionalNeed Required)? Read(uint job, ulong target, long now) =>
        pending is { } value && value.Job == job && value.Target == target && now >= value.Tick &&
        now - value.Tick <= Lifetime ? (value.Skill, value.Required) : null;

    public void Clear() => pending = null;
}
