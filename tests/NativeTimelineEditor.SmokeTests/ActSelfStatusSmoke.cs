using System.Text.Json;
using XaiverRotation.Engine;

internal static class ActSelfStatusSmoke
{
    private const uint Self = 0x10001234;
    private static readonly DateTimeOffset Time = new(2026, 12, 14, 3, 0, 0, TimeSpan.FromHours(8));
    private static byte[] Zone(uint zoneID) => JsonSerializer.SerializeToUtf8Bytes(new { type = "ChangeZone", zoneID });
    private static byte[] Actor(uint charID) => JsonSerializer.SerializeToUtf8Bytes(new { type = "ChangePrimaryPlayer", charID, charName = "unused" });
    private static byte[] Event(string t, int sec, string effect, uint target, string duration = "16.00")
    {
        var at = Time.AddSeconds(sec).ToString("yyyy-MM-dd'T'HH:mm:ss.fffffffzzz");
        var rawLine = $"{t}|{at}|{effect}|unused|{duration}|40001234|unused|{target:X8}|unused|0|1000|1000|hash";
        return JsonSerializer.SerializeToUtf8Bytes(new { type = "LogLine", rawLine });
    }

    public static void Run()
    {
        var e = new XaiverActLiveSession.Events();
        var mine = new XaiverActSelfStatus.Scope(Self, 698, Time);
        void Feed(byte[] b, int sec, XaiverActSelfStatus.Scope? local)
        {
            if (!e.Accept(b, Time.AddSeconds(sec), local))
                throw new InvalidOperationException("The official OverlayPlugin event envelope must parse.");
        }
        void NoProof()
        {
            if (e.Snapshot.SelfStatus is not null) throw new InvalidOperationException("Ambiguous status was treated as confirmed.");
        }

        Feed(Zone(698), 0, mine);
        Feed(Event("26", 1, "568", Self), 1, mine);
        NoProof(); // no ACT primary player yet
        Feed(Actor(Self + 1), 1, mine);
        Feed(Event("26", 2, "568", Self), 2, mine);
        NoProof(); // ACT bound to another character
        Feed(Actor(Self), 2, mine);
        Feed(Event("26", 3, "568", Self), 3, mine with { Territory = 1363 });
        NoProof(); // ACT and client must agree on duty
        Feed(Event("26", 3, "568", Self + 1), 3, mine);
        NoProof(); // another target
        Feed(Event("26", 4, "15AA", Self), 4, mine);
        NoProof(); // different encounter's effect
        Feed(Event("26", 5, "568", Self, "unknown"), 5, mine);
        NoProof(); // malformed duration
        Feed(Event("26", 6, "568", Self), 6, mine);
        if (e.Snapshot.SelfStatus is not { Kind: XaiverActSelfStatus.ConfirmedKind.Gained } gain ||
            gain.EstimatedEnd != Time.AddSeconds(22)) throw new InvalidOperationException("Expected a confirmed O4S gain and estimated duration.");
        Feed(Event("26", 6, "568", Self, "42"), 7, mine);
        if (e.Snapshot.SelfStatus != gain) throw new InvalidOperationException("Duplicate must not reset duration.");
        Feed(Event("30", 5, "568", Self), 8, mine);
        if (e.Snapshot.SelfStatus != gain) throw new InvalidOperationException("Late removal from a prior application must not replace a gain.");
        Feed(Event("30", 8, "568", Self), 8, mine);
        if (e.Snapshot.SelfStatus?.Kind != XaiverActSelfStatus.ConfirmedKind.Removed)
            throw new InvalidOperationException("ACT removal must be explicit, not inferred from timer expiry.");

        // Same game client returning to the same local identity is still a new scope.
        var relog = mine with { ValidSince = Time.AddSeconds(9) };
        Feed(Event("20", 9, "568", Self), 9, relog);
        NoProof();
        Feed(Event("26", 8, "568", Self), 9, relog);
        NoProof();
        var dmu = new XaiverActSelfStatus.Scope(Self, 1363, Time.AddSeconds(10));
        Feed(Zone(1363), 10, dmu);
        Feed(Actor(Self), 10, dmu);
        Feed(Event("26", 11, "566", Self), 11, dmu);
        NoProof(); // unknown status deliberately not treated as a bomb
        Feed(Event("26", 12, "15AA", Self, "76.00"), 12, dmu);
        if (e.Snapshot.SelfStatus is not { EffectId: 0x15AA, Kind: XaiverActSelfStatus.ConfirmedKind.Gained } dmuGain ||
            dmuGain.EstimatedEnd != Time.AddSeconds(88)) throw new InvalidOperationException("DMU true Acceleration Bomb absent.");
        Feed(Event("20", 29, "15AA", Self), 29, dmu);
        Feed(Event("20", 48, "15AA", Self), 48, dmu);
        Feed(Event("20", 65, "15AA", Self), 65, dmu);
        Feed(Event("20", 82, "15AA", Self), 82, dmu);
        Feed(Event("20", 89, "15AA", Self), 89, dmu);
        if (e.Snapshot.SelfStatus?.Kind != XaiverActSelfStatus.ConfirmedKind.Gained)
            throw new InvalidOperationException("Estimated expiry alone must not invent a removal.");
        Feed(Event("20", 111, "15AA", Self), 111, dmu);
        NoProof(); // continuity gap
        Feed(Event("26", 97, "15AA", Self), 112, dmu);
        NoProof(); // stale incoming status
        Feed(Event("26", 113, "15AA", Self), 113, null);
        NoProof(); // game-side identity unavailable
        Console.WriteLine("PASS: ACT self status, official 26/30 shape, identity and encounter gates, duplicates, expiry without removal and invalidation.");
    }
}
