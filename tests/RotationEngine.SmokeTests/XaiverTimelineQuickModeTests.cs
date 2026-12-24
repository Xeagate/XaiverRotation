using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineQuickModeTests
{
    internal static void Run()
    {
        int live = 0;
        foreach (var encounter in XaiverUltimateTimelines.Encounters)
        {
            var reference = XaiverUltimateTimelines.CreateFullDraft(encounter).Validate();
            if (!reference.ReferenceOnly || !XaiverTimelineQuickMode.IsPassive(reference))
                throw new Exception("All seven read-only reference plans must be available in quick mode.");
            var source = XaiverTimelineQuickMode.ObservationSource(encounter.Territory);
            if (source == null) continue;
            live++;
            var plan = XaiverTimelinePlan.Parse(source);
            if (!plan.IsObservedRaidPreview || plan.Territory != encounter.Territory ||
                plan.ReferenceOnly || !XaiverTimelineQuickMode.IsPassive(plan))
                throw new Exception("Built-in quick observation must be scoped and passive.");
        }
        if (live != 6 || XaiverTimelineQuickMode.ObservationSource(0) != null ||
            XaiverTimelineQuickMode.ObservationSource(1363) != null)
            throw new Exception("No guessed seventh live observer or wildcard scope.");
        var liveSkill = XaiverTimelinePlan.Parse("""
            {"Meta":{"JobId":31,"TerritoryId":55},"Root":{"Type":"action",
              "Action":{"Type":"queueaction","JobId":31,"ActionId":97}}}
            """);
        var options = XaiverTimelinePlan.Parse("""
            {"Root":{"Type":"action","Actions":[
              {"Type":"joboptions","JobId":23,"Options":[{"Key":"skill:3558","Enabled":false}]}
            ]}}
            """);
        var opener = XaiverTimelinePlan.Parse("""
            {"schemaVersion":1,"durationSeconds":5,"Meta":{"JobId":31},"executeOpener":true,
             "opener":[{"gcd":"Drill","gcdSeconds":2.5,"actionId":16498,"self":false}]}
            """);
        var hint = XaiverTimelinePlan.Parse("""
            {"Meta":{"JobId":0,"TerritoryId":55},"Root":{"Type":"action",
            "Action":{"Type":"ShowHint","Text":"Manual wildcard"}}}
            """);
        if (XaiverTimelineQuickMode.IsPassive(liveSkill) || XaiverTimelineQuickMode.IsPassive(options) ||
            XaiverTimelineQuickMode.IsPassive(opener) || !XaiverTimelineQuickMode.IsPassive(hint))
            throw new Exception("Only passive imported plans may be prepared in quick mode.");
        Console.WriteLine("PASS: quick mode seven references, six scoped observers; reject live actions, job options and opener; passive imports remain usable.");
    }
}
