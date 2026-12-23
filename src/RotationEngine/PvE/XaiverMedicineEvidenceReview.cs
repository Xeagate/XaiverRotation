namespace XaiverRotation.Engine;

/// <summary>A manually imported evidence record. An accepted item request is
/// intentionally not a substitute for the observed potion application.</summary>
public sealed record XaiverMedicineEvidence(uint Job, XaiverMedicineStart Mode, int UseNumber,
    int? ObservedBurstOrdinal = null, long? ApplicationMs = null, int? DurationMs = null,
    long? NativeLockReleasedMs = null, long? NextGcdDueMs = null,
    bool CompleteDamageList = false, XaiverMedicineDamagePoint[]? Damage = null,
    string? EvidenceReference = null);
public sealed record XaiverMedicineEvidenceBook(string SourceKind, XaiverMedicineEvidence[] Records);
public sealed record XaiverMedicineEvidenceVerdict(uint Job, XaiverMedicineStart Mode, int UseNumber,
    int? ObservedBurstOrdinal, string Result, bool? Covered, bool? NoGcdClip, IReadOnlyList<string> Missed);
public sealed record XaiverMedicineEvidenceSummary(string SourceKind, int Pass, int Fail, int Unknown,
    IReadOnlyList<XaiverMedicineEvidenceVerdict> Windows, IReadOnlyDictionary<uint, string> LimitedJobs);

public static class XaiverMedicineEvidenceReview
{
    public static XaiverMedicineEvidenceBook Template() => new("unrecorded",
        XaiverBurstMedicineChoice.JobProfiles.Where(XaiverBurstMedicineChoice.HasAutomaticTiming)
            .SelectMany(job => Enum.GetValues<XaiverMedicineStart>()
                .SelectMany(mode => Enumerable.Range(1, 3).Select(use => new XaiverMedicineEvidence(job, mode, use))))
            .ToArray());

    public static XaiverMedicineEvidenceSummary Evaluate(XaiverMedicineEvidenceBook evidence)
    {
        if (evidence.SourceKind is not ("unrecorded" or "observed" or "synthetic") ||
            evidence.Records is null)
            throw new ArgumentException("Invalid source kind or records.");
        var template = Template();
        var expected = template.Records.ToDictionary(r => (r.Job, r.Mode, r.UseNumber));
        var records = new Dictionary<(uint, XaiverMedicineStart, int), XaiverMedicineEvidence>();
        foreach (var record in evidence.Records)
        {
            var key = (record.Job, record.Mode, record.UseNumber);
            if (!expected.ContainsKey(key) || !records.TryAdd(key, record))
                throw new ArgumentException("Unknown job/mode/use or duplicate record.");
            if (record.ObservedBurstOrdinal is <= 0 || record.DurationMs is <= 0 or > 60000 ||
                record.Damage?.Any(d => string.IsNullOrWhiteSpace(d.Label)) == true)
                throw new ArgumentException("Invalid observed ordinal, duration or damage label.");
        }

        var windows = new List<XaiverMedicineEvidenceVerdict>();
        foreach (var group in template.Records.GroupBy(r => (r.Job, r.Mode)))
        {
            int? previous = null;
            foreach (var slot in group.OrderBy(r => r.UseNumber))
            {
                var r = records.GetValueOrDefault((slot.Job, slot.Mode, slot.UseNumber)) ?? slot;
                var expectedFirst = r.Mode == XaiverMedicineStart.Opening ? 1 : 2;
                bool? ordinal = r.ObservedBurstOrdinal is not int n ? null :
                    r.UseNumber == 1 ? n == expectedFirst :
                    previous is int p ? n > p : null;
                previous = r.ObservedBurstOrdinal;
                var result = XaiverMedicineCoverageAudit.Evaluate(r.ApplicationMs, r.DurationMs,
                    r.NativeLockReleasedMs, r.NextGcdDueMs, r.Damage ?? []);
                var verifiedSource = evidence.SourceKind == "observed" && !string.IsNullOrWhiteSpace(r.EvidenceReference);
                // A proven miss stays a failure even if the full damage list is not present.
                // A pass demands observed evidence, complete list, all points and correct start order.
                string verdict = !verifiedSource ? "Unknown" :
                    ordinal == false || result.CoveredAll == false || result.NoGcdClip == false ? "Fail" :
                    ordinal == true && r.CompleteDamageList && result.CoveredAll == true && result.NoGcdClip == true ? "Pass" : "Unknown";
                windows.Add(new(r.Job, r.Mode, r.UseNumber, r.ObservedBurstOrdinal, verdict,
                    result.CoveredAll, result.NoGcdClip, result.Missed));
            }
        }
        return new(evidence.SourceKind, windows.Count(w => w.Result == "Pass"), windows.Count(w => w.Result == "Fail"),
            windows.Count(w => w.Result == "Unknown"), windows,
            XaiverLimitedJobs.All.ToDictionary(j => j.Row, j => XaiverBurstMedicineChoice.AutomaticTimingBlockReason(j.Row)));
    }
}
