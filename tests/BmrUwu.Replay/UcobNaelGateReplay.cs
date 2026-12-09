using BossMod.Stormblood.Ultimate.UCOB;

// Test-only event contract. The adapter that supplies confirmed encounter
// phase events and pull identifiers is intentionally not part of this replay.
internal static class UcobNaelGateReplay
{
    private sealed class NaelObservation
    {
        private int pull;
        private ulong nael;
        private long? anchor;
        private bool retired;
        private long latest;
        private readonly HashSet<long> acceptedCasts = [];

        public long? Anchor => anchor;

        public void Begin(int pullId)
        {
            pull = pullId;
            nael = 0;
            anchor = null;
            retired = false;
            latest = 0;
            acceptedCasts.Clear();
        }

        public void ActorObserved(int pullId, long received, OID oid, ulong instance, bool targetable)
        {
            if (!Accept(pullId, received) || retired || anchor != null ||
                oid != OID.NaelDeusDarnus || instance == 0 || !targetable)
                return;
            nael = instance;
            anchor = received;
        }

        public void ConfirmPhaseExit(int pullId, long received)
        {
            if (!Accept(pullId, received)) return;
            retired = true;
            nael = 0;
            anchor = null;
            acceptedCasts.Clear();
        }

        public bool ObserveCastStart(int pullId, long received, long started, ulong source, AID action)
            => Accept(pullId, received) && !retired && anchor is long entered &&
               source == nael && action == AID.Ravensbeak && started >= entered &&
               started <= received && acceptedCasts.Add(started);

        private bool Accept(int pullId, long received)
        {
            if (pullId != pull || received < latest) return false;
            latest = received;
            return true;
        }
    }

    public static void Run()
    {
        static void Check(bool ok, string scenario)
        {
            if (!ok) throw new InvalidOperationException("UCoB Nael replay: " + scenario);
        }

        var replay = new NaelObservation();
        replay.Begin(1);
        replay.ActorObserved(1, 100, OID.NaelGeminus, 99, true);
        replay.ActorObserved(1, 120, OID.NaelDeusDarnus, 71, false);
        Check(replay.Anchor == null, "ignore helper and pre-entry untargetable Nael");
        replay.ActorObserved(1, 150, OID.NaelDeusDarnus, 71, true);
        replay.ActorObserved(1, 151, OID.NaelDeusDarnus, 71, true);
        Check(replay.Anchor == 150, "anchor once on the targetable main actor");
        Check(!replay.ObserveCastStart(1, 155, 149, 71, AID.Ravensbeak), "ignore pre-anchor cast");
        Check(!replay.ObserveCastStart(1, 160, 160, 99, AID.Ravensbeak), "ignore wrong source");
        Check(!replay.ObserveCastStart(1, 165, 165, 71, AID.BahamutsClaw), "instant claw is not a cast-start cue");
        Check(replay.ObserveCastStart(1, 170, 170, 71, AID.Ravensbeak), "first observed Ravensbeak");
        Check(!replay.ObserveCastStart(1, 171, 170, 71, AID.Ravensbeak), "duplicate cast suppressed");
        replay.ActorObserved(1, 180, OID.NaelDeusDarnus, 71, false);
        Check(replay.Anchor == 150, "targetability alone does not confirm exit");
        replay.ConfirmPhaseExit(1, 200);
        replay.ActorObserved(1, 205, OID.NaelDeusDarnus, 71, true);
        Check(replay.Anchor == null && !replay.ObserveCastStart(1, 210, 190, 71, AID.Ravensbeak),
            "confirmed phase exit rejects both late actor observations and old cast cues");
        replay.Begin(2);
        replay.ActorObserved(1, 999, OID.NaelDeusDarnus, 71, true);
        replay.ActorObserved(2, 150, OID.NaelDeusDarnus, 71, true);
        Check(replay.Anchor == 150 && replay.ObserveCastStart(2, 170, 170, 71, AID.Ravensbeak),
            "same instance and relative time work after a fresh pull");
        Console.WriteLine("PASS: UCoB Nael P2 actor, Ravensbeak, duplicate cast, phase exit, and fresh pull.");
    }
}
