using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

internal static class XaiverFfLogsPublicClientTests
{
    public static void Run()
    {
        using var handler = new FakeApi();
        using var http = new HttpClient(handler);
        var report = XaiverFfLogsPublicClient.ReadAsync("https://www.fflogs.com/reports/ZX91DgqnkdVahvW7#fight=1", "test", "test-secret", http).GetAwaiter().GetResult();
        if (handler.Calls != 5 || report.Casts.Count != 3 || report.Fights.Single().Id != 1 ||
            XaiverFfLogsTimelineImport.CreatePreview(report, 1, 2) is not { AnchorCount: 1, Rows: { Count: 2 } } ||
            report.Mechanics is not [{ ReportTimeMs: 1725, ActionId: 89 }])
            throw new Exception("FF Logs paginated import lost a cast, fight or actor");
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
                    2 => """{"fights":[{"id":1,"name":"Test","startTime":1000,"endTime":6000}],"masterData":{"actors":[{"id":2,"name":"Actor"},{"id":3,"name":"Boss"}],"abilities":[{"gameID":88,"name":"Skill"}]}}""",
                    3 => """{"events":{"data":[{"type":"cast","timestamp":1100,"sourceID":2,"abilityGameID":88}],"nextPageTimestamp":2000}}""",
                    4 => """{"events":{"data":[{"type":"cast","timestamp":2000,"sourceID":2,"abilityGameID":88}],"nextPageTimestamp":null}}""",
                    5 => """{"events":{"data":[{"type":"begincast","timestamp":1725,"sourceID":3,"abilityGameID":89},{"type":"cast","timestamp":3000,"sourceID":3,"abilityGameID":88}],"nextPageTimestamp":null}}""",
                    _ => throw new Exception("unexpected API request")
                };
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
