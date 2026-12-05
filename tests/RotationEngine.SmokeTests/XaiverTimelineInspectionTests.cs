using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineInspectionTests
{
    internal static void Run()
    {
        var ptl = XaiverTimelinePlan.Parse("""
        {"Anchors":[{"Guid":"a","Name":"開戰","Time":0,"Sync":{"Type":"InCombat"}},
          {"Guid":"b","Name":"讀條","Time":10,"Sync":{"Type":"CastStart","ActionId":601,"WindowBefore":1,"WindowAfter":2}},
          {"Guid":"end","Name":"結束","Time":20}],
          "Entries":[{"StartAnchorGuid":"b","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"同步提示"}}}]}
        """);
        var journal = new XaiverTimelineJournal();
        ptl.Evaluate(11_000, [], journal.Record);
        ptl.Evaluate(11_005, [], journal.Record);
        if (journal.Snapshot().Single(x => x.Label == "讀條") is not { State: XaiverTimelineJournalState.WaitingForAnchor, ObservedAt: null })
            throw new Exception("Each unresolved anchor should report once until its state changes.");
        if (ptl.Evaluate(11_000, [new(601, 10_700)], journal.Record).Count != 1 ||
            journal.Snapshot().Single(x => x.Label == "讀條") is not
                { State: XaiverTimelineJournalState.Synced, PlannedAt: 10_000, ObservedAt: 10_700 })
            throw new Exception("The diagnostic must expose the same observed resync as cue playback.");
        journal.Clear();
        if (ptl.Evaluate(12_001, [], journal.Record).Count != 0 ||
            journal.Snapshot().Single(x => x.Label == "讀條").State != XaiverTimelineJournalState.AnchorMissed)
            throw new Exception("Expired anchor must show missed, never synthetic sync.");

        var playback = new XaiverTimelinePlayback();
        playback.Load(ptl);
        playback.Journal.Record(new("test", "測試", 0, 0, XaiverTimelineJournalState.Synced));
        if (!playback.Arm(new(10, 31, 27), false) || playback.Journal.Snapshot().Count != 0)
            throw new Exception("Each authorized attempt needs its own journal.");
        playback.Stop();
        if (playback.Journal.Snapshot().Single().State != XaiverTimelineJournalState.Cancelled)
            throw new Exception("Stop must preserve the last attempt's result for review.");

        var sequence = new XaiverOpenerSequence();
        sequence.Arm([Item(-3000), Gcd(0, 1), Ability(700, 1)]);
        if (sequence.PendingCount != 3 ||
            sequence.PeekPending(0) is not { Kind: XaiverOpenerActionKind.Item } ||
            sequence.PeekPending(2) is not { Kind: XaiverOpenerActionKind.Ability } ||
            sequence.PeekPending(-1) is not null || sequence.PeekPending(int.MaxValue) is not null ||
            sequence.StepIndex != 0 || sequence.ConfirmedWeaves != 0)
            throw new Exception("Inspecting the queue must not consume a step or alter its timing state.");
        var reasons = new List<XaiverTimelineJournalState>();
        if (sequence.Next(1000, true, 800, null, (_, _, reason, _) => reasons.Add(reason)) is not { Slot: 1, Kind: XaiverOpenerActionKind.Gcd })
            throw new Exception("Observed progress changed the actual action order.");
        sequence.Next(1200, true, 1250, null, (_, _, reason, _) => reasons.Add(reason));
        if (!reasons.Contains(XaiverTimelineJournalState.Expired) ||
            !reasons.Contains(XaiverTimelineJournalState.MissingGcd))
            throw new Exception("Skipped GCD-dependent actions need a reason.");
        if (sequence.PendingCount != 0 || sequence.PeekPending(0) is not null)
            throw new Exception("Skipped or expired steps must disappear from the queue view.");
        sequence.Arm([Gcd(0, 1), Ability(700, 1), Gcd(2500, 2)]);
        sequence.Next(1000, true, 0, null);
        sequence.Accepted();
        sequence.Next(1700, true, 700, null);
        sequence.Accepted();
        if (sequence.PendingCount != 1 || sequence.ConfirmedWeaves != 1 ||
            sequence.PeekPending(0) is not { Slot: 2, Kind: XaiverOpenerActionKind.Gcd })
            throw new Exception("The queue must show the actual remaining action and confirmed weave count.");
        sequence.Stop();
        if (sequence.PendingCount != 0 || sequence.ConfirmedWeaves != 0)
            throw new Exception("Stopping an opener must clear its queue and weave history.");
        var disabled = new HashSet<uint> { 16498 };
        bool Allowed(XaiverOpenerAction step) => !disabled.Contains(step.Row);
        reasons.Clear();
        sequence.Arm([Gcd(0, 1), Ability(700, 1), Gcd(2500, 2)]);
        if (sequence.Next(1_000, true, 0, null, (_, _, reason, _) => reasons.Add(reason), Allowed) is not null ||
            sequence.PendingStep is not { Slot: 2 } ||
            !reasons.SequenceEqual(new[] { XaiverTimelineJournalState.SkillDisabled, XaiverTimelineJournalState.MissingGcd }))
            throw new Exception("Disabling a due GCD must skip it and its dependent weave without cancelling the opener.");
        disabled.Clear();
        if (sequence.Next(3_500, true, 2500, null, allowed: Allowed) is not { Slot: 2 })
            throw new Exception("Re-enabling a future step should let it play without restarting the opener.");
        sequence.Accepted();
        if (sequence.IsActive) throw new Exception("The opener should finish normally after the final eligible step.");

        sequence.Arm([Gcd(0, 1), Ability(700, 1), Gcd(2500, 2)]);
        sequence.Next(1000, true, 0, null);
        sequence.Accepted();
        disabled.Add(2874);
        if (sequence.Next(1_700, true, 700, null, allowed: Allowed) is not null ||
            sequence.ConfirmedWeaves != 0 || sequence.PendingStep is not { Slot: 2 })
            throw new Exception("A disabled weave must not consume a confirmed weave or cancel the remaining plan.");

        var bounded = new XaiverTimelineJournal(2);
        foreach (var i in new[] { "a", "b", "c" }) bounded.Record(new(i, i, 0, 0, XaiverTimelineJournalState.Accepted));
        if (!bounded.Snapshot().Select(x => x.Key).SequenceEqual(new[] { "c", "b" }))
            throw new Exception("Journal cap or ordering changed.");
        CheckImportBoundaries();
        XaiverOpenerSafety176Tests.Run();
        Console.WriteLine("PASS: timed anchor observations, attempt isolation, and skipped action causes.");
    }

    private static void CheckImportBoundaries()
    {
        var ptl = XaiverTimelineDraft.NewPtl().ToJson();
        Reject(ptl.Insert(ptl.IndexOf('{') + 1, "\"meta\": {}, "), "重複");
        Reject(ptl.Replace("\"JobId\": 0", "\"JobId\": -1", StringComparison.Ordinal), "職業 ID");

        const string opener = """
        {"schemaVersion":1,"durationSeconds":5,"Meta":{"JobId":31},"executeOpener":true,
         "countdown":[{"name":"first","secondsRemaining":2,"actionId":2876},
                      {"name":"second","secondsRemaining":3,"actionId":2876}],
         "opener":[{"gcd":"Drill","gcdSeconds":2.5,"actionId":16498,"self":false}]}
        """;
        Reject(opener.Replace("\"self\":false", "\"self\":\"false\"", StringComparison.Ordinal), "布林值");
        Reject(opener.Replace("\"secondsRemaining\":3", "\"secondsRemaining\":2", StringComparison.Ordinal), "同一倒數時間");
        if (XaiverTimelinePlan.Parse(opener).OpenerActions.Count != 3)
            throw new Exception("Valid scoped opener dates and booleans must still parse.");

        var countdownOnly = XaiverTimelinePlan.Parse("""
            {"schemaVersion":1,"durationSeconds":5,
             "countdown":[{"name":"手動爆發藥","secondsRemaining":2}]}
            """);
        var inspectOnly = new XaiverTimelinePlayback();
        inspectOnly.Load(countdownOnly);
        if (countdownOnly.Countdown.Count != 1 || countdownOnly.CanArm ||
            inspectOnly.Arm(new(100, 31, 100), false))
            throw new Exception("Countdown-only drafts must open as notes but never arm an empty playback.");

        var longName = new string('x', 119) + "🙂" + "z";
        var safeLabel = XaiverTimelinePlan.Parse(ptl.Replace("Xaiver 錨點時間軸", longName, StringComparison.Ordinal));
        if (safeLabel.Title.Length != 119 || safeLabel.Title.Any(char.IsSurrogate))
            throw new Exception("Timeline labels must never truncate a Unicode scalar in half.");

        var playback = new XaiverTimelinePlayback();
        var context = new XaiverTimelineContext(100, 31, 100);
        playback.Load(XaiverTimelinePlan.Parse(ptl));
        if (!playback.Arm(context, false)) throw new Exception("Fixture should arm.");
        playback.Observe(context, true, 1000);
        playback.Observe(context, true, 3000);
        playback.Process();
        playback.Process();
        if (playback.Recent.Count != 0 || playback.Journal.Snapshot().Count(x =>
                x.Key.StartsWith("cue:") && x.State == XaiverTimelineJournalState.Expired &&
                x.PlannedAt == 0 && x.ObservedAt == 2000) != 1)
            throw new Exception("Late skipped cues must leave one truthful diagnostic, never be redisplayed.");
    }

    private static void Reject(string source, string expected)
    {
        try { _ = XaiverTimelinePlan.Parse(source); }
        catch (FormatException ex) when (ex.Message.Contains(expected, StringComparison.Ordinal)) { return; }
        throw new Exception($"Timeline should reject invalid data: {expected}.");
    }

    private static XaiverOpenerAction Item(long at) =>
        new(at, at + 900, 100, "爆發藥", XaiverOpenerActionKind.Item, true);
    private static XaiverOpenerAction Gcd(long at, int slot) =>
        new(at, at + 1200, 16498, "鑽頭", XaiverOpenerActionKind.Gcd, false, Slot: slot);
    private static XaiverOpenerAction Ability(long at, int slot) =>
        new(at, at + 600, 2874, "能力", XaiverOpenerActionKind.Ability, false, Slot: slot);
}
