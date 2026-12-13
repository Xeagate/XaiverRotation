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

    // Public BossMod AIHints.PredictedDamageType values. None, Shared and unknown
    // types must never become a tankbuster/raidwide just because a timer exists.
    public enum Damage { Tankbuster = 1, Raidwide = 2 }
    public enum Origin { Timeline, TypedHint, GeneralHint }
    public readonly record struct Forecast(float Seconds, Origin Source);

    public static Forecast? Nearest(Damage kind, float? timeline, float? specific,
        int? before, float? general, int? after)
    {
        if (kind is not (Damage.Tankbuster or Damage.Raidwide)) return null;
        Forecast? winner = null;
        void Consider(float? candidate, Origin source)
        {
            if (candidate is not (> 0 and <= MaximumPredictionSeconds)) return;
            if (winner == null || candidate.Value < winner.Value.Seconds)
                winner = new(candidate.Value, source);
        }
        Consider(timeline, Origin.Timeline);
        Consider(specific, Origin.TypedHint);
        if (before == (int)kind && after == before) Consider(general, Origin.GeneralHint);
        return winner;
    }

    public static float? ReadTargetCast(float elapsed, float total)
    {
        if (!float.IsFinite(elapsed) || !float.IsFinite(total) ||
            total is <= 0 or > MaximumPredictionSeconds || elapsed < 0 || elapsed > total) return null;
        return total - elapsed;
    }
}
