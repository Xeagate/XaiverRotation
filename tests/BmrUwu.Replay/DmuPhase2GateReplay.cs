using BossMod.Dawntrail.Ultimate.DMU;

// Synthetic replay fixture: no game hooks or absolute encounter times.
internal static class DmuPhase2GateReplay
{
    private sealed class Gate
    {
        private int pull;
        private ulong boss;
        private long? phaseStart;
        private long now;
        private long? death;
        private readonly List<(long Start, long End)> deaths = [];
        private readonly HashSet<(AID Action, long CastStart)> seen = [];

        public void StartPull(int pullId)
        {
            pull = pullId;
            boss = 0;
            phaseStart = null;
            now = 0;
            death = null;
            deaths.Clear();
            seen.Clear();
        }

        public long? PhaseStart => phaseStart;

        public void ObserveBoss(int pullId, long tick, OID oid, ulong instance, bool targetable)
        {
            if (!Advance(pullId, tick)) return;
            if (phaseStart == null && targetable && oid == OID.BossP2 && instance != 0)
            {
                phaseStart = tick;
                boss = instance;
            }
        }

        public void ObserveDeath(int pullId, long tick, bool dead)
        {
            if (!Advance(pullId, tick)) return;
            if (dead) death ??= tick;
            else if (death is long start)
            {
                deaths.Add((start, tick));
                death = null;
            }
        }

        public string? ObserveCast(int pullId, long tick, long castStart, ulong source, AID action)
        {
            if (!Advance(pullId, tick) || phaseStart is not long start ||
                source != boss || castStart < start || castStart > tick) return null;
            string? hint = action switch
            {
                AID.UltimateEmbrace => "雙坦分攤死刑",
                AID.Forsaken => "全團傷害",
                _ => null
            };
            if (hint == null || !seen.Add((action, castStart)) || death != null ||
                deaths.Exists(window => castStart >= window.Start && castStart < window.End)) return null;
            return hint;
        }

        private bool Advance(int pullId, long tick)
        {
            if (pull != pullId || tick < now) return false;
            now = tick;
            return true;
        }
    }

    public static void Run()
    {
        static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("DMU P2 replay: " + scenario);
        }

        var gate = new Gate();
        gate.StartPull(1);
        gate.ObserveBoss(1, 100, (OID)0, 10, false);
        gate.ObserveBoss(1, 200, OID.BossP2, 20, false);
        Check(gate.PhaseStart == null, "P1 departure and a nontargetable P2 actor do not anchor");
        gate.ObserveBoss(1, 300, OID.BossP2, 20, true);
        gate.ObserveBoss(1, 301, OID.BossP2, 20, true);
        Check(gate.PhaseStart == 300, "duplicate targetability cannot move anchor");
        Check(gate.ObserveCast(1, 305, 299, 20, AID.UltimateEmbrace) == null, "reject older cast");
        Check(gate.ObserveCast(1, 310, 310, 10, AID.UltimateEmbrace) == null, "reject wrong actor");
        Check(gate.ObserveCast(1, 311, 311, 20, AID.ForsakenCast) == null, "reject P5 variant");
        Check(gate.ObserveCast(1, 320, 320, 20, AID.UltimateEmbrace) == "雙坦分攤死刑", "read observed shared tankbuster");
        Check(gate.ObserveCast(1, 321, 320, 20, AID.UltimateEmbrace) == null, "deduplicate cast start");
        gate.ObserveDeath(1, 400, true);
        gate.ObserveDeath(1, 450, false);
        Check(gate.ObserveCast(1, 451, 425, 20, AID.Forsaken) == null && gate.PhaseStart == 300,
            "no missed-cast replay after revival; retain anchor");
        Check(gate.ObserveCast(1, 500, 500, 20, AID.Forsaken) == "全團傷害", "new raidwide still appears");
        gate.StartPull(2);
        Check(gate.PhaseStart == null, "wipe clears anchor");
        gate.ObserveBoss(1, 999, OID.BossP2, 20, true);
        Check(gate.PhaseStart == null, "late old-pull actor ignored");
        gate.ObserveBoss(2, 300, OID.BossP2, 20, true);
        Check(gate.ObserveCast(2, 320, 320, 20, AID.UltimateEmbrace) == "雙坦分攤死刑",
            "same source and timestamps do not carry dedup into new pull");
    }
}
