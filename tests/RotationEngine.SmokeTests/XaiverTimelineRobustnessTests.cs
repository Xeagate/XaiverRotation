using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineRobustnessTests
{
    private const string Hint = """{"Type":"Action","Action":{"Type":"ShowHint","Text":"提示"}}""";
    private const string Late = """{"Type":"Action","Action":{"Type":"ShowHint","Text":"不可到達"}}""";
    private static string Tree(string children, string head = "") =>
        $$$"""{ {{{head}}}"Root":{"Type":"serial","Children":[{{{children}}}]}}""";
    private static string Parallel(string children) =>
        $$$"""{"Root":{"Type":"parallel","Children":[{{{children}}}]}}""";
    private static string Anchors(string middle, string entries) =>
        $$$"""
        {"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
            {{{middle}}}
            {"Guid":"end","Time":20,"IsEndAnchor":true}],"Entries":[{{{entries}}}]}
        """;
    private static string Entry(string anchor, string group) =>
        $$"""{"StartAnchorGuid":"{{anchor}}","Offset":0,"EntryGroup":{{group}}}""";

    internal static void Run()
    {
        var failures = new List<string>();
        void Check(string name, Action run)
        {
            try { run(); }
            catch (Exception ex) { failures.Add($"{name}: {ex.Message}"); }
        }

        Check("meta primitive cannot erase scope", () => Reject(Tree(Hint, """ "Meta":[], """), "Meta"));
        Check("legacy job alias cannot resolve to wildcard on typo",
            () => Reject(Tree(Hint, """ "Meta":{"Job":"Machinest"}, """), "職業"));
        Check("conflicting job identity", () => Reject(Tree(Hint, """ "Meta":{"Job":38,"JobId":31}, """), "職業"));
        Check("non-boolean Enabled cannot restore a disabled node",
            () => Reject(Tree("""{"Type":"Action","Enabled":"false","Action":{"Type":"Hint"}}"""), "Enabled"));
        Check("disabled setting cannot alter Bard song length", () =>
        {
            var p = XaiverTimelinePlan.Parse(Parallel(Hint + "," +
                """{"Type":"Action","Actions":[{"Type":"bardsongduration","Enabled":false,"Params":{"wanderer":42,"mage":42,"army":33}}]}"""));
            Assert(p.CueCount == 1 && p.Evaluate(1, []).All(c => c.SongDurations is null));
        });
        Check("disabled row inside skill group",
            () => Assert(XaiverTimelinePlan.Parse(Parallel(Hint + "," +
                """{"Type":"Action","Action":{"Type":"EnqueueSkillGroup","Skills":[{"ActionId":1,"IsEnabled":false},{"ActionId":2}]}}"""))
                .Evaluate(0, []).Select(c => c.ActionId).SequenceEqual(new uint[] { 0, 2 })));
        Check("scalar sequence member is not a no-op", () => Reject(Tree("42," + Hint), "物件"));
        Check("invalid Children does not bypass required dependencies",
            () => Reject(Tree(Hint + """,{"Type":"Serial","Children":{} },""" + Late), "Children"));
        Check("unsupported serial wait cannot claim its trailing cue is playable", () =>
        {
            var p = XaiverTimelinePlan.Parse(Tree(Hint + """,{"Type":"Condition","Condition":{"Type":"Unsupported"}},""" + Late));
            Assert(p.CueCount == 1 && p.Evaluate(60_000, []).Count == 1);
        });
        Check("blocked parallel branch does not hide independent sibling hints", () =>
        {
            var p = XaiverTimelinePlan.Parse(Tree(
                """{"Type":"Parallel","Children":[{"Type":"Condition","Condition":{"Type":"Unsupported"}},""" +
                Hint + "]}," + Late));
            Assert(p.CueCount == 1 && p.Evaluate(60_000, []).Count == 1);
        });
        Check("unsupported anchor section removed from preview and casting watch", () =>
        {
            var p = XaiverTimelinePlan.Parse(Anchors(
                """{"Guid":"b","Time":5,"Sync":{"Type":"Weather"}},{"Guid":"c","Time":10,"Sync":{"Type":"CastStart","ActionId":500}},""",
                Entry("a", Hint) + "," + Entry("b", Late) + "," + Entry("c", Late)));
            Assert(p.CueCount == 1 && p.WatchedActions.Count == 0);
        });
        Check("blocked trailing branch does not track unused cast", () =>
        {
            var p = XaiverTimelinePlan.Parse(Tree(Hint + """,{"Type":"Variable"},{"Type":"Condition","Condition":{"Type":"CastStart","ActionId":500}}"""));
            Assert(p.WatchedActions.Count == 0);
        });
        Check("standalone cast condition stays in playback when only cue is conditional", () =>
        {
            var p = XaiverTimelinePlan.Parse(Tree("""{"Type":"Condition","Condition":{"Type":"CastStart","ActionId":501}},""" + Hint));
            Assert(p.CueCount == 1 && p.WatchedActions.Contains(501) && p.Evaluate(100, []).Count == 0 &&
                p.Evaluate(100,[new(501, 100)]).Count == 1);
        });
        Check("parsed playback exports do not expose mutable backing lists", () =>
        {
            var p = XaiverTimelinePlan.Parse(Tree("""{"Type":"Condition","Condition":{"Type":"CastStart","ActionId":501}},""" + Hint));
            Assert(p.Preview is not XaiverTimelineCue[] && p.WatchedActions is not HashSet<uint> &&
                p.Warnings is not string[] && p.Countdown is not XaiverCountdownNote[] && p.OpenerActions is not XaiverOpenerAction[]);
        });
        Check("journal same-state refresh keeps changed row identity and schedule", () =>
        {
            var j = new XaiverTimelineJournal();
            j.Record(new("cue", "提示", 1, 1, XaiverTimelineJournalState.WaitingForTime, "等待", 1));
            j.Record(new("cue", "更新", 2, 3, XaiverTimelineJournalState.WaitingForTime, "等待", 2));
            j.Record(new("cue", "更新", 2, 4, XaiverTimelineJournalState.WaitingForTime, "等待", 2));
            Assert(j.Snapshot().Single() is { Label: "更新", PlannedAt: 2, ObservedAt: 3, Row: 2 });
        });

        Check("uppercase JSON field may not silently drop job scoping", () =>
            Assert(XaiverTimelinePlan.Parse(Tree(Hint, """ "META":{"JOBID":31}, """)).Job == 31));
        Check("legacy exception admits only exact Meta and meta", () =>
            Reject("""
                {"meta":{"source":"WebTimeline"},"META":{"Name":"test"},
                "Root":{"Name":"WebTimeline 匯出"},"manual":[{"timeMs":1,"name":"x"}]}
                """, "重複"));
        Check("bad Unicode escapes give a format diagnostic", () =>
            Reject(Tree("""{"Type":"Action","Action":{"Type":"ShowHint","Text":"\ud800"}}"""), "Unicode"));
        Check("malformed sync does not default to the clock", () =>
            Reject(Anchors("""{"Guid":"b","Time":5,"Sync":"CastStart"},""", Entry("b", Hint)), "Sync"));
        Check("malformed synchronization boolean cannot change trigger intent", () =>
            Reject(Tree("""{"Type":"Condition","Condition":{"Type":"InCombat","Negate":"true"}},""" + Hint), "Negate"));
        Check("malformed anchor marker cannot become a functional clock anchor", () =>
            Reject(Anchors("""{"Guid":"note","Time":5,"IsCommentAnchor":"true"},""", Entry("a", Hint)), "IsCommentAnchor"));
        Check("structured native payload never silently takes a different legacy Root", () =>
            Reject("""
                {"schemaVersion":1,"durationSeconds":10,
                 "events":[{"name":"按時間","startSeconds":5,"durationSeconds":1}],
                 "Root":{"Type":"Action","Action":{"Type":"ShowHint","Text":"變成第零秒"}}}
                """, "多種"));
        Check("failed rearm does not overwrite active playback status", () =>
        {
            var playback = new XaiverTimelinePlayback();
            var context = new XaiverTimelineContext(1,31,55);
            playback.Load(XaiverTimelinePlan.Parse(Tree(Hint)));
            Assert(playback.Arm(context, false));
            playback.Observe(context, true, 1000);
            var status = playback.Status;
            Assert(!playback.Arm(context, true) && playback.InProgress && playback.Status == status);
        });
        Check("a rejected combat observation cannot later fire long-past cue when resynced", () =>
        {
            var playback = new XaiverTimelinePlayback();
            var context = new XaiverTimelineContext(1,31,55);
            var p = XaiverTimelinePlan.Parse(Anchors(
                """{"Guid":"b","Time":5,"Sync":{"Type":"CastStart","ActionId":501,"WindowBefore":1,"WindowAfter":1}},""",
                Entry("b", Hint)));
            playback.Load(p);
            Assert(playback.Arm(context, false));
            playback.Observe(context, true, 1000);
            playback.Observe(context, true, 7001);
            playback.Process(); // sync window expired
            playback.RecordCast(501, 6500, 10); // old onset becomes visible after the window
            playback.Process();
            Assert(playback.Recent.Count == 0 && playback.Journal.Snapshot().Any(e =>
                e.State == XaiverTimelineJournalState.AnchorMissed));
        });

        if (failures.Count != 0) throw new Exception(string.Join("\n", failures));
        Console.WriteLine("Timeline robustness: scope, enable flags, node reachability, immutable inputs, journal passed.");
    }

    private static void Reject(string text, string diagnostic)
    {
        try { XaiverTimelinePlan.Parse(text); }
        catch (FormatException ex) when (ex.Message.Contains(diagnostic, StringComparison.Ordinal)) { return; }
        throw new Exception($"Expected a format error containing {diagnostic}.");
    }

    private static void Assert(bool result)
    {
        if (!result) throw new Exception("Unexpected plan or diagnostic.");
    }
}
