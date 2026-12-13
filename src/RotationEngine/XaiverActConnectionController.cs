namespace XaiverRotation.Engine;

public interface IXaiverActConnection : IDisposable
{
    XaiverActLiveSession.Snapshot Current(DateTimeOffset now);
}

/// <summary>Startup opt-in and bounded retry policy; state lives only for the current plugin session.</summary>
public sealed class XaiverActConnectionController(Func<IXaiverActConnection> connect) : IDisposable
{
    private static readonly int[] StartupRetryDelays = [5000, 15000, 45000];
    private IXaiverActConnection? connection;
    private bool disposed, sessionDisconnected, initialSequence, linkReached;
    private int retries;
    private long manualAllowedAt;
    public bool AutoConnect { get; private set; }
    public long? NextAttemptAt { get; private set; }
    public bool DisconnectedForSession => sessionDisconnected;

    public void SetAutoConnect(bool enabled, long now)
    {
        if (disposed || enabled == AutoConnect) return;
        AutoConnect = enabled;
        sessionDisconnected = false;
        if (!enabled)
        {
            DisconnectCore();
            return;
        }
        initialSequence = true;
        retries = 0;
        if (connection is null) NextAttemptAt = now;
    }

    public XaiverActLiveSession.Snapshot? Current(DateTimeOffset now) => connection?.Current(now);

    public void Tick(long now, DateTimeOffset utcNow)
    {
        if (disposed) return;
        var current = Current(utcNow);
        if (current?.Link == XaiverActLiveSession.LinkState.Disconnected)
        {
            connection!.Dispose();
            connection = null;
            if (initialSequence && !linkReached && retries < StartupRetryDelays.Length)
                NextAttemptAt = now + StartupRetryDelays[retries++];
            else
                initialSequence = false;
        }
        else if (current?.Link is XaiverActLiveSession.LinkState.Receiving or
            XaiverActLiveSession.LinkState.WaitingForLiveLog or XaiverActLiveSession.LinkState.Stale)
        {
            linkReached = true;
        }

        if (connection is null && NextAttemptAt is { } scheduled && now >= scheduled)
            Start(now);
    }

    public bool CanConnectManually(long now) => !disposed && connection is null && now >= manualAllowedAt;

    public void ConnectManually(long now)
    {
        if (!CanConnectManually(now)) return;
        initialSequence = false;
        sessionDisconnected = false;
        Start(now);
    }

    public void DisconnectForSession()
    {
        if (disposed) return;
        DisconnectCore();
        sessionDisconnected = true;
    }

    public void OnWindowClosed()
    {
        if (!AutoConnect) DisconnectCore();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        DisconnectCore();
    }

    private void Start(long now)
    {
        manualAllowedAt = now + 3000;
        NextAttemptAt = null;
        linkReached = false;
        connection = connect();
    }

    private void DisconnectCore()
    {
        connection?.Dispose();
        connection = null;
        NextAttemptAt = null;
        initialSequence = false;
        linkReached = false;
    }
}
