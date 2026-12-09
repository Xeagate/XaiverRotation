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
              XaiverUcobOpening.Ravensbeak == (uint)AID.Ravensbeak, "match pinned source IDs");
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
        opening.Begin(2);
        opening.ObserveActor(1, 999, (uint)OID.NaelDeusDarnus, 73, true);
        Check(opening.Phase == 1 && opening.PhaseTwoAnchor == null, "fresh pull and reject old event");
        Console.WriteLine("PASS: UCoB production opening state, Twintania to Nael and fresh pull.");
    }
}
