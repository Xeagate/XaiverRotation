using BossMod.Dawntrail.Ultimate.DMU;
using XaiverRotation.Engine;

internal static class DmuTransitionReplay
{
    public static void Run()
    {
        static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("DMU P2-P3: " + scenario);
        }
        Check(XaiverDmuTransitionReplay.BossP2 == (uint)OID.BossP2 && XaiverDmuTransitionReplay.Kefka == (uint)OID.Kefka &&
              XaiverDmuTransitionReplay.Chaos == (uint)OID.Chaos && XaiverDmuTransitionReplay.Exdeath == (uint)OID.Exdeath &&
              XaiverDmuTransitionReplay.Forsaken == (uint)AID.Forsaken && XaiverDmuTransitionReplay.AeroAssault == (uint)AID.AeroIIIAssault &&
              XaiverDmuTransitionReplay.Definition == (uint)AID.DefinitionOfInsanity &&
              XaiverDmuTransitionReplay.DecisiveBattle == (uint)AID.TheDecisiveBattle &&
              XaiverDmuTransitionReplay.BowelsOfAgony == (uint)AID.BowelsOfAgony && XaiverDmuTransitionReplay.ThunderIII == (uint)AID.ThunderIII,
              "verify pinned source IDs");

        var replay = new XaiverDmuTransitionReplay();
        for (long pull = 1; pull <= 2; ++pull)
        {
            replay.Begin(pull);
            void Actor(long tick, OID oid, ulong source, bool targetable, uint? hp = null, uint? maxHp = null)
                => replay.Actor(pull, tick, (uint)oid, source, targetable, hp, maxHp);
            bool Cast(long tick, long started, OID oid, ulong source, AID action)
                => replay.Cast(pull, tick, started, (uint)oid, source, (uint)action);
            if (pull == 2) replay.Actor(1, 99999, (uint)OID.Exdeath, 45, true);
            Actor(10, OID.BossP2, 42, true, 100, 100);
            Check(Cast(20, 20, OID.BossP2, 42, AID.Forsaken), "Forsaken under P2");
            Actor(21, OID.BossP2, 42, false, 100, 100);
            Actor(22, OID.BossP2, 42, false);
            Actor(23, OID.BossP2, 142, false, 50, 100);
            Actor(24, OID.Exdeath, 45, true);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseTwo && replay.DepartureAnchor == null,
                  "full or unknown HP, wrong boss, early Exdeath do not advance");
            Actor(30, OID.BossP2, 42, false, 50, 100);
            Actor(31, OID.Exdeath, 45, false);
            Actor(32, OID.Exdeath, 45, true);
            Check(replay.Stage == XaiverDmuTransitionStage.Intermission && replay.DepartureAnchor == 30 &&
                  replay.DualBossAnchor == null, "departure is separate from active bosses");
            Check(!Cast(33, 29, OID.BossP2, 42, AID.Forsaken), "late P2 cast excluded");
            Check(Cast(40, 40, OID.Kefka, 43, AID.AeroIIIAssault) &&
                  !Cast(41, 40, OID.Kefka, 43, AID.AeroIIIAssault), "Aero cue once");
            Check(!Cast(42, 42, OID.Kefka, 143, AID.DefinitionOfInsanity) &&
                  Cast(45, 45, OID.Kefka, 43, AID.DefinitionOfInsanity), "both casts use the same transition actor");
            Actor(46, OID.Chaos, 44, true);
            Check(!Cast(47, 47, OID.Chaos, 44, AID.TheDecisiveBattle), "no early double boss cues");
            Actor(50, OID.Exdeath, 45, true);
            Actor(51, OID.Exdeath, 45, true);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseThreeActive && replay.DualBossAnchor == 50, "Exdeath locks anchor once");
            Check(Cast(52, 52, OID.Chaos, 44, AID.TheDecisiveBattle) &&
                  Cast(55, 55, OID.Chaos, 44, AID.BowelsOfAgony) &&
                  !Cast(56, 56, OID.Exdeath, 145, AID.ThunderIII) &&
                  Cast(60, 60, OID.Exdeath, 45, AID.ThunderIII), "selected P3 casts bind to observed actors");
            replay.Wipe(pull);
            replay.Begin(pull);
            Check(replay.Stage == XaiverDmuTransitionStage.Idle && replay.DepartureAnchor == null &&
                  replay.DualBossAnchor == null, "wipe resets both anchors and rejects stale pull");
        }
        Console.WriteLine("PASS: DMU P2 departure and P3 dual-boss targetability over two pulls.");
    }
}
