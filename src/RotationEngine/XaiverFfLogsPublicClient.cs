using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XaiverRotation.Engine;

/// <summary>Explicit, read-only public FF Logs API request. Never requests arbitrary pasted URLs.</summary>
public static class XaiverFfLogsPublicClient
{
    public static (string Code, int Fight) ParseLink(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var url) ||
            url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
            url.IdnHost is not ("www.fflogs.com" or "fflogs.com" or "ja.fflogs.com" or "ko.fflogs.com" or "cn.fflogs.com"))
            throw new FormatException("請貼上 HTTPS 的 FF Logs 戰報網址。");
        var match = Regex.Match(url.AbsolutePath, @"^/reports/([A-Za-z0-9]{8,32})/?$");
        if (!match.Success) throw new FormatException("網址必須是 FF Logs 戰報頁面。");
        var fight = Regex.Match(url.Query + "&" + url.Fragment.TrimStart('#'), @"(?:[?&#])fight=([0-9]+)(?:&|$)");
        if (!fight.Success || !int.TryParse(fight.Groups[1].Value, out var id) || id <= 0)
            throw new FormatException("請在 FF Logs 選擇單一場戰鬥，再複製網址（fight=場次）。");
        return (match.Groups[1].Value, id);
    }

    public static async Task<XaiverFfLogsTimelineImport.Report> ReadAsync(string link)
    {
        _ = ParseLink(link);
        var clientId = Environment.GetEnvironmentVariable("XAIVER_FFLOGS_CLIENT_ID");
        var secret = Environment.GetEnvironmentVariable("XAIVER_FFLOGS_CLIENT_SECRET");
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(secret))
            throw new FormatException("請先按「設定FFLogs API」輸入 Client ID 與 Secret，再儲存並測試。");
        using var http = NewHttpClient();
        return await ReadAsync(link, clientId, secret, http);
    }

    public static async Task<XaiverFfLogsTimelineImport.Report> ReadAsync(string link, string clientId, string secret, HttpClient http)
    {
        var (code, fight) = ParseLink(link);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = await GetToken(http, clientId, secret, timeout.Token);
        var metadata = await Query("query($code:String!) { reportData { report(code:$code) { fights { id name startTime endTime phaseTransitions { id startTime } } masterData { actors { id name type subType } abilities { gameID name } } } } }", new JsonObject { ["code"] = code });
        var selected = metadata["fights"]?.AsArray().OfType<JsonObject>().FirstOrDefault(f => f["id"]?.GetValue<int>() == fight)
            ?? throw new FormatException("找不到指定場次，或戰報無公開讀取權限。");
        var start = selected["startTime"]!.GetValue<double>();
        var end = selected["endTime"]!.GetValue<double>();
        if (!double.IsFinite(start) || !double.IsFinite(end) || start < 0 || end <= start || end - start >= 3600000)
            throw new FormatException("戰鬥時間範圍異常。");
        var all = new JsonArray();
        foreach (var hostility in new[] { "Friendlies", "Enemies" })
        {
            var cursor = start;
            for (var page = 0; ; page++)
            {
                if (page >= 20) throw new FormatException("戰報分頁過多，未匯入不完整紀錄。");
                var result = await Query("query($code:String!,$fight:Int!,$start:Float!,$end:Float!) { reportData { report(code:$code) { events(fightIDs:[$fight],startTime:$start,endTime:$end,dataType:Casts,hostilityType:" + hostility + ",limit:1000) { data nextPageTimestamp } } } }",
                    new JsonObject { ["code"] = code, ["fight"] = fight, ["start"] = cursor, ["end"] = end });
                var events = result["events"]?.AsObject() ?? throw new FormatException("FF Logs 未傳回事件。");
                foreach (var item in events["data"]?.AsArray() ?? throw new FormatException("FF Logs 事件格式異常。"))
                {
                    if (all.Count >= 20000) throw new FormatException("戰鬥事件過多。");
                    var clone = item?.DeepClone();
                    if (clone is JsonObject combatEvent)
                        combatEvent["xaiverEnemy"] = hostility == "Enemies";
                    all.Add(clone);
                }
                var next = events["nextPageTimestamp"];
                if (next is null) break;
                var at = next.GetValue<double>();
                if (!double.IsFinite(at) || at <= cursor || at >= end)
                    throw new FormatException("FF Logs 分頁時間異常，未匯入不完整紀錄。");
                cursor = at;
            }
        }
        var combined = new JsonObject { ["fights"] = new JsonArray(selected.DeepClone()), ["masterData"] = metadata["masterData"]?.DeepClone(), ["events"] = all };
        return XaiverFfLogsTimelineImport.Read(combined.ToJsonString());

        async Task<JsonObject> Query(string query, JsonObject variables)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.fflogs.com/api/v2/client");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = new StringContent(new JsonObject { ["query"] = query, ["variables"] = variables }.ToJsonString(), Encoding.UTF8, "application/json");
            var response = await Send(http, request, timeout.Token);
            if (response["errors"] is JsonArray errors && errors.Count > 0)
                throw new FormatException("FF Logs API 拒絕查詢；請確認戰報公開與 API 配額。");
            return response["data"]?["reportData"]?["report"] as JsonObject ?? throw new FormatException("無法讀取此戰報。");
        }
    }

    public readonly record struct Quota(int Limit, double Spent, int ResetSeconds);

    public static async Task<Quota> TestAsync(string clientId, string secret)
    {
        using var http = NewHttpClient();
        return await TestAsync(clientId, secret, http);
    }

    public static async Task<Quota> TestAsync(string clientId, string secret, HttpClient http)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = await GetToken(http, clientId, secret, timeout.Token);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.fflogs.com/api/v2/client");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(new JsonObject { ["query"] = "{ rateLimitData { limitPerHour pointsSpentThisHour pointsResetIn } }" }.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await Send(http, request, timeout.Token);
        if (response["errors"] is JsonArray errors && errors.Count > 0)
            throw new FormatException("FF Logs API 拒絕額度查詢，請確認授權。");
        var quota = response["data"]?["rateLimitData"] as JsonObject ?? throw new FormatException("FF Logs 未傳回額度。");
        var limit = quota["limitPerHour"]?.GetValue<int>() ?? -1;
        var spent = quota["pointsSpentThisHour"]?.GetValue<double>() ?? -1;
        var reset = quota["pointsResetIn"]?.GetValue<int>() ?? -1;
        if (limit < 0 || !double.IsFinite(spent) || spent < 0 || reset < 0)
            throw new FormatException("FF Logs 額度資料格式異常。");
        return new(limit, spent, reset);
    }

    public static HttpClient NewHttpClient() => new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };

    private static async Task<string> GetToken(HttpClient http, string clientId, string secret, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(secret) || clientId.Contains(':'))
            throw new FormatException("請填寫有效的 Client ID 與 Client Secret。");
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "https://www.fflogs.com/oauth/token");
        tokenRequest.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(clientId + ":" + secret)));
        tokenRequest.Content = new FormUrlEncodedContent(new Dictionary<string,string> { ["grant_type"] = "client_credentials" });
        var token = (await Send(http, tokenRequest, cancel))["access_token"]?.GetValue<string>();
        if (string.IsNullOrEmpty(token)) throw new FormatException("FF Logs API 授權失敗。");
        return token;
    }

    private static async Task<JsonObject> Send(HttpClient http, HttpRequestMessage request, CancellationToken cancel)
    {
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (!response.IsSuccessStatusCode) throw new FormatException($"FF Logs 連線失敗（HTTP {(int)response.StatusCode}）。");
        using var stream = await response.Content.ReadAsStreamAsync(cancel);
        using var buffer = new MemoryStream();
        var bytes = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(bytes, cancel)) > 0)
        {
            if (buffer.Length + count > 4_000_000) throw new FormatException("FF Logs 回應過大。");
            buffer.Write(bytes, 0, count);
        }
        return JsonNode.Parse(buffer.ToArray()) as JsonObject ?? throw new FormatException("FF Logs 回應不是 JSON。");
    }
}
