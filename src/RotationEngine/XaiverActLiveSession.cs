using System.Net.Http;
using System.Net.WebSockets;
using System.Text.Json;

namespace XaiverRotation.Engine;

/// <summary>Read-only client for the upstream OverlayPlugin modern WebSocket, fixed to loopback.</summary>
public sealed class XaiverActLiveSession : IXaiverActConnection
{
    public const string Endpoint = "ws://127.0.0.1:10501/ws";
    public const int MaxMessageBytes = 8192;
    private static readonly byte[] Subscribe = """{"call":"subscribe","events":["ChangeZone","ChangePrimaryPlayer","LogLine"]}"""u8.ToArray();
    private static readonly TimeSpan StaleInterval = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan HintDuration = TimeSpan.FromSeconds(6);
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private Snapshot state = new(LinkState.Connecting, false, null, null);
    private bool disposed;
    private XaiverActSelfStatus.Scope? localScope;

    public enum LinkState { Connecting, WaitingForLiveLog, Receiving, Stale, Disconnected }
    public sealed record Snapshot(LinkState Link, bool HasZone, DateTimeOffset? LastLogAt, XaiverActO4sHints.Hint? Hint, DateTimeOffset? ConnectedAt = null,
        XaiverActSelfStatus.Scope? StatusScope = null, XaiverActSelfStatus.Observation? SelfStatus = null,
        IReadOnlyList<XaiverActPhaseEvidence.Event>? PhaseEvents = null);

    public XaiverActLiveSession()
    {
        var token = stop.Token;
        worker = Task.Run(() => Run(token), CancellationToken.None);
    }

    public void SetLocalIdentity(uint entityId, uint territory, DateTimeOffset now)
    {
        var before = Volatile.Read(ref localScope);
        if (!XaiverActSelfStatus.IsPlayerId(entityId) || !(XaiverActSelfStatus.IsSupportedTerritory(territory) || XaiverActPhaseEvidence.Supported(territory)))
        {
            if (before is not null) Volatile.Write(ref localScope, null);
        }
        else if (before is null || before.EntityId != entityId || before.Territory != territory)
            Volatile.Write(ref localScope, new XaiverActSelfStatus.Scope(entityId, territory, now));
    }

    public Snapshot Current(DateTimeOffset now)
    {
        var latest = Volatile.Read(ref state);
        if (!ReferenceEquals(latest.StatusScope, Volatile.Read(ref localScope)))
            latest = latest with { StatusScope = null, SelfStatus = null, PhaseEvents = null };
        if (latest.Link is LinkState.Receiving or LinkState.WaitingForLiveLog &&
            (latest.LastLogAt ?? latest.ConnectedAt) is { } activity && now - activity > StaleInterval)
            return latest with { Link = LinkState.Stale, Hint = null, StatusScope = null, SelfStatus = null, PhaseEvents = null };
        if (latest.Hint is { } hint && now - hint.At > HintDuration)
            latest = latest with { Hint = null };
        if (latest.PhaseEvents is { } events && events.Any(e => now-e.At>XaiverActPhaseEvidence.Lifetime))
            latest = latest with { PhaseEvents=events.Where(e=>now-e.At<=XaiverActPhaseEvidence.Lifetime).ToArray() };
        return latest;
    }

    private void Publish(Snapshot next) => Volatile.Write(ref state, next);

