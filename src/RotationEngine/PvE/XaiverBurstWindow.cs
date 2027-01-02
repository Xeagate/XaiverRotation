namespace XaiverRotation.Engine;

public enum XaiverBurstPhase { Unknown, Building, Preparing, Ready, Active }

public readonly record struct XaiverBurstForecast(XaiverBurstPhase Phase, float? SecondsToWindow, float ActiveSeconds)
{
    public bool IsPreparing => Phase is XaiverBurstPhase.Preparing or XaiverBurstPhase.Ready;
}

/// <summary>
/// Recompute from live ability recast and an observed effect, not elapsed pull time modulo 120.
/// A missing recast is an unknown estimate and never grounds a decision to hold a skill.
/// </summary>
public static class XaiverBurstWindow
{
    public const float RepeatSeconds = 120;
    public const float PreparationSeconds = 7.5f;

    public static XaiverBurstForecast Forecast(float? burstActionRecast, float confirmedEffectSeconds)
    {
        if (float.IsFinite(confirmedEffectSeconds) && confirmedEffectSeconds > 0 &&
            confirmedEffectSeconds <= RepeatSeconds)
            return new(XaiverBurstPhase.Active, 0, confirmedEffectSeconds);

        if (burstActionRecast is not float recast || !float.IsFinite(recast) || recast is < 0 or > RepeatSeconds + 1)
            return new(XaiverBurstPhase.Unknown, null, 0);
        if (recast == 0) return new(XaiverBurstPhase.Ready, 0, 0);
        return new(recast <= PreparationSeconds ? XaiverBurstPhase.Preparing : XaiverBurstPhase.Building, recast, 0);
    }

    // Estimate using time to the next legal GCD, the following interval and an explicit receive margin.
    public static int DamageSlots(float windowSeconds, float nextGcdSeconds, float intervalSeconds, float margin = 0.20f)
    {
        if (!float.IsFinite(windowSeconds) || !float.IsFinite(nextGcdSeconds) || !float.IsFinite(intervalSeconds) ||
            !float.IsFinite(margin) || windowSeconds is <= 0 or > RepeatSeconds || nextGcdSeconds < 0 ||
            intervalSeconds < 0.5f || margin < 0 || margin > 1)
            return 0;

        var first = windowSeconds - nextGcdSeconds - margin;
        return first < 0 ? 0 : 1 + (int)MathF.Floor(first / intervalSeconds);
    }

    // Longest remaining measured party damage/critical buff; no extrapolation to a future raid window.
    // Status identifiers cover visible effects received by the player, not target debuffs or estimates.
    // Exact received Embolden is 1297 (1239 is the RDM's own magic-only effect);
    // Radiant Finale damage is 2964 (2722 is the bard's playing marker).
    // See pinned XIVAPI Status.csv, 5d45773d35a859bf2ea25c20616554cb508bc5ae.
    public static float SelectObservedPartyBuffSeconds(float best, uint statusId, float remaining)
    {
        if (statusId is not (141 or 786 or 1185 or 1297 or 1822 or 1878 or 2599 or 2703 or 2964 or 3685) ||
            !float.IsFinite(remaining) || remaining is <= 0 or > 60)
            return best;
        return MathF.Max(best, remaining);
    }

    public static bool ShouldReserveCharge(XaiverBurstForecast window, int charges, int maxCharges,
        float? secondsToNextCharge, float maximumHoldSeconds = 5)
    {
        if (window.Phase != XaiverBurstPhase.Preparing || window.SecondsToWindow is not float start ||
            start <= 0 || start > maximumHoldSeconds || !float.IsFinite(maximumHoldSeconds) ||
            charges <= 0 || charges >= maxCharges || secondsToNextCharge is not float next ||
            !float.IsFinite(next) || next < 0)
            return false;
        // If another charge will cap while waiting, take one now instead of stopping recharge.
        return charges + 1 < maxCharges || next > start;
    }
}
