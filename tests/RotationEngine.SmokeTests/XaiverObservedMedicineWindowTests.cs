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
        if (XaiverMedicineEffects.For(30) is not { OnTarget: true, Status: 3849, MinimumLevel: 66 } ||
            XaiverMedicineEffects.For(34) is not { Status: 2959, MinimumLevel: 90, Duration: 30 } ||
            XaiverMedicineEffects.For(41) is not { Status: 3671, MinimumLevel: 90, Duration: 30 })
            throw new Exception("Target debuff / confirmed starter status identity drift.");
        if (!XaiverMedicineEffects.LegalMeleeWeave(20, true, true, 2.05f, 1.9f, 0, false) ||
            XaiverMedicineEffects.LegalMeleeWeave(20, true, true, 2.05f, 1.4f, 0, false) ||
            XaiverMedicineEffects.LegalMeleeWeave(20, true, true, 1.5f, 1.9f, 0, false) ||
            XaiverMedicineEffects.LegalMeleeWeave(41, true, false, 2.5f, 2f, 0, true) ||
            XaiverMedicineEffects.LegalMeleeWeave(22, true, false, 2.5f, 2f, 1, false))
            throw new Exception("Unsafe fast cycle, transform or occupied weave permitted.");
        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        {
            var tank = new XaiverObservedMedicineWindow();
            tank.Reset(true, useEveryOther60: true);
            var events = Enumerable.Range(0, 21).Select(i => 4_000L + i * 60_000L + (i >= 1 ? 7_000 : 0)).ToArray();
            var accepted = new List<int>(); long last = -1_000_000;
            for (long t = 0; t <= events[^1] + 20_000; t += 1000)
            {
                var start = events.LastOrDefault(x => x <= t);
                var left = start == 0 || t - start >= 20_000 ? 0 : 20 - (t - start) / 1000f;
                tank.Observe(t, left, 20);
                if (!tank.MayAttempt(t, left, 20, mode, true, true, t - last >= 270_000)) continue;
                if ((tank.Ordinal & 1) == 0) throw new Exception("Odd 60-second mini-window consumed medicine.");
                accepted.Add(tank.BurstOrdinal); last = t; tank.Accepted();
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[] { 1, 4, 7, 10 } : new[] { 2, 5, 8, 11 };
            if (!accepted.SequenceEqual(expected)) throw new Exception("Actual 60-second pair mode failed.");
        }
        edge.Reset(true, useEveryOther60: true); edge.Observe(0, 0, 20); edge.Observe(1000, 20, 20);
        for (long t = 2000; t <= 111_000; t += 1000) edge.Observe(t, t < 21_000 ? 20 - (t - 1000) / 1000f : t == 111_000 ? 20 : 0, 20);
        if (edge.Ordinal != 0) throw new Exception("Long-held 60-second cycle incorrectly guessed pair parity.");
        // A fresh pull does not establish 60s parity if the first native starter
        // is delayed to what could already be the mini-burst. Use the pull origin
        // only to reject ambiguity, never to schedule a synthetic burst.
        edge.Reset(true, useEveryOther60: true, observedEncounterStartedAt: 100_000);
        for (long t = 100_000; t <= 131_000; t += 1000)
            edge.Observe(t, 0, 20);
        if (edge.MayPrepareSelectedWindow(131_000, XaiverMedicineStart.Opening, true, true))
            throw new Exception("Late first 60s selection must not establish pair parity.");
        edge.Observe(132_000, 20, 20);
        if (edge.Ordinal != 0) throw new Exception("Ambiguous first paired effect accepted.");
        edge.Reset(true, useEveryOther60: true, observedEncounterStartedAt: 200_000);
        edge.Observe(200_000, 0, 20);
        edge.Observe(201_000, 0, 20);
        if (!edge.MayPrepareSelectedWindow(201_000, XaiverMedicineStart.Opening, true, true))
            throw new Exception("Fresh opening paired starter rejected.");
        edge.Observe(202_000, 20, 20);
        if (edge.BurstOrdinal != 1) throw new Exception("Valid first paired effect lost.");
        // A 120s uncharged cooldown receipt is observable; Ley Lines charge use alone is not.
        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        {
            var receipt = new XaiverObservedMedicineWindow(); receipt.Reset(true);
            var actual = Enumerable.Range(0, 11).Select(i => 4000L + i * 126_000L).ToArray();
            var accepted = new List<int>(); long last = -1_000_000;
            for (long t = 0; t <= actual[^1] + 20_000; t += 1000)
            {
                var start = actual.LastOrDefault(x => x <= t);
                var active = start != 0 && t - start < 120_000;
                var signal = receipt.ObserveNativeRecast(t, active, active ? 120 : 0, active ? (t - start)/1000f : 0);
                if (!receipt.MayAttempt(t, signal, 20, mode, true, true, t - last >= 270_000)) continue;
                accepted.Add(receipt.Ordinal); last = t; receipt.Accepted();
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[] { 1, 4, 7, 10 } : new[] { 2, 5, 8, 11 };
            if (!accepted.SequenceEqual(expected)) throw new Exception("Native 120s recast receipt timing failed.");
        }
        edge.Reset(true); edge.ObserveNativeRecast(0, true, 120, 90);
        if (edge.Ordinal != 0) throw new Exception("Running cooldown on attach miscounted.");
        edge.Reset(true); edge.ObserveNativeRecast(0, false, 0, 0); edge.ObserveNativeRecast(1000, true, 120, 0);
        edge.ObserveNativeRecast(2000, false, 0, 0);
        if (edge.Ordinal != 0) throw new Exception("Cooldown vanished prematurely; ordinal must fail closed.");
        if (!XaiverHealerLivePolicy.MayUseMedicine(true, false, false, false, false, new[] { (90u,100u), (99u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, false, false, false, false, new[] { (100u,100u), (0u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, false, false, false, false, new[] { (89u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, true, false, false, false, new[] { (100u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, false, true, false, false, new[] { (100u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, false, false, true, false, new[] { (100u,100u) }) ||
            XaiverHealerLivePolicy.MayUseMedicine(true, false, false, false, true, new[] { (100u,100u) }))
            throw new Exception("Healer medicine must yield to triage/unknown HP/utility.");
        edge.Reset(true, useEveryOther60: true); edge.ObserveNativeRecast(0, false, 0, 0);
        if (!edge.MayPrepareHealerWindow(0, XaiverMedicineStart.Opening, true, true) ||
            edge.MayPrepareHealerWindow(0, XaiverMedicineStart.SecondBurst, true, true))
            throw new Exception("Sage first 60s pair selection failed.");
        edge.AcceptedPreparation();
        if (edge.MayPrepareHealerWindow(0, XaiverMedicineStart.Opening, true, true))
            throw new Exception("Healer starter prep duplicated.");
        // MCH's previous real Wildfire permits the next native-ready pair, not a pull timer.
        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        {
            var paired = new XaiverObservedMedicineWindow();
            paired.Reset(true);
            var accepted = new List<int>();
            long lastUse = -1_000_000;
            var observed = Enumerable.Range(0, 11).Select(i => 6_000L + i * 120_000L + (i >= 1 ? 12_000 : 0)).ToArray();
            for (long t = 0; t <= observed[^1] + 10_000; t += 1000)
            {
                var start = observed.LastOrDefault(x => x <= t);
                var remaining = start == 0 || t - start >= 10_000 ? 0 : 10 - (t - start) / 1000f;
                paired.Observe(t, remaining, 10);
                var nativePair = observed.Contains(t + 1000);
                if (!paired.MayPreparePairedWindow(t, mode, nativePair, true) || t - lastUse < 270_000) continue;
                accepted.Add(paired.Ordinal + 1);
                paired.AcceptedPreparation(); lastUse = t;
                if (paired.MayPreparePairedWindow(t, mode, true, true)) throw new Exception("Duplicate pre-Wildfire potion.");
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[] { 1, 4, 7, 10 } : new[] { 2, 5, 8, 11 };
            if (!accepted.SequenceEqual(expected)) throw new Exception("Pre-Wildfire ordinal alignment failed.");
        }
        edge.Reset(true); edge.Observe(0, 0, 10);
        if (edge.MayPreparePairedWindow(0, XaiverMedicineStart.SecondBurst, true, true) ||
            edge.MayPreparePairedWindow(0, XaiverMedicineStart.Opening, false, true) ||
            edge.MayPreparePairedWindow(0, XaiverMedicineStart.Opening, true, false)) throw new Exception("Unconfirmed/unsafe preparation.");
        Console.WriteLine("PASS: observed burst medicine windows, both start modes, pre-Wildfire pair, fourth use, no guessed or duplicate windows.");
    }
}
