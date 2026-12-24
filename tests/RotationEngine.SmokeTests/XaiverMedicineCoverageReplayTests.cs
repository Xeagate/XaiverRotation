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
                // Legacy DNC's Technical Finish is a damage GCD after dance steps; this
                // hypothetical post-effect dispatch is checked as a miss, not allowed live timing.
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

        CheckDancerTechnicalPreparation();
        CheckExplicitControlsAndNoLateDispatch();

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

    private static void CheckDancerTechnicalPreparation()
    {
        var ready = new HashSet<XaiverDancerAction>
        {
            XaiverDancerAction.TechnicalStep, XaiverDancerAction.StandardStep, XaiverDancerAction.SingleCombo
        };
        XaiverDancerAction Select(XaiverDancerTiming timing, IReadOnlySet<XaiverDancerAction> nativeReady) =>
            XaiverRangedRotation.EvaluateDancer(true, true, false, true, false, false,
                0, 0, false, XaiverDancerAction.None, nativeReady, allowTechnicalStep: true, timing: timing).Gcd;
        var selected = Select(new(), ready);
        bool Prepare(XaiverDancerAction action = XaiverDancerAction.TechnicalStep,
            uint row = 15998, bool native = true, bool dance = false, bool improv = false,
            bool gcd = false, bool shortCycle = false, int weaves = 0, float remaining = 2.4f,
            bool boundary = false) =>
            XaiverRangedAutoPolicy.MayPrepareDancerTechnicalMedicine(action, row, native, dance, improv,
                gcd, shortCycle, weaves, remaining, boundary);
        if (!Prepare(selected) ||
            Prepare(Select(new(StandardFinishMissingBeforeBurst:true), ready)) ||
            Prepare(Select(new(TechnicalStepApproaching: true), new HashSet<XaiverDancerAction>
                { XaiverDancerAction.SingleCombo })) ||
            Prepare(native: false) || Prepare(dance: true) || Prepare(improv: true) ||
            Prepare(gcd: true) || Prepare(shortCycle: true) || Prepare(weaves: 1) ||
            Prepare(remaining: 1.849f) || Prepare(remaining: 2.501f) || Prepare(remaining: float.NaN) ||
            Prepare(row: 16196) || Prepare(boundary: true))
            throw new Exception("DNC preparation must use exactly selected native-ready Step in a complete ordinary weave.");

        float? Native(uint row = 15998, bool readyOutsideRecast = true, int primary = 19,
            int additional = 57, bool? primaryActive = false, bool? sharedActive = true,
            float total = 2.5f, float elapsed = .1f) =>
            XaiverRangedAutoPolicy.ReadDancerTechnicalPreparationWindow(row, readyOutsideRecast,
                primary, additional, primaryActive, sharedActive, total, elapsed);
        if (Native() is not float liveRemaining || !Prepare(selected, remaining: liveRemaining) ||
            Native(row: 16196) is not null || Native(readyOutsideRecast: false) is not null ||
            Native(primaryActive: true) is not null || Native(primaryActive: null) is not null ||
            Native(sharedActive: false) is not null || Native(sharedActive: null) is not null ||
            Native(primary: 57) is not null || Native(additional: -1) is not null ||
            Native(total: 1.5f) is not null || Native(elapsed: float.NaN) is not null ||
            Native(elapsed: .7f) is not float lateRemaining || Prepare(selected, remaining: lateRemaining))
            throw new Exception("DNC's exact native bridge must require an independently ready Step with an actual ordinary shared weave.");

        foreach (var mode in new[] { XaiverMedicineStart.Opening, XaiverMedicineStart.SecondBurst })
        foreach (var cooldown in new[] { 270_000, 300_000 })
        {
            var window = new XaiverObservedMedicineWindow();
            window.Reset(true);
            var accepted = new List<int>();
            long last = -1_000_000;
            for (long t = 0; t <= 1_000_000; t += 100)
            {
                // Synthetic 2.4s ordinary GCD; conservatively budget a 7.5s
                // dance from Step start to Finish. Delay is illustrative, not a real trace.
                long first = 10000, period = 120000;
                var nearest = t < first ? first : first + ((t-first)/period)*period;
                var finish = nearest + 9900;
                var remainingBuff = t >= finish && t < finish+20000 ? (finish+20000-t)/1000f : 0;
                window.Observe(t, remainingBuff, 20);
                if (t - last < cooldown || t != nearest || accepted.Count == 3) continue;
                if (!window.MayPrepareSelectedWindow(t, mode, Prepare(selected), true)) continue;
                var ordinal = window.BurstOrdinal + 1;
                window.AcceptedPreparation();
                last = t;
                accepted.Add(ordinal);
                var full = XaiverMedicineCoverageAudit.Evaluate(t+1000, 30000,
                    t+1600, t+2400, [new("Technical Finish", finish), new("last modeled hit",finish+19000)]);
                if (full.CoveredAll != true || full.NoGcdClip != true)
                    throw new Exception("DNC's modeled pre-Step item should cover the Finish and tail without clipping in this fixture.");
            }
            var expected = mode == XaiverMedicineStart.Opening ? new[]{1,4,7} : new[]{2,5,8};
            if (!accepted.SequenceEqual(expected))
                throw new Exception($"DNC prepared window ordinal mismatch: {string.Join(',', accepted)}");
        }
        // A delayed finish (e.g. untargetable enemy) may exceed the item duration.
        // No coverage claim is made without actual damage timestamps.
        var delayed = XaiverMedicineCoverageAudit.Evaluate(1000, 30000, 1600, 2400,
            [new("delayed Technical Finish", 20000), new("late hit",39000)]);
        if (delayed.CoveredAll != false)
            throw new Exception("DNC preparation cannot guarantee coverage after delayed steps/target loss.");
        var unknown = XaiverMedicineCoverageAudit.Evaluate(1000, 30000, null, null,
            [new("unobserved Technical Finish", null)]);
        if (unknown.CoveredAll is not null || unknown.NoGcdClip is not null)
            throw new Exception("Missing native finish and animation receipts cannot certify DNC coverage.");
        Console.WriteLine("PASS: DNC exact Technical Step selection, pre-dance weave gates, first three modeled preparations in both modes, and delayed/unknown Finish boundaries.");
    }

    private static void CheckExplicitControlsAndNoLateDispatch()
    {
        var jobs = XaiverBurstMedicineChoice.JobProfiles.Where(XaiverBurstMedicineChoice.HasAutomaticTiming).ToArray();
        foreach (var job in jobs)
        {
            var mayPost = XaiverMedicineEffects.MayUseAfterObservedStarter(job);
            if (mayPost) throw new Exception($"Post-starter fallback mismatch for job {job}.");
            foreach (var burstOn in new[] { false, true })
            foreach (var potionOn in new[] { false, true })
            {
                var option = XaiverJobCombatOptions.SetBurstEnabled(job, default, burstOn);
                if (XaiverBurstMedicineChoice.AllowsAutomatic(job, option, potionOn) != (burstOn && potionOn))
                    throw new Exception($"Independent 120/potion gate mismatch for job {job}.");
            }
        }
        if (XaiverMedicineEffects.MayUseAfterObservedStarter(0) ||
            XaiverMedicineEffects.MayUseAfterObservedStarter(36) ||
            XaiverMedicineEffects.MayUseAfterObservedStarter(43))
            throw new Exception("Unknown and limited jobs must not gain post-starter permission.");

        // In each of the two requested initial modes, a missed legal preparation
        // is never repaired by an item consumed after an observed burst starter.
        // A future real, native-ready 120s window can still prepare.
        foreach (var job in jobs)
        foreach (var mode in Enum.GetValues<XaiverMedicineStart>())
        {
            var effect = XaiverMedicineEffects.For(job);
            var everyOther60 = effect?.EveryOther60 == true;
            var duration = effect?.Duration ?? 10f;
            var tracker = new XaiverObservedMedicineWindow();
            tracker.Reset(true, everyOther60);
            var stride = everyOther60 ? 60_000L : 120_000L;
            var requested = mode == XaiverMedicineStart.Opening ? 1 : 2;
            var rawRequested = everyOther60 ? 2 * requested - 1 : requested;
            var nextRaw = rawRequested + (everyOther60 ? 2 : 1);
            var accepted = new List<int>();
            for (long t = 0; t <= 10_000 + (nextRaw - 1) * stride; t += 1000)
            {
                var start = t < 10_000 ? 0 : 10_000 + ((t - 10_000) / stride) * stride;
                var raw = start == 0 ? 0 : (int)((start - 10_000) / stride + 1);
                var left = start == 0 || t - start >= duration * 1000 ? 0 : duration - (t - start) / 1000f;
                tracker.Observe(t, left, duration);
                // Model a legal, native-selected first weave only on the following
                // target 120s cycle. Before then, the generic receipt would permit
                // a late action but the known damage starter gate prohibits it.
                var nativeNext = t == 10_000 + (nextRaw - 1) * stride - 1_000;
                var prepare = XaiverBurstMedicineChoice.AllowsAutomatic(job, default, true) &&
                    (job == 31 ? tracker.MayPreparePairedWindow(t, mode, nativeNext, true) :
                        tracker.MayPrepareSelectedWindow(t, mode, nativeNext, true));
                var post = XaiverMedicineEffects.MayUseAfterObservedStarter(job) &&
                    tracker.MayAttempt(t, left, duration, mode, true, true, true);
                if (post) throw new Exception($"Job {job} permitted a post-hit item in raw window {raw}.");
                if (!prepare) continue;
                accepted.Add(everyOther60 ? (tracker.Ordinal + 2) / 2 : tracker.Ordinal + 1);
                tracker.AcceptedPreparation();
            }
            if (!accepted.SequenceEqual(new[] { requested + 1 }))
                throw new Exception($"Job {job} missed-window recovery was not the following true 120s selection.");
        }
        Console.WriteLine("PASS: 21 jobs x 4 independent switch states (84 gate cases), 21 jobs x 2 modes (42 missed-window scenarios); no generic post-receipt fallback, next exact 120s preparation preserved.");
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
