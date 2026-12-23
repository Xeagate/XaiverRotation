using XaiverRotation.Engine;

internal static class XaiverMedicineEvidenceReviewTests
{
    public static void Run()
    {
        var template = XaiverMedicineEvidenceReview.Template();
        var empty = XaiverMedicineEvidenceReview.Evaluate(template);
        Check(template.Records.Length == 126 && empty.Unknown == 126 && empty.Pass == 0 && empty.Fail == 0 &&
            empty.LimitedJobs.Count == 2, "All 21x2x3 rows remain unknown without receipts; two limited jobs explicitly separate.");
        var slot = template.Records[0];
        var observed = slot with { ObservedBurstOrdinal = 1, ApplicationMs = 1_000, DurationMs = 30_000,
            NativeLockReleasedMs = 1_600, NextGcdDueMs = 2_000, CompleteDamageList = true,
            Damage = [new("first", 2_000), new("last", 30_000)], EvidenceReference = "fixture example" };
        var next = observed with { UseNumber = 2, ObservedBurstOrdinal = 4, CompleteDamageList = false };
        var third = observed with { UseNumber = 3, ObservedBurstOrdinal = 7, Damage = [new("missed", 31_000)] };
        var evaluated = XaiverMedicineEvidenceReview.Evaluate(new("observed", [observed, next, third]));
        Check(evaluated.Pass == 1 && evaluated.Fail == 1 && evaluated.Unknown == 124 &&
            evaluated.Windows.Any(w => w.Result == "Fail" && w.Missed.Contains("missed")), "Exact coverage and expiry evidence.");
        Check(XaiverMedicineEvidenceReview.Evaluate(new("synthetic", [observed])).Unknown == 126,
            "Synthetic fixture cannot become a real-world pass.");
        Check(XaiverMedicineEvidenceReview.Evaluate(new("observed", [observed with { EvidenceReference = null }])).Unknown == 126,
            "Missing recording reference cannot pass.");
        Check(XaiverMedicineEvidenceReview.Evaluate(new("observed", [observed with { ObservedBurstOrdinal = 2 }])).Fail == 1,
            "Wrong starting burst must fail.");
        Check(XaiverMedicineEvidenceReview.Evaluate(new("observed", [observed with { NativeLockReleasedMs = null }])).Unknown == 126,
            "Item receipt alone cannot prove no clip.");
        Check(!XaiverBurstMedicineChoice.HasAutomaticTiming(36) && !XaiverBurstMedicineChoice.HasAutomaticTiming(43) &&
            empty.LimitedJobs[36].Contains("月之笛") && empty.LimitedJobs[43].Contains("TP"), "No limited job auto enable.");
        try { XaiverMedicineEvidenceReview.Evaluate(new("observed", [observed, observed])); }
        catch (ArgumentException) { Console.WriteLine("PASS: 126-slot evidence intake rejects duplicates, separates modeled data and validates timing/coverage; limited jobs explicitly blocked."); return; }
        throw new Exception("Duplicate receipt accepted.");
    }
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }
}
