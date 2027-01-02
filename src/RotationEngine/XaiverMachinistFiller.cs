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

    // Five 1.5-second Heat Blast/Blazing Shot GCDs displace the next
    // ordinary combo continuation by 7.5 seconds. Only protect a combo
    // which is still reachable at the next actual GCD.
    public static bool ComboWouldExpireDuringHypercharge(float comboSeconds, float nextGcd) =>
        float.IsFinite(comboSeconds) && float.IsFinite(nextGcd) && nextGcd is > 0 and <= 5 &&
        comboSeconds > nextGcd && comboSeconds <= nextGcd + 7.5f + .12f;

    // One Drill charge with room before the next recharge is flexible for one GCD.
    // At 90+ battery, leave this optional reordering to the burst/resource policy.
    public static bool CanSaveExpiringClean(float comboSeconds, float nextGcd, float normalGcd,
        int battery, int drillCharges, float? drillRecharge) =>
        float.IsFinite(comboSeconds) && float.IsFinite(nextGcd) && nextGcd >= 0 &&
        normalGcd is >= 1.5f and <= 3f && comboSeconds > nextGcd &&
        comboSeconds <= nextGcd + normalGcd && battery is >= 0 and <= 80 &&
        drillCharges == 1 && drillRecharge is float recharge && float.IsFinite(recharge) &&
        recharge > nextGcd + normalGcd + .25f;

    // Effective switches include the current timeline's overrides. Missing or mismatched native
    // rows are not proof of an opt-out, and must not turn a temporary failure into a restart.
    public static bool CanRestartAfterRejection(uint root, uint upgrade, uint adjusted,
        bool rootEnabled, bool adjustedEnabled) =>
        root != 0 && (!rootEnabled ||
            (XaiverMachinistActionRows.IsAdjustedFamily(root, upgrade, adjusted) && !adjustedEnabled));
}
