using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using XaiverRotation.Engine;

internal static class ActLiveTransportSmoke
{
    // Hosted Linux CI only: this local mock listener is never packaged into Dalamud.
    // No ACT, game process, HTTP proxy or external transport is involved.
    public static async Task Run()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 10501);
        listener.Start();
        using var client = new XaiverActLiveSession();
        using var connection = await listener.AcceptTcpClientAsync(token);
        await using var stream = connection.GetStream();
        using var headers = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        if (await headers.ReadLineAsync(token) != "GET /ws HTTP/1.1")
            throw new InvalidOperationException("ACT consumer must use the official loopback /ws route.");
        string? key = null;
        for (var i = 0; i < 40; i++)
        {
            var line = await headers.ReadLineAsync(token);
            if (string.IsNullOrEmpty(line)) break;
            if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                key = line[18..].Trim();
        }
        if (string.IsNullOrEmpty(key)) throw new InvalidOperationException("Missing WebSocket handshake key.");
        // RFC 6455 handshake only; SHA-1 is required by that protocol, not used for authentication.
        var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(Encoding.ASCII.GetBytes(
            $"HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), token);
        using var server = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, Timeout.InfiniteTimeSpan);

        var buffer = new byte[512];
        var subscription = await server.ReceiveAsync(buffer.AsMemory(), token);
        using var json = JsonDocument.Parse(buffer.AsMemory(0, subscription.Count));
        if (subscription.MessageType != WebSocketMessageType.Text || !subscription.EndOfMessage ||
            json.RootElement.GetProperty("call").GetString() != "subscribe" ||
            !json.RootElement.GetProperty("events").EnumerateArray().Select(x => x.GetString())
                .SequenceEqual(new[] { "ChangeZone", "ChangePrimaryPlayer", "LogLine" }))
            throw new InvalidOperationException("ACT consumer must only subscribe to ChangeZone, ChangePrimaryPlayer and LogLine.");

        var zone = """{"type":"ChangeZone","zoneID":698}"""u8.ToArray();
        await server.SendAsync(zone.AsMemory(0, 10), WebSocketMessageType.Text, false, token);
        await server.SendAsync(zone.AsMemory(10), WebSocketMessageType.Text, true, token);
        while (!client.Current(DateTimeOffset.UtcNow).HasZone) await Task.Delay(10, token);

        client.SetLocalIdentity(0x10001234, 698, DateTimeOffset.UtcNow);
        await server.SendAsync("""{"type":"ChangePrimaryPlayer","charID":268440116,"charName":"Not retained"}"""u8.ToArray().AsMemory(),
            WebSocketMessageType.Text, true, token);

        var actual = DateTimeOffset.UtcNow;
        var rawLine = $"20|{actual:yyyy-MM-dd'T'HH:mm:ss.fffffffzzz}|40024FC4|Exdeath|23FC|Ice|40024FC4|Exdeath|4.50|0|0|0|0|hash";
        await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "LogLine", rawLine }).AsMemory(),
            WebSocketMessageType.Text, true, token);
        while (client.Current(DateTimeOffset.UtcNow).Hint?.CastId != 0x23FC) await Task.Delay(10, token);
        var selfAt = DateTimeOffset.UtcNow;
        var gainRaw = $"26|{selfAt:yyyy-MM-dd'T'HH:mm:ss.fffffffzzz}|568|Bomb|16.00|40024FC4|Neo Exdeath|10001234|Ignored|0|1000|1000|hash";
        await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "LogLine", rawLine = gainRaw }).AsMemory(),
            WebSocketMessageType.Text, true, token);
        while (client.Current(DateTimeOffset.UtcNow).SelfStatus?.Kind != XaiverActSelfStatus.ConfirmedKind.Gained)
            await Task.Delay(10, token);
        var removeAt = DateTimeOffset.UtcNow;
        var removeRaw = $"30|{removeAt:yyyy-MM-dd'T'HH:mm:ss.fffffffzzz}|568|Bomb|0.0|40024FC4|Neo Exdeath|10001234|Ignored|0|hash";
        await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "LogLine", rawLine = removeRaw }).AsMemory(),
            WebSocketMessageType.Text, true, token);
        while (client.Current(DateTimeOffset.UtcNow).SelfStatus?.Kind != XaiverActSelfStatus.ConfirmedKind.Removed)
            await Task.Delay(10, token);
        client.SetLocalIdentity(0, 698, removeAt);
        client.SetLocalIdentity(0x10001234, 698, removeAt.AddMilliseconds(10));
        if (client.Current(DateTimeOffset.UtcNow).SelfStatus is not null)
            throw new InvalidOperationException("Relog with the same entity ID must not expose the old ACT status.");
        var since = client.Current(removeAt.AddSeconds(25));
        if (since.Link != XaiverActLiveSession.LinkState.Stale || since.Hint is not null)
            throw new InvalidOperationException("Stale ACT state must hide prior hints.");
        client.SetLocalIdentity(0x10001234,1321,DateTimeOffset.UtcNow);
        await server.SendAsync("""{"type":"ChangeZone","zoneID":1321}"""u8.ToArray().AsMemory(),WebSocketMessageType.Text,true,token);
        await server.SendAsync("""{"type":"ChangePrimaryPlayer","charID":268440116}"""u8.ToArray().AsMemory(),WebSocketMessageType.Text,true,token);
        await Task.Delay(100,token);
        var mapAt=DateTimeOffset.UtcNow;
        var mapRaw=$"257|{mapAt:yyyy-MM-dd'T'HH:mm:ss.fffffffzzz}|800375A9|00020001|00|00|0000|hash";
        await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new {type="LogLine",rawLine=mapRaw}).AsMemory(),
            WebSocketMessageType.Text,true,token);
        while(client.Current(DateTimeOffset.UtcNow).PhaseEvents?.Count!=1)await Task.Delay(10,token);
        if(client.Current(DateTimeOffset.UtcNow).PhaseEvents![0].Type!=XaiverActPhaseEvidence.Kind.MapEffect)
            throw new InvalidOperationException("Expected scoped ACT map effect.");
        client.SetLocalIdentity(0,1321,DateTimeOffset.UtcNow);
        if(client.Current(DateTimeOffset.UtcNow).PhaseEvents is not null)
            throw new InvalidOperationException("Wipe/identity invalidation must clear optional evidence.");
        await server.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token);
        while (client.Current(DateTimeOffset.UtcNow).Link != XaiverActLiveSession.LinkState.Disconnected)
            await Task.Delay(10, token);
        Console.WriteLine("PASS: hosted loopback WebSocket ACT handshake, exact subscriptions, fragmented cached-zone event, live hint and self gain/remove, relog isolation, stale and disconnect.");
    }
}
