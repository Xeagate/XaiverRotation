using XaiverRotation.Engine;

internal static class XaiverUltimateTimelinesTests
{
    internal static void Run()
    {
        var raids = XaiverUltimateTimelines.Encounters;
        uint[] expected = [733, 777, 887, 968, 1122, 1238, 1363];
        if (!raids.Select(x => x.Territory).SequenceEqual(expected))
            throw new Exception("All seven source-backed Ultimate timelines must exist.");
        var count = 0;
        foreach (var raid in raids)
        {
            for (var i = 0; i < raid.Phases.Count; i++)
                foreach (var part in XaiverUltimateTimelines.ReadPhase(raid, i))
                {
                    var draft = XaiverUltimateTimelines.CreateDraft(raid, part);
                    var plan = draft.Validate();
                    var events = draft.Root["events"]!.AsArray();
                    if (plan.Territory != raid.Territory || plan.ExecutesOpener || plan.Countdown.Count != 0 ||
                        plan.CueCount != part.Cues.Count || part.Cues.Count > 120 ||
                        events[0]!["startSeconds"]!.GetValue<decimal>() != 0 ||
                        events[^1]!["startSeconds"]!.GetValue<decimal>() != part.Cues[^1].SourceSeconds - part.SourceOrigin)
                        throw new Exception($"Broken rehearsal draft for {raid.Name} / {part.Name}.");
                    count += part.Cues.Count;
                }
            if (Enumerable.Range(0, raid.Phases.Count).Sum(i => XaiverUltimateTimelines.ReadPhase(raid, i).Sum(s => s.Cues.Count)) < 80)
                throw new Exception($"{raid.Name} is missing most of the pinned source timeline.");
        }

        var dmu = raids[^1];
        var fragments = Enumerable.Range(0, dmu.Phases.Count).SelectMany(i => XaiverUltimateTimelines.ReadPhase(dmu, i)).ToArray();
        if (!fragments.Any(x => x.SourceOrigin >= 10_000) || fragments.Any(x => x.Cues[^1].SourceSeconds - x.SourceOrigin > 500))
            throw new Exception("DMU branch/enrage virtual clocks must not be concatenated.");
        Console.WriteLine($"PASS: Seven source-pinned Ultimate rehearsal libraries, {count} source events, scoped phase drafts, no executable actions.");
    }
}
