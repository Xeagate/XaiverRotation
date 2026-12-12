namespace XaiverRotation.Engine;

public enum XaiverDmuMedicineWindow { Unknown, Opener, FirstRecurringBurst, SecondBurst, FinalP5Burst }

public enum XaiverDmuMedicineDecision
{
    WaitForEvidence, WaitForNative, WaitForReceipt, WaitForWindow, WaitForCoverage, Complete, Submit
}

// Off by construction: no live adapter supplies an authoritative route/window or item receipt yet.
public readonly record struct XaiverDmuMedicineFrame(
    bool ScopeVerified, bool NativeItemReady, bool LegalFreeWeave, XaiverDmuMedicineWindow Window,
    bool FinalBurstResourcesFit, double EffectiveMedicineSeconds,
    double EarliestDetonationSeconds, double LatestDetonationSeconds, double AllowedPostDetonationSeconds);

public sealed class XaiverDmuMachinistMedicinePolicy
{
    public int ConfirmedUses { get; private set; }
    public ulong? PendingRequest { get; private set; }
    private ulong lastReceipt, lastRequest;

    public void ResetForConfirmedPullBoundary()
    {
        ConfirmedUses = 0;
        PendingRequest = null;
        lastReceipt = lastRequest = 0;
    }

    public XaiverDmuMedicineDecision Evaluate(in XaiverDmuMedicineFrame frame)
    {
        if (!frame.ScopeVerified) return XaiverDmuMedicineDecision.WaitForEvidence;
        if (PendingRequest.HasValue) return XaiverDmuMedicineDecision.WaitForReceipt;
        if (ConfirmedUses >= 4) return XaiverDmuMedicineDecision.Complete;
        if (!frame.NativeItemReady || !frame.LegalFreeWeave) return XaiverDmuMedicineDecision.WaitForNative;
        // The caller attests windows from observed encounter and own burst evidence.
        // Third is intentionally on cooldown and does not depend on a burst receipt.
        return ConfirmedUses switch
        {
            0 when frame.Window == XaiverDmuMedicineWindow.FirstRecurringBurst => XaiverDmuMedicineDecision.Submit,
            1 when frame.Window == XaiverDmuMedicineWindow.SecondBurst => XaiverDmuMedicineDecision.Submit,
            2 => XaiverDmuMedicineDecision.Submit,
            3 when frame.Window == XaiverDmuMedicineWindow.FinalP5Burst => FitsFinalBurst(frame)
                ? XaiverDmuMedicineDecision.Submit : XaiverDmuMedicineDecision.WaitForCoverage,
            _ => XaiverDmuMedicineDecision.WaitForWindow
        };
    }

    // Call only after native submit returned acceptance. Never clear based on timeout,
    // cooldown readiness, or a local death; none proves that an accepted item failed.
    public bool RecordNativeAcceptance(in XaiverDmuMedicineFrame frame, ulong request)
    {
        if (request <= lastRequest || Evaluate(frame) != XaiverDmuMedicineDecision.Submit) return false;
        lastRequest = request;
        PendingRequest = request;
        return true;
    }

    public bool RecordVerifiedRejection(ulong request)
    {
        if (PendingRequest != request) return false;
        PendingRequest = null;
        return true;
    }

    // A distinct confirmed self-application counts, including a player action.
    // While a native request is pending, require its authoritative correlation.
    public bool RecordVerifiedReceipt(ulong sequence, ulong? associatedRequest = null)
    {
        if (sequence == 0 || sequence <= lastReceipt ||
            (PendingRequest.HasValue && associatedRequest != PendingRequest) ||
            (!PendingRequest.HasValue && associatedRequest.HasValue)) return false;
        lastReceipt = sequence;
        if (ConfirmedUses < 4) ConfirmedUses++;
        PendingRequest = null;
        return true;
    }

    private static bool FitsFinalBurst(in XaiverDmuMedicineFrame f) =>
        f.FinalBurstResourcesFit &&
        double.IsFinite(f.EffectiveMedicineSeconds) && f.EffectiveMedicineSeconds > 0 &&
        double.IsFinite(f.EarliestDetonationSeconds) && f.EarliestDetonationSeconds > 0 &&
        double.IsFinite(f.LatestDetonationSeconds) && f.LatestDetonationSeconds >= f.EarliestDetonationSeconds &&
        double.IsFinite(f.AllowedPostDetonationSeconds) && f.AllowedPostDetonationSeconds > 0 &&
        f.EffectiveMedicineSeconds > f.LatestDetonationSeconds &&
        f.EffectiveMedicineSeconds - f.EarliestDetonationSeconds <= f.AllowedPostDetonationSeconds;
}
