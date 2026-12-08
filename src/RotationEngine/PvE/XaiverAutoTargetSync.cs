namespace XaiverRotation.Engine;

/// <summary>One startup selection, owned by the Auto mode transition rather than each encounter.</summary>
public struct XaiverAutoTargetSync
{
    private ulong selectionAtEntry;
    public bool Pending { get; private set; }

    public static bool MayResolveWithoutSelection(bool automatic, bool inCombat, bool training, bool timeline,
        bool selectedEligible) =>
        automatic && inCombat && !training && !timeline && !selectedEligible;

    public void ModeChanged(bool automatic, ulong selected)
    {
        Pending = automatic;
        selectionAtEntry = selected;
    }

    public void ObserveSelected(ulong selected)
    {
        // A new selection or a manual clear before the scan supersedes the initial pick.
        if (Pending && selected != selectionAtEntry) Pending = false;
    }

    public bool TryTakeInitialSelection(bool inCombat, bool training, bool timeline, ulong chosen, ulong selected)
    {
        ObserveSelected(selected);
        if (!Pending || !inCombat || training || timeline || chosen == 0) return false;
        Pending = false; // Do not retry a rejected write or restart the scan on target death.
        return chosen != selected;
    }
}
