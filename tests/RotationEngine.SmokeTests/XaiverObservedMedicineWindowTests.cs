using XaiverRotation.Engine;

internal static class XaiverObservedMedicineWindowTests
{
    public static void Run()
    {
        foreach (var regular in new[] { true, false })
        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        {
            var policy = new XaiverObservedMedicineWindow();
            policy.Reset(true);
            var actual = regular ? Enumerable.Range(0, 11).Select(i => 4_000L + i * 120_000L).ToArray() :
                new long[] { 4_000, 131_000, 263_000, 400_000, 521_000, 649_000, 780_000, 915_000, 1_040_000, 1_190_000, 1_320_000 };
            var accepted = new List<int>();
            long lastUse = -1_000_000;
            // Irregular true windows, intentionally not aligned to 120-second wall-clock ticks.
            for (long t = 0; t <= actual[^1] + 20_000; t += 1000)
            {
                var start = actual.LastOrDefault(x => x <= t);
                var remaining = start == 0 || t - start >= 20_000 ? 0 : 20 - (t - start) / 1000f;
                policy.Observe(t, remaining, 20);
                var ready = t - lastUse >= 270_000;
                if (!policy.MayAttempt(t, remaining, 20, mode, true, true, ready)) continue;
                if (remaining < 16) throw new Exception("Medicine missed the opening of a real burst.");
                policy.Accepted(); lastUse = t; accepted.Add(policy.Ordinal);
                if (policy.MayAttempt(t, remaining, 20, mode, true, true, true)) throw new Exception("Duplicate medicine in same observed window.");
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[] { 1, 4, 7, 10 } : regular ? new[] { 2, 5, 8, 11 } : new[] { 2, 4, 7, 10 };
            if (!accepted.SequenceEqual(expected)) throw new Exception($"Unexpected medicine windows: {string.Join(',', accepted)}");
        }
        var edge = new XaiverObservedMedicineWindow();
        edge.Reset(false); edge.Observe(0, 0, 20); edge.Observe(1000, 20, 20);
        if (edge.MayAttempt(1000, 20, 20, XaiverMedicineStart.Opening, true, true, true)) throw new Exception("Mid-pull attach must not infer ordinal.");
        edge.Reset(true); edge.Observe(0, 20, 20);
        if (edge.Ordinal != 0) throw new Exception("Pre-existing buff counted as observed.");
        edge.Reset(true); edge.Observe(0, 0, 20); edge.Observe(1000, 20, 20);
        if (edge.MayAttempt(1000, 20, 20, XaiverMedicineStart.Opening, false, true, true) ||
            edge.MayAttempt(1000, 20, 20, XaiverMedicineStart.Opening, true, false, true) ||
            edge.MayAttempt(1000, 20, 20, XaiverMedicineStart.Opening, true, true, false)) throw new Exception("Disabled, unsafe, or unready attempt permitted.");
        edge.Observe(2000, 0, 20); edge.Observe(3000, 18, 20);
        if (edge.Ordinal != 1) throw new Exception("Snapshot flicker counted twice.");
        edge.Observe(20_000, 1, 20);
        if (edge.Ordinal != 0) throw new Exception("Lost observation kept an ambiguous ordinal.");
        Console.WriteLine("PASS: observed burst medicine windows, both start modes, fourth use, no guessed or duplicate windows.");
    }
}
