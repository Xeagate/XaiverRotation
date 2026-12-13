namespace XaiverRotation.Engine;

/// <summary>Per-encounter delivery latch. The user's per-job preference lives in Configuration.</summary>
public struct XaiverSelectedPull
{
    private ulong pendingActor;
    private uint pendingTerritory;
    public bool AwaitingCombat => pendingActor != 0;

    public bool CanAttempt(bool configured, bool enabled, bool inCombat, bool alive, bool teaching) =>
        configured && enabled && !inCombat && alive && !teaching && !AwaitingCombat;

    public void MarkSubmitted(ulong actor, uint territory)
    {
        pendingActor = actor;
        pendingTerritory = territory;
    }

    public void ObserveContext(ulong actor, uint territory, bool inCombat)
    {
        if (!AwaitingCombat || actor == 0 || territory == 0) return;
        // No timeout: target changes, mode changes and transient failures must not duplicate an accepted opener.
        if (inCombat || actor != pendingActor || territory != pendingTerritory) this = default;
    }
}

/// <summary>Changing modes never modifies the independent per-job pull preference.</summary>
public static class XaiverJobAttackSelection
{
    public static void Apply(XaiverFloatingMode requested, uint job, uint currentJob,
        System.Action<bool> start, System.Action stop)
    {
        if (requested == XaiverFloatingMode.Off)
        {
            stop();
            return;
        }
        if (job == 0 || job != currentJob || requested is not (XaiverFloatingMode.Auto or XaiverFloatingMode.Manual))
            return;
        start(requested == XaiverFloatingMode.Auto);
    }
}
