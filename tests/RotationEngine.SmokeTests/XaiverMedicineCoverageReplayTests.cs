using System.Text.Json;
using XaiverRotation.Engine;

internal static class XaiverMedicineCoverageReplayTests
{
    public static void Run()
    {
        int cases = 0, full = 0, misses = 0;
        foreach (var job in XaiverBurstMedicineChoice.JobProfiles.Where(XaiverBurstMedicineChoice.HasAutomaticTiming))
        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        foreach (var cooldown in new[] { 270_000, 300_000 }) // client readiness scenarios, not a live cooldown measurement
        foreach (var shifted in new[] { false, true })
        {
            var effect = XaiverMedicineEffects.For(job);
            var everyOther = effect?.EveryOther60 == true;
            var policy = new XaiverObservedMedicineWindow(); policy.Reset(true, everyOther);
            var rawPeriod = everyOther ? 60_000 : 120_000;
            var rawCount = everyOther ? 21 : 11;
            var duration = effect?.Duration ?? 10f;
            // Controlled, synthetic native event stream. The delayed run shifts every later real event,
            // not the decision clock; no claimed FFXIV damage trace or exact live animation lock.
            var actual = Enumerable.Range(0, rawCount).Select(i => 8_000L + i * rawPeriod + (shifted && i > 0 ? 8_000L : 0)).ToArray();
            var accepted = new List<int>();
            long last = -1_000_000L;
            for (long t = 0; t <= actual[^1] + 30_000L && accepted.Count < 3; t += 1000)
            {
                var start = actual.LastOrDefault(x => x <= t);
                // Sample the native ready boundary before the action receipt. If the
                // fixture jumps directly from an active cooldown to elapsed zero,
                // the real policy correctly rejects that ambiguous observation.
                var recast = start != 0 && t > start && t - start < rawPeriod;
                var left = start == 0 || t - start >= duration * 1000 ? 0 : duration - (t - start)/1000f;
                if (effect?.RecastReceipt == true)
                    left = policy.ObserveNativeRecast(t, recast, recast ? rawPeriod / 1000f : 0, recast ? (t-start)/1000f : 0, duration);
                else policy.Observe(t, left, duration);
                if (t - last < cooldown) continue;
                // All but DNC have an exact ready, selected starter candidate in an ordinary weave in this fixture.
                // DNC's Technical Finish is a GCD after dance steps; post-effect only is deliberately checked as a miss.
                var ready = job != 38 && actual.Contains(t + 3000L);
                var prepare = job == 31 ? policy.MayPreparePairedWindow(t, mode, ready, true) :
                    policy.MayPrepareSelectedWindow(t, mode, ready, true);
                var post = job == 38 && left > 0 && policy.MayAttempt(t, left, duration, mode, true, true, true);
                if (!prepare && !post) continue;
                var onset = prepare ? t + 3000L : start;
                var ordinal = prepare ? everyOther ? (policy.Ordinal + 2) / 2 : policy.Ordinal + 1 : policy.BurstOrdinal;
                if (prepare) policy.AcceptedPreparation(); else policy.Accepted();
                last = t; accepted.Add(ordinal);
                // Scenario: applied 1s after acceptance, next GCD 2s after; hypothetical 1.6s lock.
                // For SAM/VPR readiness is not damage duration, so a modelled 20s burst is explicitly assumed.
                var lastDamage = onset + (long)(Math.Min(duration, 20f)-1) * 1000L;
                var result = XaiverMedicineCoverageAudit.Evaluate(t + 1000, 30_000, t + 1600, t + 2000,
                    [new("first modeled damage", onset), new("last modeled damage", lastDamage)]);
                if (result.NoGcdClip != true || result.CoveredAll != (job != 38))
                    throw new Exception($"Coverage replay contradicts modeled timing for job {job}.");
                if (result.CoveredAll == true) full++; else misses++;
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[] { 1, 4, 7 } : new[] { 2, 5, 8 };
            if (!accepted.SequenceEqual(expected)) throw new Exception($"Job {job}: first three modeled windows {string.Join(',', accepted)} do not match {string.Join(',', expected)}");
            cases++;
        }
        if (cases != 168 || full != 480 || misses != 24)
            throw new Exception($"Unexpected modeled count {cases}/{full}/{misses}.");

        // Source-authored MCH sample: verify timestamps as written, not as a player recording.
        var path = FindRepoFile("docs/examples/timeline/xaiver-mch-level100-auto-opener.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var countdown = root.GetProperty("countdown").EnumerateArray().Single(x => x.TryGetProperty("itemId", out _));
        if (countdown.GetProperty("itemId").GetUInt32() != 49235 || !countdown.GetProperty("hq").GetBoolean())
            throw new Exception("Expected authored Grade 4 dexterity HQ sample.");
        var acceptAt = -(long)(countdown.GetProperty("secondsRemaining").GetDouble()*1000);
        long gcdAt = 0;
        var listedCore = new List<XaiverMedicineDamagePoint>();
        int gcds = 0;
        foreach (var gcd in root.GetProperty("opener").EnumerateArray())
        {
            if (++gcds > 11) break; // explicit planned primary 11 GCD damage sequence; pet hit/finisher receipt not provided
            listedCore.Add(new(gcd.GetProperty("gcd").GetString()!, gcdAt));
            gcdAt += (long)(gcd.GetProperty("gcdSeconds").GetDouble()*1000);
        }
        var authoredPrepull = XaiverMedicineCoverageAudit.Evaluate(acceptAt+1000, 30_000, acceptAt+1600, 0, listedCore);
        if (authoredPrepull.CoveredAll != true || authoredPrepull.NoGcdClip != true || authoredPrepull.VerifiedPoints != 11)
            throw new Exception("Authored MCH countdown scenario did not cover its listed sequence.");
        var midOpener = XaiverMedicineCoverageAudit.Evaluate(8000, 30_000, null, null, listedCore);
        if (midOpener.CoveredAll != false || midOpener.Missed.Count < 3 || midOpener.NoGcdClip is not null)
            throw new Exception("Late potion incorrectly covered earlier MCH tools.");
        var incomplete = XaiverMedicineCoverageAudit.Evaluate(null, 30_000, null, null, listedCore);
        if (incomplete.CoveredAll is not null || incomplete.NoGcdClip is not null) throw new Exception("Missing native receipts treated as verified.");
        var unobservedPet = XaiverMedicineCoverageAudit.Evaluate(-1000, 30_000, null, null,
            listedCore.Append(new XaiverMedicineDamagePoint("Queen finisher", null)));
        if (unobservedPet.CoveredAll is not null) throw new Exception("Unobserved Queen finisher was asserted covered.");
        var boundary = XaiverMedicineCoverageAudit.Evaluate(0, 30_000, 2100, 2000, [new("expiration", 30_000)]);
        if (boundary.CoveredAll != false || boundary.NoGcdClip != false) throw new Exception("Expiry and animation clipping boundary failed.");
        Console.WriteLine($"PASS: {cases} per-job modeled timing scenarios (first three, both starts, two cooldown assumptions, actual event drift) / {full} modeled covered windows / {misses} explicit DNC post-Finish misses; authored MCH sequence and unknown receipt boundaries.");
    }

    private static string FindRepoFile(string path)
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, path);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException(path);
    }
}
