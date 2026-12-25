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

    // BMR's published PartyState.PlayerSlot = 0; WorldStateGameSync.Party assigns
    // that slot from the live local PlayerState. Never substitute host party-list
    // ordering or assume a role/MT/ST slot. Both general samples must be the same
    // first prediction (type, recipient mask and activation), corroborated by the
    // typed buster timer. If another mechanic is first, skip rather than pair its
    // recipient mask with a later tankbuster.
    public readonly record struct DamageSample(int? Type, float? Seconds, ulong? Recipients, float? TypedSeconds);
    public static float? ConfirmLocalTankbuster(DamageSample first, DamageSample second)
    {
        const ulong localPlayer = 1UL; // Source-pinned BMR PartyState.PlayerSlot
        if (first.Type != (int)Damage.Tankbuster || second.Type != first.Type ||
            first.Recipients is not ulong recipients || (recipients & localPlayer) == 0 ||
            second.Recipients != recipients ||
            first.Seconds is not (> 0 and <= MaximumPredictionSeconds) ||
            second.Seconds is not (> 0 and <= MaximumPredictionSeconds) ||
            first.TypedSeconds is not (> 0 and <= MaximumPredictionSeconds) ||
            second.TypedSeconds is not (> 0 and <= MaximumPredictionSeconds))
            return null;
        const float tolerance = .05f;
        if (Math.Abs(first.Seconds.Value - second.Seconds.Value) > tolerance ||
            Math.Abs(first.Seconds.Value - first.TypedSeconds.Value) > tolerance ||
            Math.Abs(second.Seconds.Value - second.TypedSeconds.Value) > tolerance)
            return null;
        return second.Seconds;
    }

    public static float? ReadTargetCast(float elapsed, float total)
    {
        if (!float.IsFinite(elapsed) || !float.IsFinite(total) ||
            total is <= 0 or > MaximumPredictionSeconds || elapsed < 0 || elapsed > total) return null;
        return total - elapsed;
    }
}
