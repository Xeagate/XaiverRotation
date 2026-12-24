namespace XaiverRotation.Engine;

public readonly record struct XaiverTankStance(uint Action, uint Status, string Key, int MinimumLevel);

/// <summary>Self-only stance activation: exact PvE ON actions, never a stance release.</summary>
public static class XaiverTankStancePolicy
{
    // Verified against the local AEAssist game-facts snapshot (Action/Status rows).
    public static XaiverTankStance? For(uint job) => job switch
    {
        19 => new(28, 79, "Iron Will", 10),
        21 => new(48, 91, "Defiance", 10),
        32 => new(3629, 743, "Grit", 10),
        37 => new(16142, 1833, "Royal Guard", 10),
        _ => null,
    };

    // Level-one native weaponskill rows read the GCD clock only, never submitted.
    public static uint StandaloneGcdRow(uint job) => job switch
    {
        19 => 9, 21 => 31, 32 => 3617, 37 => 16137, _ => 0,
    };

    public static bool MayRunStandalone(bool rotationEnabled, bool timelineOwnsActions) =>
        !rotationEnabled && !timelineOwnsActions;

    public static bool Enabled(uint job, IReadOnlySet<uint>? selected) =>
        For(job) is not null && selected?.Contains(job) == true;

    public static bool CanActivate(uint job, int level, bool enabled, bool hasStance, uint adjusted,
        bool nativeReady, bool receiptPending) =>
        For(job) is { } stance && level >= stance.MinimumLevel && enabled && !hasStance &&
        adjusted == stance.Action && nativeReady && !receiptPending;
}

/// <summary>Keep an accepted activation pending until the native stance status is actually seen.
/// Do not expire on a timer: an unresolved acceptance must not become a second toggle on stale data.
/// Receipt lives across routine stop/start, including combat recovery, for this local actor/job.
/// </summary>
public sealed class XaiverTankStanceReceipt
{
    private readonly HashSet<(ulong Actor, uint Job)> pending = new();
    private ulong actor;

    public void Observe(ulong localActor, uint job, bool active)
    {
        if (localActor == 0) return;
        if (actor != localActor)
        {
            pending.Clear();
            actor = localActor;
        }
        if (active) pending.Remove((localActor, job));
    }

    public bool Pending(ulong localActor, uint job) =>
        localActor != 0 && pending.Contains((localActor, job));

    public void Accepted(ulong localActor, uint job)
    {
        if (localActor != 0 && localActor == actor && XaiverTankStancePolicy.For(job) is not null)
            pending.Add((localActor, job));
    }
}
