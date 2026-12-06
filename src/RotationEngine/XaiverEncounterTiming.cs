namespace XaiverRotation.Engine;

/// <summary>Conservative presentation of read-only client cast and optional encounter timers.</summary>
public static class XaiverEncounterTiming
{
    public const long SampleLifetimeMilliseconds = 1_200;
    public const float MaximumPredictionSeconds = 120;

    public static float? ReadCountdown(float initialSeconds, long observedAt, long now)
    {
        if (!float.IsFinite(initialSeconds) || initialSeconds is < 0 or > MaximumPredictionSeconds ||
            observedAt < 0 || now < observedAt || now - observedAt > SampleLifetimeMilliseconds) return null;
        var remaining = initialSeconds - (now - observedAt) / 1000f;
        return remaining >= 0 ? remaining : null;
    }

    public static float? ReadTargetCast(float elapsed, float total)
    {
        if (!float.IsFinite(elapsed) || !float.IsFinite(total) ||
            total is <= 0 or > MaximumPredictionSeconds || elapsed < 0 || elapsed > total) return null;
        return total - elapsed;
    }
}
