namespace XaiverRotation.Engine;

public interface IXaiverActConnection : IDisposable
{
    XaiverActLiveSession.Snapshot Current(DateTimeOffset now);
    void SetLocalIdentity(uint entityId, uint territory, DateTimeOffset now);
}

/// <summary>Startup opt-in and bounded retry policy; state lives only for the current plugin session.</summary>
public sealed class XaiverActConnectionController(Func<IXaiverActConnection> connect) : IDisposable
{
    private static readonly int[] StartupRetryDelays = [5000, 15000, 45000];
    private readonly object gate = new();
    private IXaiverActConnection? connection;
    private bool disposed, sessionDisconnected, initialSequence, linkReached;
    private int retries;
    private long manualAllowedAt;
    private bool autoConnect;
    private long? nextAttemptAt;
    public bool AutoConnect { get { lock (gate) return autoConnect; } }
    public long? NextAttemptAt { get { lock (gate) return nextAttemptAt; } }
    public bool DisconnectedForSession { get { lock (gate) return sessionDisconnected; } }

    public void SetAutoConnect(bool enabled, long now)
    {
        lock (gate)
        {
            if (disposed || enabled == autoConnect) return;
            autoConnect = enabled;
            sessionDisconnected = false;
            if (!enabled)
            {
                DisconnectCore();
                return;
            }
            initialSequence = true;
            retries = 0;
            if (connection is null) nextAttemptAt = now;
        }
    }

    public XaiverActLiveSession.Snapshot? Current(DateTimeOffset now)
    {
        lock (gate) return connection?.Current(now);
    }

    public void Tick(long now, DateTimeOffset utcNow, uint localEntity = 0, uint localTerritory = 0)
    {
        lock (gate)
        {
            if (disposed) return;
            var current = connection?.Current(utcNow);
            if (current?.Link == XaiverActLiveSession.LinkState.Disconnected)
            {
                connection!.Dispose();
                connection = null;
                if (initialSequence && !linkReached && retries < StartupRetryDelays.Length)
                    nextAttemptAt = now + StartupRetryDelays[retries++];
                else
                    initialSequence = false;
            }
            else if (current?.Link is XaiverActLiveSession.LinkState.Receiving or
                XaiverActLiveSession.LinkState.WaitingForLiveLog or XaiverActLiveSession.LinkState.Stale)
            {
                linkReached = true;
            }

            if (connection is null && nextAttemptAt is { } scheduled && now >= scheduled)
                Start(now);
            connection?.SetLocalIdentity(localEntity, localTerritory, utcNow);
        }
    }

    public bool CanConnectManually(long now)
    {
        lock (gate) return CanStartManually(now);
    }

    private bool CanStartManually(long now) => !disposed && connection is null && now >= manualAllowedAt;

    public void ConnectManually(long now)
    {
        lock (gate)
        {
            if (!CanStartManually(now)) return;
            initialSequence = false;
            sessionDisconnected = false;
            Start(now);
        }
    }

    public void DisconnectForSession()
    {
        lock (gate)
        {
            if (disposed) return;
            DisconnectCore();
            sessionDisconnected = true;
        }
    }

    public void OnWindowClosed()
    {
        lock (gate)
        {
            if (!autoConnect) DisconnectCore();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            DisconnectCore();
        }
    }

    private void Start(long now)
    {
        manualAllowedAt = now + 3000;
        nextAttemptAt = null;
        linkReached = false;
        connection = connect();
    }

    private void DisconnectCore()
    {
        connection?.Dispose();
        connection = null;
        nextAttemptAt = null;
        initialSequence = false;
        linkReached = false;
    }
}
