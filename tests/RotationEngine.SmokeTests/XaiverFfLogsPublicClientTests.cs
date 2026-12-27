using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

internal static class XaiverFfLogsPublicClientTests
{
    public static void Run()
    {
        foreach (uint row in new uint[] {30, 43, 3638, 16152})
            if (XaiverFfLogsSkillCategories.Classify(row, true, false) != XaiverFfLogsSkillCategory.Invulnerability ||
                XaiverFfLogsSkillCategories.Classify(row, false, false) != XaiverFfLogsSkillCategory.Other)
                throw new Exception("Invulnerability classification must be exact and PvE player-only");
        foreach (uint row in new uint[] {7531, 7393, 7535, 7549, 7560, 25751, 24298, 37034})
            if (XaiverFfLogsSkillCategories.Classify(row, true, row == 7535) != XaiverFfLogsSkillCategory.Mitigation)
                throw new Exception("Mitigation must not be grouped as invulnerability or normal attack");
        if (XaiverFfLogsSkillCategories.Classify(20, true, false) != XaiverFfLogsSkillCategory.Burst ||
            XaiverFfLogsSkillCategories.Classify(140, true, false) != XaiverFfLogsSkillCategory.Healing ||
            XaiverFfLogsSkillCategories.Classify(7533, true, true) != XaiverFfLogsSkillCategory.Utility ||
            XaiverFfLogsSkillCategories.Classify(999999, true, true) != XaiverFfLogsSkillCategory.Hostile ||
            XaiverFfLogsSkillCategories.Classify(999999, false, true) != XaiverFfLogsSkillCategory.Other)
            throw new Exception("Functional skill categories must have conservative fallback");
        using var handler = new FakeApi();
        using var http = new HttpClient(handler);
        var report = XaiverFfLogsPublicClient.ReadAsync("https://www.fflogs.com/reports/ZX91DgqnkdVahvW7#fight=1", "test", "test-secret", http).GetAwaiter().GetResult();
        if (handler.Calls != 5 || report.Casts.Count != 3 || report.Fights.Single().Id != 1 ||
            XaiverFfLogsTimelineImport.CreatePreview(report, 1, 2) is not { AnchorCount: 1, Rows: { Count: 2 } } ||
            report.Mechanics is not [{ ReportTimeMs: 1725, ActionId: 89 }])
            throw new Exception("FF Logs paginated import lost a cast, fight or actor");
        if (report.Actors.Single(x => x.Id == 2).JobCode != "DRK" || report.Actors.Single(x => x.Id == 3).JobCode != "")
            throw new Exception("actor job metadata wrong");
        var localized = XaiverFfLogsTimelineImport.CreatePreview(report, 1, 2, localName: (id, _) => $"技能{id}");
        if (localized.PhaseCount != 5 || localized.Rows.Any(x => x.Name != "技能88") ||
            localized.Draft.Root["Anchors"]!.AsArray().Count(x => x?["xaiverFfLogsPhaseId"] is not null) != 5 ||
            localized.Draft.Root["Anchors"]!.AsArray().Any(x => x?["Name"]?.GetValue<string>() == "技能89") != true ||
            localized.Draft.Validate().ExecutesOpener)
            throw new Exception("full fight phase metadata or localized draft lost");
        var reportAnchor=localized.Draft.Root["Anchors"]!.AsArray().OfType<JsonObject>()
            .Single(x=>XaiverTimelineDraft.ReportMechanicIds(x).Length>0);
        if (!XaiverTimelineDraft.ReportMechanicIds(reportAnchor).SequenceEqual(new uint[]{89}) ||
            XaiverTimelineDraft.Text(reportAnchor["Sync"] as JsonObject,"Type")!="None")
            throw new Exception("FFLogs boss AID must remain advisory until explicitly configured.");
        var prepared=(JsonObject)reportAnchor.DeepClone();
        XaiverTimelineDraft.PrepareReportCastAnchor(prepared,89);
        if (XaiverTimelineDraft.Text(prepared["Sync"] as JsonObject,"ActionId")!="89" ||
            XaiverTimelineDraft.Flag(prepared["Sync"]!.AsObject(),"FollowActualCast") ||
            prepared["Sync"]?["NpcNameId"]!=null)
            throw new Exception("Report ID conversion cannot invent a verified NPC or turn on strict mode.");
        // The prepared report anchor must not fall back to the currently selected actor.
        reportAnchor["Sync"] = prepared["Sync"]!.DeepClone();
        try
        {
            localized.Draft.Validate();
            throw new Exception("Prepared report anchor accepted without explicit NPC identity.");
        }
        catch (FormatException ex) when (ex.Message.Contains("FF Logs 讀條草稿")) { }
        reportAnchor["Sync"]!["NpcNameId"] = 52;
        localized.Draft.Validate();
        reportAnchor["Sync"] = new JsonObject { ["Type"] = "None" };
        var choices = XaiverFfLogsTimelineImport.SkillsFor(report, 1, 2);
        if (choices is not [{ ActionId: 88, Count: 2 }] ||
            XaiverFfLogsTimelineImport.SkillsFor(report, 99, 2).Count != 0 ||
            XaiverFfLogsTimelineImport.SkillsFor(report, 1, 999).Count != 0)
            throw new Exception("FF Logs skill list crossed actor/fight boundary");
        var extended = report with { Casts = report.Casts.Concat([new XaiverFfLogsTimelineImport.Cast(2100, 2, 90, "Other")]).ToArray() };
        var selected = XaiverFfLogsTimelineImport.CreatePreview(extended, 1, 2, new HashSet<uint>{90});
        if (selected.Rows is not [{ ActionId: 90 }] || selected.PhaseCount != 5 || selected.AnchorCount != 1)
            throw new Exception("skill filter lost phase or enemy anchors");
        try
        {
            XaiverFfLogsTimelineImport.CreatePreview(extended, 1, 2, new HashSet<uint>());
            throw new Exception("empty filter must not import all");
        }
        catch (FormatException) { }
        // Explicit conversion preserves timestamps, phases and advisory source; unsafe IDs remain hints.
        var subset = XaiverFfLogsTimelineImport.CreatePreview(extended, 1, 2, new HashSet<uint> { 88, 90 });
        var (executable, converted) = XaiverFfLogsTimelineImport.CreateExecutableDraft(subset, 32, 733, id => id == 88);
        var plan = executable.Validate();
        if (converted != 2 || plan.Job != 32 || plan.Territory != 733 || !plan.HasLiveSkillNodes ||
            plan.Preview.Count(c => c.LiveSkill) != 2 || plan.Preview.Any(c => c.ActionId == 90 && c.LiveSkill) ||
            subset.Draft.Validate().HasLiveSkillNodes || plan.CueCount != subset.Rows.Count)
            throw new Exception("explicit conversion changed selection or advisory source");
        var samePhase = extended with { Casts = extended.Casts.Concat([
            new XaiverFfLogsTimelineImport.Cast(1825, 2, 90, "Later anchor"),
            new XaiverFfLogsTimelineImport.Cast(1600, 2, 90, "Earlier anchor")]).ToArray() };
        var phaseDraft = XaiverFfLogsTimelineImport.CreatePreview(samePhase, 1, 2, new HashSet<uint> { 90 }).Draft;
        var phaseEntries = phaseDraft.Root["Entries"]!.AsArray();
        var phaseAbsolute = XaiverTimelineDraft.AbsoluteEntries(phaseDraft.Root["Anchors"]!.AsArray(), phaseEntries)
            .Where(x => x.Time >= .5 && x.Time < 1).ToArray();
        if (phaseAbsolute.Length != 2 || Math.Abs(phaseAbsolute[0].Time - .6) > .0001 || Math.Abs(phaseAbsolute[1].Time - .825) > .0001 ||
            phaseEntries[phaseAbsolute[0].Index]!["StartAnchorGuid"]!.ToString() == phaseEntries[phaseAbsolute[1].Index]!["StartAnchorGuid"]!.ToString())
            throw new Exception("phase view must aggregate distinct anchors at actual times");
        var anchors = executable.Root["Anchors"]!.AsArray();
        var entries = executable.Root["Entries"]!.AsArray();
        var absolute = XaiverTimelineDraft.AbsoluteEntries(anchors, entries);
        if (absolute.Count != 3 || !absolute.Select(x => x.Time).SequenceEqual(subset.Rows.Select(r => r.OffsetMs / 1000d)))
            throw new Exception("phase display lost timestamp or duplicate cast");
        var playback = new XaiverTimelinePlayback();
        playback.Load(plan);
        if (playback.IsArmed || playback.Arm(new XaiverTimelineContext(1, 32, 999), false, useLiveSkills: true) ||
            !playback.Arm(new XaiverTimelineContext(1, 32, 733), false, useLiveSkills: true))
            throw new Exception("explicit arm must require exact matching duty");
        using var quotaHandler = new FakeApi(quota: true);
        using var quotaHttp = new HttpClient(quotaHandler);
        var quota = XaiverFfLogsPublicClient.TestAsync("test", "test-secret", quotaHttp).GetAwaiter().GetResult();
        if (quota != new XaiverFfLogsPublicClient.Quota(3600, 275.5, 55) || quotaHandler.Calls != 2)
            throw new Exception("OAuth test and quota retrieval failed");
    }
    private sealed class FakeApi(bool quota = false) : HttpMessageHandler
    {
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Calls++;
            if (request.RequestUri?.Host != "www.fflogs.com" || request.Method != HttpMethod.Post)
                throw new Exception("unexpected outbound destination");
            string json;
            if (Calls == 1)
            {
                if (request.Headers.Authorization?.Scheme != "Basic") throw new Exception("expected oauth");
                json = """{"access_token":"test-token"}""";
            }
            else
            {
                if (request.Headers.Authorization?.Parameter != "test-token") throw new Exception("missing bearer");
                var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancel))!.AsObject();
                if (quota)
                {
                    if (!body["query"]!.GetValue<string>().Contains("rateLimitData")) throw new Exception("missing quota query");
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"data":{"rateLimitData":{"limitPerHour":3600,"pointsSpentThisHour":275.5,"pointsResetIn":55}}}""") };
                }
                if (body["variables"]?["code"]?.GetValue<string>() != "ZX91DgqnkdVahvW7") throw new Exception("wrong code");
                string result = Calls switch
                {
                    2 => """{"fights":[{"id":1,"name":"Test","startTime":1000,"endTime":6000,"phaseTransitions":[{"id":1,"startTime":1000},{"id":2,"startTime":1500},{"id":3,"startTime":2000},{"id":4,"startTime":3000},{"id":5,"startTime":4000}]}],"masterData":{"actors":[{"id":2,"name":"Actor","type":"Player","subType":"DarkKnight"},{"id":3,"name":"Boss","type":"NPC","subType":"Boss"}],"abilities":[{"gameID":88,"name":"Skill"}]}}""",
                    3 => """{"events":{"data":[{"type":"cast","timestamp":1100,"sourceID":2,"abilityGameID":88}],"nextPageTimestamp":2000}}""",
                    4 => """{"events":{"data":[{"type":"cast","timestamp":2000,"sourceID":2,"abilityGameID":88}],"nextPageTimestamp":null}}""",
                    5 => """{"events":{"data":[{"type":"begincast","timestamp":1725,"sourceID":3,"abilityGameID":89},{"type":"cast","timestamp":3000,"sourceID":3,"abilityGameID":88}],"nextPageTimestamp":null}}""",
                    _ => throw new Exception("unexpected API request")
                };
                if (Calls == 2 && (!body["query"]!.GetValue<string>().Contains("actors { id name type subType }") || !body["query"]!.GetValue<string>().Contains("phaseTransitions { id startTime }")))
                    throw new Exception("actor or phase metadata query missing");
                if (Calls == 4 && body["variables"]?["start"]?.GetValue<double>() != 2000)
                    throw new Exception("pagination lost cursor");
                if (Calls == 5 && !body["query"]!.GetValue<string>().Contains("hostilityType:Enemies"))
                    throw new Exception("boss cast query missing");
                json = "{\"data\":{\"reportData\":{\"report\":" + result + "}}}";
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
