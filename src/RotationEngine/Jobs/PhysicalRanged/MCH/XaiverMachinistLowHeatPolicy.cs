namespace XaiverRotation.Engine;

/// <summary>At 30–34 Hypercharge boosts ordinary single-target weaponskills only.
/// Do not widen the normal overheat-shot or Wildfire policy.</summary>
public static class XaiverMachinistLowHeatPolicy
{
    public const uint Row = 17209, Quest = 67233, Split = 2866, Slug = 2868, Clean = 2873, Hot = 2872;
    public static bool Eligible(int level, int heat, bool area, bool overheated, bool unexpectedFreeHeat,
        bool reassembled, bool pending, float cycle, float remaining, int used, float animationLock) =>
        level is >= 30 and < 35 && heat is >= 50 and <= 100 && !area && !overheated &&
        !unexpectedFreeHeat && !reassembled && !pending &&
        float.IsFinite(cycle) && cycle is >= 1.5f and <= 3.5f &&
        float.IsFinite(remaining) && remaining > 0 && remaining <= cycle &&
        // The next ordinary GCD fits comfortably inside the genuine 10-second buff.
        remaining < 10f - XaiverWeaveBudget.DefaultAbilityLockSeconds &&
        XaiverWeaveBudget.CanWeave(used, remaining, XaiverWeaveBudget.IsShortCycle(cycle), animationLock);

    public static uint NextCombo(int level, float timer, uint previous, float remaining)
    {
        if (level is < 30 or >= 35 || !float.IsFinite(timer) || timer < 0 ||
            !float.IsFinite(remaining) || remaining <= 0 ||
            timer > 0 && previous is not (Split or Slug or Clean)) return 0;
        // A combo that cannot be proved to survive until the next real GCD is
        // ambiguous near its expiry. Leave spending until the next legal sample.
        if (timer > 0 && timer <= remaining + .25f) return 0;
        return XaiverMachinistFiller.Next(level, timer, previous, Split, 0, Slug, 0) switch
        {
            XaiverMachinistFillerStep.Slug => Slug,
            XaiverMachinistFillerStep.Clean => Clean,
            _ => Split
        };
    }
}
