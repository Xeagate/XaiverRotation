namespace XaiverRotation.Engine;

/// <summary>Explicit one-pull permission. It never survives a fight or a switch to practice.</summary>
public struct XaiverSelectedPull
{
    public bool Armed { get; private set; }

    public void Arm() => Armed = true;
    public void Cancel() => Armed = false;
    public void Observe(bool inCombat, bool alive, bool teaching)
    {
        if (inCombat || !alive || teaching) Cancel();
    }
}

/// <summary>Only explicit job workspace clicks reach this path. Normal mode changes remain passive.</summary>
public static class XaiverJobAttackSelection
{
    public static void Apply(XaiverFloatingMode requested, uint job, uint currentJob,
        System.Action<bool> start, System.Action stop, System.Func<bool> canArm, System.Action<bool> setPull)
    {
        if (requested == XaiverFloatingMode.Off)
        {
            stop();
            return;
        }
        if (job == 0 || job != currentJob || requested is not (XaiverFloatingMode.Auto or XaiverFloatingMode.Manual))
            return;
        start(requested == XaiverFloatingMode.Auto);
        setPull(canArm());
    }
}
