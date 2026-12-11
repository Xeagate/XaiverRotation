using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverActionTraceTests
{
    internal static void Run()
    {
        var history = new XaiverActionTrace(2);
        history.Accepted(0,"invalid",0);
        history.Accepted(1,"one",1);
        history.Accepted(2,"two",2);
        history.Accepted(3,"three",3);
        if (history.LatestAcceptedAt != 3 || !history.NewestFirst().Select(x => x.Row).SequenceEqual(new uint[] {3,2}))
            throw new Exception("Combat history did not retain the newest accepted actions.");
        var fresh = XaiverSkillPressFrame.Sample(1000, 1000);
        var released = XaiverSkillPressFrame.Sample(1120, 1000);
        if (fresh.Press != 1 || fresh.Flash != 1 || released.Press != 0 || released.Flash is <= 0 or >= 1 ||
            XaiverSkillPressFrame.Sample(1340, 1000) != default || XaiverSkillPressFrame.Sample(1000, 1001) != default ||
            XaiverSkillPressFrame.Sample(1000, 0) != default)
            throw new Exception("The icon must press and release, then fade, without repeating on old or missing actions.");
        history.Clear();
        if (history.LatestAcceptedAt != 0 || history.NewestFirst().Count != 0) throw new Exception("Combat history leaked between sessions.");
        TestTimeline();
        TestQueueObservation();
    }

    private static void TestQueueObservation()
    {
        XaiverActionTraceEntry[] history =
        [
            new(42, "Queued first", 4200),
            new(12, "Item", 4100, IsItem: true),
            new(42, "Same ability earlier", 3900),
            new(14, "Prior weave", 3800),
            new(40, "GCD", 3600),
            new(11, "Previous window", 3400),
            new(10, "Stale", 1),
        ];
        var used = XaiverQueueObservation.Submitted(history, 4300, 42);
        if (used[0].Name != "Item" || used.Count(e => e.Row == 42) != 1 ||
            XaiverQueueObservation.Submitted(history, 4300, 42, queuedIsItem: true)[0].Name != "Queued first" ||
            XaiverQueueObservation.Submitted(history, 5300, 42)[0].Name != "Queued first" ||
            XaiverQueueObservation.Submitted(history, 12000, 0).Any(e => e.Row == 10))
            throw new Exception("Native queue must not be reported as completed or mask a previous occurrence.");
        bool IsAbility(uint row) => row != 40;
        var window = XaiverQueueObservation.Weaves(used, 4300, .8f, IsAbility);
        if (!window.Select(e => e.Row).SequenceEqual(new uint[] { 14, 42 }) ||
            XaiverQueueObservation.Weaves(used, 4300, null, IsAbility).Count != 0 ||
            XaiverQueueObservation.Weaves(used, 4300, float.NaN, IsAbility).Count != 0)
            throw new Exception("Weave tiles must contain only this GCD's accepted ability records in order.");
    }

    private static void TestTimeline()
    {
        var timeline = new XaiverCombatTimeline(capacity: 2);
        var trace = new XaiverActionTrace(onAccepted: timeline.RecordAccepted);
        timeline.ObserveCombat(42, 9, false, 1_000);
        trace.Accepted(42, "Out of combat", 1_500);
        if (timeline.Snapshot().Entries.Count != 0) throw new Exception("Timeline recorded outside active combat.");

        timeline.ObserveCombat(42, 9, true, 2_000);
        trace.Accepted(0, "Invalid", 2_010);
        trace.Accepted(11, "First", 2_250);
        timeline.ObserveCombat(42, 9, true, 2_500);
        if (timeline.Elapsed(42, 9, 2_500) != 500 || timeline.Elapsed(7, 9, 2_500) != null ||
            timeline.Elapsed(42, 10, 2_500) != null)
            throw new Exception("Teaching should only use the observed combat start for its own actor and map.");
        trace.Accepted(12, "Second", 2_500);
        trace.Clear(); // Stopping/re-arming the solver must not clear the fight or restart its clock.
        trace.Accepted(13, "Third", 3_125);
        trace.Accepted(14, "Stale pre-fight entry", 1_999);
        var active = timeline.Snapshot();
        if (!active.InCombat || !active.Entries.SequenceEqual(new XaiverCombatTimelineEntry[]
            {
                new(13, "Third", 1_125),
                new(12, "Second", 500),
            }))
            throw new Exception("Timeline times, ordering, cap or session isolation regressed.");

        timeline.ObserveCombat(42, 9, false, 3_200);
        trace.Accepted(14, "After fight", 3_300);
        var complete = timeline.Snapshot();
        if (complete.InCombat || !complete.Entries.SequenceEqual(active.Entries))
            throw new Exception("A completed fight should remain visible without accepting later entries.");

        timeline.ObserveCombat(42, 9, true, 5_000);
        if (timeline.Snapshot().Entries.Count != 0)
            throw new Exception("The next fight must start with an empty timeline.");
        trace.Accepted(15, "New fight", 5_010);
        timeline.ObserveCombat(42, 10, false, 5_050);
        if (timeline.Snapshot().InCombat || timeline.Snapshot().Entries.Count != 0)
            throw new Exception("A new territory should not inherit the previous fight's timeline.");
        timeline.ObserveCombat(42, 10, true, 5_100);
        trace.Accepted(16, "New territory", 5_120);
        timeline.ObserveCombat(0, 0, false, 0);
        if (timeline.Snapshot().Entries.Count != 0)
            throw new Exception("The timeline must clear when the client is no longer eligible.");
    }
}
