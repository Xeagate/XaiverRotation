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
        Check(XaiverDmuTransitionReplay.KefkaP4 == (uint)OID.KefkaP4 &&
              XaiverDmuTransitionReplay.KefkaP4 == (uint)OID.Kefka1P3 &&
              XaiverDmuTransitionReplay.KefkaSays == (uint)AID.KefkaSays &&
              XaiverDmuTransitionReplay.MysteryMagic == (uint)AID.MysteryMagic, "verify shared OID and P4 casts");
        Check(XaiverDmuTransitionReplay.KefkaP5 == (uint)OID.KefkaP5 &&
              XaiverDmuTransitionReplay.UltimaRepeater == (uint)AID.UltimaRepeaterCast &&
              XaiverDmuTransitionReplay.ChaoticFlood == (uint)AID.ChaoticFlood &&
              XaiverDmuTransitionReplay.Celestriad == (uint)AID.Celestriad &&
              XaiverDmuTransitionReplay.StrayApocalypse == (uint)AID.StrayApocalypseCast &&
              XaiverDmuTransitionReplay.MaddeningOrchestra == (uint)AID.MaddeningOrchestra &&
              XaiverDmuTransitionReplay.ForsakenP5 == (uint)AID.ForsakenCast &&
              XaiverDmuTransitionReplay.ForsakenEnrage == (uint)AID._Ability_ForsakenNull, "match pinned P5 casts");

        var replay = new XaiverDmuTransitionReplay();
        for (long pull = 1; pull <= 2; ++pull)
        {
            replay.Begin(pull);
            void Actor(long tick, OID oid, ulong source, bool targetable, uint? hp = null, uint? maxHp = null, bool destroyed = false)
                => replay.Actor(pull, tick, (uint)oid, source, targetable, hp, maxHp, destroyed);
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
            Actor(61, OID.Kefka1P3, 60, true, 100, 100);
            Check(!Cast(62, 62, OID.Kefka1P3, 60, AID.KefkaSays), "shared OID cannot emit P4 cues in P3");
            Actor(63, OID.Chaos, 44, false, 0, 100);
            Actor(64, OID.Exdeath, 45, false, 40, 100);
            Actor(65, OID.KefkaP4, 61, true, 90, 100);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseThreeActive && replay.DualBossExitAnchor == null,
                  "only one death plus other actor downtime is not departure");
            Actor(68, OID.Exdeath, 145, false, 0, 100);
            Check(replay.DualBossExitAnchor == null, "wrong Exdeath instance cannot retire the second boss");
            Actor(70, OID.Exdeath, 45, false, destroyed: true);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseFourIntermission && replay.DualBossExitAnchor == 70 &&
                  replay.PhaseFourAnchor == null, "both verified exits enter P4 downtime only");
            Actor(71, OID.KefkaP4, 60, true, 80, 100);
            Actor(72, OID.KefkaP4, 61, true, 80, 100);
            Check(replay.PhaseFourAnchor == null, "stale shared actors still targetable do not qualify");
            if (pull == 1)
            {
                Actor(74, OID.KefkaP4, 60, false, 80, 100);
                Actor(75, OID.KefkaP4, 60, true, 80, 100);
            }
            else
            {
                Actor(75, OID.KefkaP4, 62, true, 80, 100);
            }
            ulong p4Actor = pull == 1 ? 60u : 62u;
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseFourActive && replay.PhaseFourAnchor == 75,
                  "observed rising edge or distinct new actor anchors the phase");
            Actor(76, OID.KefkaP4, 61, true, 70, 100);
            Check(!Cast(77, 60, OID.Exdeath, 45, AID.ThunderIII) &&
                  !Cast(78, 78, OID.KefkaP4, 61, AID.KefkaSays) &&
                  Cast(80, 80, OID.KefkaP4, p4Actor, AID.KefkaSays) &&
                  !Cast(81, 80, OID.KefkaP4, p4Actor, AID.KefkaSays) &&
                  Cast(85, 85, OID.KefkaP4, p4Actor, AID.MysteryMagic) && replay.PhaseFourAnchor == 75,
                  "selected P4 casts bind only to confirmed actor; no duplicates or old cues");
            Actor(90, OID.KefkaP4, p4Actor, false, 40, 100);
            Actor(91, OID.KefkaP5, 76, true, 100, 100);
            Actor(92, OID.KefkaP4, 61, false, destroyed: true);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseFourActive && replay.PhaseFourExitAnchor == null,
                  "untargetable or dead wrong actor is not phase exit");
            Actor(95, OID.KefkaP4, p4Actor, false, 0, 100);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseFiveIntermission && replay.PhaseFourExitAnchor == 95,
                  "confirmed defeated actor starts downtime");
            Actor(96, OID.KefkaP5, 76, true, 100, 100);
            Check(replay.PhaseFiveAnchor == null &&
                  !Cast(97, 97, OID.KefkaP5, 76, AID.UltimaRepeaterCast), "stale actor cannot activate P5 or show its opening cast");
            Actor(100, OID.KefkaP5, 77, true, 100, 100);
            Actor(101, OID.KefkaP5, 77, true, 99, 100);
            Check(replay.Stage == XaiverDmuTransitionStage.PhaseFiveActive && replay.PhaseFiveAnchor == 100, "new P5 actor locks exactly once");
            Check(!Cast(102, 85, OID.KefkaP4, p4Actor, AID.MysteryMagic) &&
                  !Cast(103, 103, OID.KefkaP5, 77, AID.ForsakenCast) &&
                  !Cast(104, 104, OID.KefkaP5, 76, AID.UltimaRepeaterCast), "reject old, pre-opener or wrong-instance casts");
            Check(Cast(110, 110, OID.KefkaP5, 77, AID.UltimaRepeaterCast) &&
                  !Cast(111, 110, OID.KefkaP5, 77, AID.UltimaRepeaterCast) &&
                  Cast(120, 120, OID.KefkaP5, 77, AID.ChaoticFlood) &&
                  Cast(130, 130, OID.KefkaP5, 77, AID.Celestriad) &&
                  Cast(135, 135, OID.KefkaP5, 77, AID.UltimaRepeaterCast) &&
                  Cast(140, 140, OID.KefkaP5, 77, AID.StrayApocalypseCast) &&
                  Cast(150, 150, OID.KefkaP5, 77, AID.MaddeningOrchestra) &&
                  Cast(160, 160, OID.KefkaP5, 77, AID.ForsakenCast) &&
                  Cast(170, 170, OID.KefkaP5, 77, AID._Ability_ForsakenNull),
                  "selected P5 cast sequence through enrage, including recurring repeater");
            replay.Wipe(pull);
            replay.Begin(pull);
            Check(replay.Stage == XaiverDmuTransitionStage.Idle && replay.DepartureAnchor == null &&
                  replay.DualBossAnchor == null && replay.DualBossExitAnchor == null && replay.PhaseFourAnchor == null &&
                  replay.PhaseFourExitAnchor == null && replay.PhaseFiveAnchor == null, "wipe resets both anchors and rejects stale pull");
        }
        Console.WriteLine("PASS: DMU P2 through P5 enrage cast; ordered boss handoffs and two pulls.");
    }
}
