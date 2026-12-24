namespace XaiverRotation.Engine;

/// <summary>Saved non-burst Esprit preference; invalid/old data preserves the original automatic threshold.</summary>
public static class XaiverDancerSaberPolicy
{
    public static int Normalize(int configured) =>
        configured is >= 50 and <= 90 && configured % 5 == 0 ? configured : 0;

    public static int Threshold(int configured, bool burstWindow, bool spendResources) =>
        burstWindow || spendResources ? 50 : Normalize(configured) is 0 ? 80 : configured;
}
