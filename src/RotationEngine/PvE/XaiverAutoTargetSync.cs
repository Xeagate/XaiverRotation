namespace XaiverRotation.Engine;

public static class XaiverAutoTargetSync
{
    // Apply only a live eligible selection supplied by the combat driver; never clear a user's selection.
    public static bool NeedsHardTarget(bool automatic, bool inCombat, bool training, bool timeline,
        ulong chosen, ulong selected) =>
        automatic && inCombat && !training && !timeline && chosen != 0 && chosen != selected;
}
