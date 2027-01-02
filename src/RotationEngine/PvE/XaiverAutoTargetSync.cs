namespace XaiverRotation.Engine;

/// <summary>Distinguish a still-visible distant enemy from a confirmed native disappearance.</summary>
public enum XaiverAutoTargetLoss { None, Range, NativeUnavailable, NativeUntargetableAlive }

/// <summary>One opt-in startup pick, then one replacement per positively observed loss of an eligible visible target.</summary>
public struct XaiverAutoTargetSync
{
    private bool automatic;
    private bool startupPending;
    private ulong selectionAtEntry;
    private ulong lastSelected;
    private ulong observedEligible;
    private ulong pendingReplacement;
    private XaiverAutoTargetLoss pendingLoss;

    public bool StartupPending => startupPending;
    public bool Pending => startupPending || pendingReplacement != 0;
    public ulong PreviouslyEligibleSelection => observedEligible;
    public ulong SelectionLossSubject => observedEligible != 0 ? observedEligible : pendingReplacement;
    // A narrower receipt than ordinary replacement: same still-present living
    // native object was temporarily untargetable when the selection disappeared.
    // Death/despawn/ordinary range loss never grant this return allowance.
    public ulong ReturnableNativeLoss => automatic && !startupPending && lastSelected == 0 &&
        pendingLoss == XaiverAutoTargetLoss.NativeUntargetableAlive ? pendingReplacement : 0;
    private static bool NativeLoss(XaiverAutoTargetLoss loss) =>
        loss is XaiverAutoTargetLoss.NativeUnavailable or XaiverAutoTargetLoss.NativeUntargetableAlive;

    public static bool MayResolveWithoutSelection(bool automatic, bool inCombat, bool training, bool timeline,
        bool selectedEligible) =>
        automatic && inCombat && !training && !timeline && !selectedEligible;

    public void ModeChanged(bool automatic, ulong selected, bool allowInitialSelection = true)
    {
        if (XaiverTargetRanking.IsNoTarget(selected)) selected = 0;
        this.automatic = automatic;
        startupPending = automatic && allowInitialSelection;
        selectionAtEntry = lastSelected = selected;
        observedEligible = 0;
        ClearReplacement();
    }

    private void ClearReplacement()
    {
        pendingReplacement = 0;
        pendingLoss = XaiverAutoTargetLoss.None;
    }

    public void ObserveSelected(ulong selected, bool eligible = false, XaiverAutoTargetLoss previousLoss = XaiverAutoTargetLoss.None)
    {
        // Both native lack-of-target representations describe the same state.
        if (XaiverTargetRanking.IsNoTarget(selected)) selected = 0;
        // A new selection or a manual clear before the scan supersedes the initial pick.
        if (startupPending && selected != selectionAtEntry) startupPending = false;
        if (!automatic) return;

        if (selected != lastSelected)
        {
            if (selected != 0)
            {
                // Any new visible selection is the player's choice. If it was valid,
                // it can acquire a later replacement receipt; never overwrite it now.
                ClearReplacement();
                observedEligible = eligible ? selected : 0;
            }
            else
            {
                // Only a positive native unavailable receipt may survive the
                // client clearing the same selection; a pending range-only receipt
                // is cancelled if the player deliberately clears that live enemy.
                var lostNative = NativeLoss(previousLoss) &&
                    (observedEligible == lastSelected || pendingReplacement == lastSelected);
                var existingNative = pendingReplacement == lastSelected &&
                    NativeLoss(pendingLoss);
                if (lastSelected != 0 && (lostNative || existingNative))
                {
                    pendingReplacement = lastSelected;
                    // Preserve a narrow temporary-untargetable receipt on a
                    // client clear, but never upgrade evidence of death/despawn.
                    // The narrow receipt requires the object still visibly
                    // untargetable at the actual clear; if already live again,
                    // a manual clear must not authorize this special return.
                    if (previousLoss == XaiverAutoTargetLoss.NativeUntargetableAlive &&
                        pendingLoss != XaiverAutoTargetLoss.NativeUnavailable)
                        pendingLoss = XaiverAutoTargetLoss.NativeUntargetableAlive;
                    else pendingLoss = XaiverAutoTargetLoss.NativeUnavailable;
                }
                else ClearReplacement();
                observedEligible = 0;
            }
            lastSelected = selected;
            return;
        }

        if (selected == 0)
        {
            // If the formerly living object actually disappears or dies before
            // returning, only ordinary replacement remains authorized.
            if (pendingLoss == XaiverAutoTargetLoss.NativeUntargetableAlive &&
                previousLoss == XaiverAutoTargetLoss.NativeUnavailable)
                pendingLoss = XaiverAutoTargetLoss.NativeUnavailable;
            return;
        }
        if (eligible)
        {
            // Preserve a live eligible target even on entering Auto or if the
            // actor moves back into range before the pending replacement.
            startupPending = false;
            ClearReplacement();
            observedEligible = selected;
        }
        else if (observedEligible == selected && previousLoss != XaiverAutoTargetLoss.None)
        {
            pendingReplacement = selected;
            pendingLoss = previousLoss;
            observedEligible = 0; // Consume the observed loss; never loop after a rejected write.
        }
        else if (pendingReplacement == selected)
        {
            // Require current evidence while the original target remains visibly
            // selected. A later native disappearance can upgrade a range receipt;
            // becoming alive and targetable again must not retain stale native loss.
            if (previousLoss == XaiverAutoTargetLoss.None)
            {
                ClearReplacement();
                observedEligible = selected;
            }
            else if (pendingLoss != XaiverAutoTargetLoss.NativeUnavailable ||
                previousLoss != XaiverAutoTargetLoss.NativeUntargetableAlive)
                pendingLoss = previousLoss;
        }
    }

    public bool TryTakeVisibleSelection(bool inCombat, bool training, bool timeline, ulong chosen, ulong selected)
    {
        if (XaiverTargetRanking.IsNoTarget(selected)) selected = 0;
        // Re-read the visible selection immediately before writing. A changed
        // player selection or unverified clear wins since the last observation;
        // the same selection retains its just-observed receipt.
        if (selected != lastSelected) ObserveSelected(selected);
        if (!Pending || !inCombat || training || timeline || XaiverTargetRanking.IsNoTarget(chosen)) return false;
        startupPending = false;
        ClearReplacement();
        return chosen != selected;
    }
}
