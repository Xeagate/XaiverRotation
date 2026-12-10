using XaiverRotation.Engine;
using BossMod.Stormblood.Ultimate.UCOB;

internal static class UcobOpeningReplay
{
    public static void Run()
    {
        static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("UCoB opening: " + scenario);
        }
        var opening = new XaiverUcobOpening();
        Check(XaiverUcobOpening.TwintaniaOid == (uint)OID.Twintania &&
              XaiverUcobOpening.NaelOid == (uint)OID.NaelDeusDarnus &&
              XaiverUcobOpening.DeathSentence == (uint)AID.DeathSentence &&
              XaiverUcobOpening.Ravensbeak == (uint)AID.Ravensbeak &&
              XaiverUcobOpening.BahamutPrimeOid == (uint)OID.BahamutPrime &&
              XaiverUcobOpening.TransitionHelperOid == (uint)OID.Helper &&
              XaiverUcobOpening.SeventhUmbralEra == (uint)AID.SeventhUmbralEra &&
              XaiverUcobOpening.Flatten == (uint)AID.Flatten &&
              XaiverUcobOpening.QuickmarchTrio == (uint)AID.QuickmarchTrio, "match pinned source IDs");
        opening.Begin(1);
        opening.ObserveActor(1, 2, (uint)OID.Twintania, 71, true);
        Check(opening.ObserveCast(1, 4, 4, 71, (uint)AID.DeathSentence), "Twintania death sentence");
        Check(!opening.ObserveCast(1, 5, 4, 71, (uint)AID.DeathSentence), "no redisplay for the same cast");
        opening.ObserveActor(1, 10, (uint)OID.Twintania, 71, false);
        opening.ObserveActor(1, 11, (uint)OID.NaelGeminus, 72, true);
        Check(opening.Phase == 1, "temporary loss and a helper cannot advance");
        opening.ObserveActor(1, 12, (uint)OID.Twintania, 71, true);
        opening.ObserveActor(1, 13, (uint)OID.NaelDeusDarnus, 73, true);
        Check(opening.Phase == 1, "a false departure cannot arm transition");
        opening.ObserveActor(1, 20, (uint)OID.Twintania, 71, false);
        opening.ObserveActor(1, 21, (uint)OID.NaelDeusDarnus, 73, false);
        Check(opening.Phase == 1, "Nael must actually be targetable");
        opening.ObserveActor(1, 30, (uint)OID.NaelDeusDarnus, 73, true);
        opening.Begin(1);
        Check(opening.Phase == 2 && opening.PhaseTwoAnchor == 30, "confirm handoff exactly once");
        Check(!opening.ObserveCast(1, 31, 19, 71, (uint)AID.DeathSentence), "late P1 cue excluded");
        Check(opening.ObserveCast(1, 32, 32, 73, (uint)AID.Ravensbeak), "Nael cue after transition");
        opening.ObserveActor(1, 40, (uint)OID.NaelDeusDarnus, 73, false, 500);
        Check(!opening.ObserveEffect(1, 41, 41, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "temporary downtime is not end of Nael");
        opening.ObserveActor(1, 42, (uint)OID.BahamutPrime, 81, true);
        Check(opening.Phase == 2 && opening.PhaseThreeTransitionAnchor == null, "Bahamut actor alone does not advance");
        opening.ObserveActor(1, 50, (uint)OID.NaelDeusDarnus, 73, false, 1);
        Check(!opening.ObserveCast(1, 51, 51, 73, (uint)AID.SeventhUmbralEra), "instant transition action is not a cast");
        Check(!opening.ObserveEffect(1, 52, 29, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "reject pre-P2 effect");
        Check(!opening.ObserveEffect(1, 52, 45, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "reject delayed effect from before confirmed retirement");
        Check(!opening.ObserveEffect(1, 53, 53, (uint)OID.NaelGeminus, (uint)AID.SeventhUmbralEra), "reject unrelated actor");
        Check(opening.ObserveEffect(1, 54, 54, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "record transition effect");
        Check(!opening.ObserveEffect(1, 55, 55, (uint)OID.Helper, (uint)AID.SeventhUmbralEra) &&
              opening.PhaseThreeTransitionAnchor == 54, "duplicate cannot rewrite anchor");
        opening.ObserveActor(1, 56, (uint)OID.BahamutPrime, 81, false);
        Check(opening.Phase == 2, "Bahamut is not yet targetable");
        opening.ObserveActor(1, 60, (uint)OID.BahamutPrime, 81, true);
        Check(opening.Phase == 3 && opening.PhaseThreeAnchor == 60, "Bahamut active phase after verified transition");
        Check(!opening.ObserveCast(1, 61, 49, 73, (uint)AID.Ravensbeak), "P2 hint cannot replay");
        Check(opening.ObserveCast(1, 62, 62, 81, (uint)AID.Flatten), "Bahamut tankbuster");
        Check(!opening.ObserveCast(1, 63, 63, 73, (uint)AID.QuickmarchTrio), "Quickmarch must belong to Bahamut");
        Check(opening.ObserveCast(1, 65, 65, 81, (uint)AID.QuickmarchTrio) &&
              !opening.ObserveCast(1, 66, 65, 81, (uint)AID.QuickmarchTrio), "show Quickmarch exactly once");
        opening.Begin(2);
        opening.ObserveActor(1, 999, (uint)OID.NaelDeusDarnus, 73, true);
        Check(opening.Phase == 1 && opening.PhaseTwoAnchor == null && opening.PhaseThreeAnchor == null && opening.PhaseThreeTransitionAnchor == null, "fresh pull and reject old event");
        Console.WriteLine("PASS: UCoB production opening state, P1 through P3 Bahamut, transition faults and fresh pull.");
    }
}