    private async Task Run(CancellationToken stopToken)
    {
        try
        {
            using var http = new HttpMessageInvoker(new SocketsHttpHandler
            {
                UseProxy = false,
                AllowAutoRedirect = false,
            });
            using var socket = new ClientWebSocket();
            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(stopToken))
            {
                connectTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.ConnectAsync(new Uri(Endpoint), http, connectTimeout.Token).ConfigureAwait(false);
                await socket.SendAsync(new ReadOnlyMemory<byte>(Subscribe), WebSocketMessageType.Text,
                    endOfMessage: true, connectTimeout.Token).ConfigureAwait(false);
            }
            var observer = new Events(DateTimeOffset.UtcNow);
            Publish(observer.Snapshot);
            var buffer = new byte[MaxMessageBytes];
            while (!stopToken.IsCancellationRequested)
            {
                var length = 0;
                ValueWebSocketReceiveResult frame;
                do
                {
                    frame = await socket.ReceiveAsync(buffer.AsMemory(length), stopToken).ConfigureAwait(false);
                    if (frame.MessageType != WebSocketMessageType.Text) return;
                    length += frame.Count;
                    if (length == MaxMessageBytes && !frame.EndOfMessage) return;
                }
                while (!frame.EndOfMessage);
                if (observer.Accept(buffer.AsMemory(0, length), DateTimeOffset.UtcNow, Volatile.Read(ref localScope)))
                    Publish(observer.Snapshot);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (HttpRequestException) { }
        catch (IOException) { }
        finally { Publish(new(LinkState.Disconnected, false, null, null)); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        stop.Cancel();
        _ = worker.ContinueWith(_ => stop.Dispose(), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    // Pure event-envelope entry point shared by live transport and offline verification.
    public sealed class Events(DateTimeOffset? connectedAt = null)
    {
        private readonly XaiverActO4sHints observer = new();
        private uint territory, actPlayer;
        private DateTimeOffset actContextSince;
        public Snapshot Snapshot { get; private set; } = new(LinkState.WaitingForLiveLog, false, null, null, connectedAt);

        public bool Accept(ReadOnlyMemory<byte> message, DateTimeOffset receivedAt, XaiverActSelfStatus.Scope? local = null)
        {
            if (message.Length is 0 or > MaxMessageBytes) return false;
            try
            {
                using var doc = JsonDocument.Parse(message, new JsonDocumentOptions { MaxDepth = 8 });
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out var type)
                    || type.ValueKind != JsonValueKind.String) return false;
                switch (type.GetString())
                {
                    case "ChangeZone":
                        if (!root.TryGetProperty("zoneID", out var id) || id.ValueKind != JsonValueKind.Number ||
                            !id.TryGetUInt32(out var z) || z == 0) return false;
                        if (territory != z)
                        {
                            territory = z;
                            observer.ObserveZone(z, receivedAt);
                            actPlayer = 0; // Require primary player for the new ACT duty.
                            actContextSince = receivedAt;
                            Snapshot = Snapshot with { HasZone = true, Hint = null, SelfStatus = null, StatusScope = null, PhaseEvents = null };
                        }
                        return true;
                    case "ChangePrimaryPlayer":
                        if (!root.TryGetProperty("charID", out var actorId) || actorId.ValueKind != JsonValueKind.Number ||
                            !actorId.TryGetUInt32(out var a)) return false;
                        var nextActor = XaiverActSelfStatus.IsPlayerId(a) && territory != 0 ? a : 0;
                        if (nextActor != actPlayer)
                        {
                            actPlayer = nextActor;
                            actContextSince = receivedAt;
                            Snapshot = Snapshot with { SelfStatus = null, StatusScope = null, PhaseEvents = null };
                        }
                        return true;
                    case "LogLine":
                        if (!root.TryGetProperty("rawLine", out var raw) || raw.ValueKind != JsonValueKind.String
                            || raw.GetString() is not { Length: > 0 } line) return false;
                        // ChangeZone is subscribed first; never re-open a zone using a delayed embed of line 01.
                        var hint = line.StartsWith("20|", StringComparison.Ordinal) ? observer.Observe(line, receivedAt) : null;
                        var currentScope = local is not null && territory == local.Territory && actPlayer == local.EntityId
                            ? local : null;
                        var continuity = Snapshot.LastLogAt is { } last && receivedAt - last <= StaleInterval;
                        var previous = currentScope is not null && ReferenceEquals(currentScope, Snapshot.StatusScope) && continuity
                            ? Snapshot.SelfStatus : null;
                        // An observation from the old scope may not cross a zone, relog, character or stale-stream boundary.
                        var status = currentScope is null ? null : XaiverActSelfStatus.Read(line, currentScope, receivedAt, actContextSince);
                        // Keep only bounded, recent, numeric evidence from the same current identity and zone.
                        var matchingScope=currentScope is not null&&ReferenceEquals(currentScope,Snapshot.StatusScope)&&continuity;
                        var phase = matchingScope&&Snapshot.PhaseEvents is { } old
                            ? old.Where(e=>receivedAt-e.At<=XaiverActPhaseEvidence.Lifetime).ToList() : [];
                        if(currentScope is not null&&XaiverActPhaseEvidence.Read(line,currentScope,receivedAt,actContextSince) is { } candidate&&
                            !phase.Any(e=>XaiverActPhaseEvidence.Same(e,candidate)))
                        {
                            if(phase.Count>=XaiverActPhaseEvidence.Limit)phase.RemoveAt(0);
                            phase.Add(candidate);
                        }
                        Snapshot = Snapshot with
                        {
                            PhaseEvents=phase.Count==0?null:phase.AsReadOnly(),
                            Link = LinkState.Receiving, LastLogAt = receivedAt, Hint = hint ?? Snapshot.Hint,
                            StatusScope = currentScope,
                            SelfStatus = status is not null && (previous is null || status.At > previous.At) ? status : previous,
                        };
                        return true;
                    default: return false;
                }
            }
            catch (JsonException) { return false; }
        }
    }
}
