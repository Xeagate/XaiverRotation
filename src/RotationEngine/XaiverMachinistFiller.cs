namespace XaiverRotation.Engine;

public enum XaiverMachinistFillerStep { Split, Slug, Clean }

/// <summary>Normal single-target filler only. The native combo is the sole source of progress.</summary>
public static class XaiverMachinistFiller
{
    public static XaiverMachinistFillerStep Next(int level, float seconds, uint previous,
        uint split, uint heatedSplit, uint slug, uint heatedSlug)
    {
        if (!float.IsFinite(seconds) || seconds <= 0 || previous == 0)
            return XaiverMachinistFillerStep.Split;
        if (level >= 26 && (previous == slug || previous == heatedSlug))
            return XaiverMachinistFillerStep.Clean;
        if (level >= 2 && (previous == split || previous == heatedSplit))
            return XaiverMachinistFillerStep.Slug;
        return XaiverMachinistFillerStep.Split;
    }

    // Effective switches include the current timeline's overrides. Missing or mismatched native
    // rows are not proof of an opt-out, and must not turn a temporary failure into a restart.
    public static bool CanRestartAfterRejection(uint root, uint upgrade, uint adjusted,
        bool rootEnabled, bool adjustedEnabled) =>
        root != 0 && (!rootEnabled ||
            (XaiverMachinistActionRows.IsAdjustedFamily(root, upgrade, adjusted) && !adjustedEnabled));
}
