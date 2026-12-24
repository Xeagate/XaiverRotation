namespace XaiverRotation.Engine;

/// <summary>Local mitigation tuning only; it never changes provider configuration or movement.</summary>
public static class XaiverBmrControlPolicy
{
    public static float RaidwideLead(float? value) => Normalize(value, 5f, 5f);
    public static float SelfBusterLead(float? value) => Normalize(value, 3.5f, 3.5f);
    private static float Normalize(float? value, float fallback, float max) =>
        value is float v && float.IsFinite(v) ? Math.Clamp(v, .6f, max) : fallback;

    public static bool InWindow(float? remaining, float lead) =>
        remaining is float seconds && float.IsFinite(seconds) && float.IsFinite(lead) &&
        seconds >= .6f && seconds <= lead && lead is >= .6f and <= 5f;

    // MaxValue is the public provider's "unlimited" sentinel, not a finite cast limit.
    public static float? CastLimit(float? value) =>
        value is float seconds && float.IsFinite(seconds) && seconds is >= 0 and <= 60 ? seconds : null;
    public static int? HintCount(int? value) => value is >= 0 and <= 10000 ? value : null;
}
