using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuMachinistMedicinePolicyTests
{
    static void Check(bool condition, string reason)
    {
        if (!condition) throw new Exception(reason);
    }

    internal static void Run()
    {
        var p = new XaiverDmuMachinistMedicinePolicy();
        var frame = new XaiverDmuMedicineFrame(true, true, true, XaiverDmuMedicineWindow.Opener, false, 0, 0, 0, 0);
        Check(p.Evaluate(frame) == XaiverDmuMedicineDecision.WaitForWindow, "No opener medicine.");
        frame = frame with { Window = XaiverDmuMedicineWindow.FirstRecurringBurst };
        Check(p.Evaluate(frame with { ScopeVerified = false }) == XaiverDmuMedicineDecision.WaitForEvidence &&
            !p.RecordNativeAcceptance(frame with { LegalFreeWeave = false }, 5), "No unknown route or unavailable weave.");
        Check(p.RecordNativeAcceptance(frame, 5) && p.ConfirmedUses == 0 &&
            !p.RecordNativeAcceptance(frame, 6) && !p.RecordVerifiedRejection(6) &&
            !p.RecordVerifiedReceipt(11, 6), "Acceptance is not confirmation; no duplicate or mismatched receipt.");
        Check(p.RecordVerifiedRejection(5) && !p.RecordNativeAcceptance(frame, 5) && p.RecordNativeAcceptance(frame, 7) &&
            p.RecordVerifiedReceipt(11, 7) && !p.RecordVerifiedReceipt(11) &&
            !p.RecordVerifiedReceipt(10), "Count only a matched new application; reject repeats and older events.");
        Check(p.Evaluate(frame) == XaiverDmuMedicineDecision.WaitForWindow, "Second holds for its own window.");
        frame = frame with { Window = XaiverDmuMedicineWindow.SecondBurst };
        Check(p.RecordNativeAcceptance(frame, 8) && p.RecordVerifiedReceipt(20, 8), "Second window confirms once.");
        frame = frame with { Window = XaiverDmuMedicineWindow.Unknown };
        Check(p.Evaluate(frame with { NativeItemReady = false }) == XaiverDmuMedicineDecision.WaitForNative &&
            p.RecordNativeAcceptance(frame, 9) && p.RecordVerifiedReceipt(30, 9), "Third is on cooldown with native legal weave, not forced to a burst marker.");

        // Projected effective duration is a replay input, not a live aura observation.
        frame = frame with { Window = XaiverDmuMedicineWindow.FinalP5Burst, FinalBurstResourcesFit = true,
            EffectiveMedicineSeconds = 30, AllowedPostDetonationSeconds = 1 };
        foreach (var (earliest, latest, fits, ok) in new (double, double, bool, bool)[]
        {
            (31.290, 31.290, true, false), // original fixed log cast-to-detonation, misses
            (29.324, 29.324, true, true), // alternate measured slot, conditional on weave/aura
            (29.1, 29.9, true, true), (29.8, 30.0, true, false), // latest must be covered
            (28.9, 29.9, true, false), // may expire too late in the earliest case
            (29.324, 29.324, false, false), (29.324, double.NaN, true, false)
        })
        {
            var f = frame with { EarliestDetonationSeconds = earliest, LatestDetonationSeconds = latest, FinalBurstResourcesFit = fits };
            Check((p.Evaluate(f) == XaiverDmuMedicineDecision.Submit) == ok, "Final medicine must cover every plausible detonation without overrunning permitted tail.");
        }

        Check(p.RecordVerifiedReceipt(31) && p.ConfirmedUses == 4 &&
            p.Evaluate(frame) == XaiverDmuMedicineDecision.Complete, "An independently verified manual application counts.");
        p.ResetForConfirmedPullBoundary();
        Check(p.ConfirmedUses == 0 && !p.PendingRequest.HasValue, "A verified pull boundary clears the cursor and pending.");
    }
}
