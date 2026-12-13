using System.Text.Json;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

internal static class ActConnectionPolicySmoke
{
    public static void Run()
    {
        var old = JsonSerializer.Deserialize<Configuration>("{}")!;
        if (old.ActAutoConnectOnStartup)
            throw new InvalidOperationException("Missing saved ACT preference must default off.");
        old.ActAutoConnectOnStartup = true;
        var saved = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(old))!;
        if (!saved.ActAutoConnectOnStartup)
            throw new InvalidOperationException("The actual plugin Configuration must persist the ACT opt-in.");

        var created = new List<FakeConnection>();
        using var controller = new XaiverActConnectionController(() =>
        {
            var next = new FakeConnection();
            created.Add(next);
            return next;
        });
        var time = DateTimeOffset.UtcNow;
        controller.Tick(10, time);
        if (created.Count != 0) throw new InvalidOperationException("Default startup may not open ACT transport.");
        controller.SetAutoConnect(saved.ActAutoConnectOnStartup, 20);
        controller.Tick(20, time);
        controller.OnWindowClosed();
        if (created.Count != 1 || created[0].Closed)
            throw new InvalidOperationException("Opted-in startup must connect with the window closed.");
        created[0].Link = XaiverActLiveSession.LinkState.Disconnected;
        controller.Tick(21, time);
        controller.Tick(5020, time);
        if (created.Count != 1 || controller.NextAttemptAt != 5021)
            throw new InvalidOperationException("The initial failure must wait before one retry.");
        controller.Tick(5021, time);
        created[^1].Link = XaiverActLiveSession.LinkState.Disconnected;
        controller.Tick(5030, time);
        controller.Tick(20030, time);
        created[^1].Link = XaiverActLiveSession.LinkState.Disconnected;
        controller.Tick(20040, time);
        controller.Tick(65040, time);
        created[^1].Link = XaiverActLiveSession.LinkState.Disconnected;
        controller.Tick(65050, time);
        controller.Tick(500000, time);
        if (created.Count != 4 || created.Any(x => !x.Closed) || controller.NextAttemptAt is not null)
            throw new InvalidOperationException("ACT startup retries must stop and dispose after the bounded backoff.");

        controller.ConnectManually(500100);
        controller.DisconnectForSession();
        controller.Tick(600000, time);
        if (!controller.DisconnectedForSession || !controller.AutoConnect || created.Count != 5 || !created[^1].Closed)
            throw new InvalidOperationException("Session disconnect must not change the saved opt-in or immediately reconnect.");

        controller.SetAutoConnect(false, 600010);
        controller.SetAutoConnect(true, 600020);
        controller.Tick(600020, time);
        created[^1].Link = XaiverActLiveSession.LinkState.WaitingForLiveLog;
        controller.Tick(600030, time);
        created[^1].Link = XaiverActLiveSession.LinkState.Disconnected;
        controller.Tick(600040, time);
        controller.Tick(800000, time);
        if (created.Count != 6 || controller.NextAttemptAt is not null)
            throw new InvalidOperationException("A connection lost after startup must wait for explicit reconnect.");
        controller.ConnectManually(800010);
        controller.SetAutoConnect(false, 800020);
        controller.Tick(900000, time);
        if (controller.AutoConnect || created.Count != 7 || !created[^1].Closed || controller.NextAttemptAt is not null)
            throw new InvalidOperationException("Turning off the persisted preference must stop and cancel ACT.");
        controller.ConnectManually(900010);
        controller.OnWindowClosed();
        if (!created[^1].Closed) throw new InvalidOperationException("Manual-only connection must stop when the timeline window closes.");
        controller.ConnectManually(903010);
        controller.Dispose();
        controller.SetAutoConnect(true, 903020);
        controller.Tick(999999, time);
        if (!created[^1].Closed || created.Count != 9 || controller.NextAttemptAt is not null)
            throw new InvalidOperationException("Plugin disposal must close live ACT and permanently disable retries.");
        Console.WriteLine("PASS: saved ACT opt-in, background startup, bounded backoff, session disconnect, disabling and disposal.");
    }

    private sealed class FakeConnection : IXaiverActConnection
    {
        public XaiverActLiveSession.LinkState Link = XaiverActLiveSession.LinkState.Connecting;
        public bool Closed { get; private set; }
        public XaiverActLiveSession.Snapshot Current(DateTimeOffset now) => new(Link, false, null, null);
        public void SetLocalIdentity(uint entityId, uint territory, DateTimeOffset now) { }
        public void Dispose() => Closed = true;
    }
}
