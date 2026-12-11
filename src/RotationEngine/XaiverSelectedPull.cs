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
