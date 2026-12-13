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
                .SequenceEqual(new[] { "ChangeZone", "LogLine" }))
            throw new InvalidOperationException("ACT consumer must only subscribe to ChangeZone and LogLine.");

        var zone = """{"type":"ChangeZone","zoneID":698}"""u8.ToArray();
        await server.SendAsync(zone.AsMemory(0, 10), WebSocketMessageType.Text, false, token);
        await server.SendAsync(zone.AsMemory(10), WebSocketMessageType.Text, true, token);
        while (!client.Current(DateTimeOffset.UtcNow).HasZone) await Task.Delay(10, token);

        var actual = DateTimeOffset.UtcNow;
        var rawLine = $"20|{actual:yyyy-MM-dd'T'HH:mm:ss.fffffffzzz}|40024FC4|Exdeath|23FC|Ice|40024FC4|Exdeath|4.50|0|0|0|0|hash";
        await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "LogLine", rawLine }).AsMemory(),
            WebSocketMessageType.Text, true, token);
        while (client.Current(DateTimeOffset.UtcNow).Hint?.CastId != 0x23FC) await Task.Delay(10, token);
        var since = client.Current(actual.AddSeconds(25));
        if (since.Link != XaiverActLiveSession.LinkState.Stale || since.Hint is not null)
            throw new InvalidOperationException("Stale ACT state must hide prior hints.");
        await server.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token);
        while (client.Current(DateTimeOffset.UtcNow).Link != XaiverActLiveSession.LinkState.Disconnected)
            await Task.Delay(10, token);
        Console.WriteLine("PASS: hosted loopback WebSocket ACT handshake, exact subscriptions, fragmented cached-zone event, live hint, stale and disconnect.");
    }
}
