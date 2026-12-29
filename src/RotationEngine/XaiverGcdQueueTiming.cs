namespace XaiverRotation.Engine;

/// <summary>User preference for the native GCD queue lead; never authorizes more than the game's queue window.</summary>
public static class XaiverGcdQueueTiming
{
    public const float DefaultSeconds = .35f;
    public const float MaxSeconds = .50f;
    public const float MinSeconds = 0f;

    public static float Normalize(float seconds) => float.IsFinite(seconds)
        ? MathF.Round(Math.Clamp(seconds, MinSeconds, MaxSeconds) * 100f) / 100f : MinSeconds;

    public static bool InWindow(float cycle, float elapsed, float seconds)
    {
        var lead = Normalize(seconds);
        if (lead <= 0 || !float.IsFinite(cycle) || !float.IsFinite(elapsed) || cycle is < 1 or > 10 || elapsed < 0)
            return false;
        var remaining = cycle - elapsed;
        return remaining > 0 && remaining <= lead;
    }
}
