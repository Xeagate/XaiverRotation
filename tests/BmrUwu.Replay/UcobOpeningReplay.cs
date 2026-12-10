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
              XaiverUcobOpening.QuickmarchTrio == (uint)AID.QuickmarchTrio &&
              XaiverUcobOpening.GrandOctet == (uint)AID.GrandOctet &&
              XaiverUcobOpening.Plummet == (uint)AID.Plummet &&
              XaiverUcobOpening.BahamutsClaw == (uint)AID.BahamutsClaw &&
              XaiverUcobOpening.PhoenixOid == (uint)OID.Phoenix &&
              XaiverUcobOpening.DownForTheCount == (uint)SID.DownForTheCount &&
              XaiverUcobOpening.Teraflare == (uint)AID.Teraflare &&
              XaiverUcobOpening.FlamesOfRebirth == (uint)AID.FlamesOfRebirth &&
              XaiverUcobOpening.AkhMorn == (uint)AID.AkhMorn &&
              XaiverUcobOpening.MornAfah == (uint)AID.MornAfah &&
              XaiverUcobOpening.Exaflare == (uint)AID.Exaflare, "match pinned source IDs");
        for (long pull = 1; pull <= 2; ++pull)
        {
            opening.Begin(pull);
            if (pull == 2)
                Check(!opening.ObserveEffect(1, 999, 999, (uint)OID.Phoenix, (uint)AID.FlamesOfRebirth, 84),
                    "late event from previous pull cannot advance time");
            opening.ObserveActor(pull, 2, (uint)OID.Twintania, 71, true);
            Check(opening.ObserveCast(pull, 4, 4, 71, (uint)AID.DeathSentence), "Twintania death sentence");
            Check(!opening.ObserveCast(pull, 5, 4, 71, (uint)AID.DeathSentence), "no redisplay for the same cast");
            opening.ObserveActor(pull, 10, (uint)OID.Twintania, 71, false);
            opening.ObserveActor(pull, 11, (uint)OID.NaelGeminus, 72, true);
            Check(opening.Phase == 1, "temporary loss and a helper cannot advance");
            opening.ObserveActor(pull, 12, (uint)OID.Twintania, 71, true);
            opening.ObserveActor(pull, 13, (uint)OID.NaelDeusDarnus, 73, true);
            Check(opening.Phase == 1, "a false departure cannot arm transition");
            opening.ObserveActor(pull, 20, (uint)OID.Twintania, 71, false);
            opening.ObserveActor(pull, 21, (uint)OID.NaelDeusDarnus, 73, false);
            Check(opening.Phase == 1, "Nael must actually be targetable");
            opening.ObserveActor(pull, 30, (uint)OID.NaelDeusDarnus, 73, true);
            opening.Begin(pull);
            Check(opening.Phase == 2 && opening.PhaseTwoAnchor == 30, "confirm handoff exactly once");
            Check(!opening.ObserveCast(pull, 31, 19, 71, (uint)AID.DeathSentence), "late P1 cue excluded");
            Check(opening.ObserveCast(pull, 32, 32, 73, (uint)AID.Ravensbeak), "Nael cue after transition");
            opening.ObserveActor(pull, 40, (uint)OID.NaelDeusDarnus, 73, false, 500);
            Check(!opening.ObserveEffect(pull, 41, 41, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "temporary downtime is not end of Nael");
            opening.ObserveActor(pull, 42, (uint)OID.BahamutPrime, 81, true);
            Check(opening.Phase == 2 && opening.PhaseThreeTransitionAnchor == null, "Bahamut actor alone does not advance");
            opening.ObserveActor(pull, 50, (uint)OID.NaelDeusDarnus, 73, false, 1);
            Check(!opening.ObserveCast(pull, 51, 51, 73, (uint)AID.SeventhUmbralEra), "instant transition action is not a cast");
            Check(!opening.ObserveEffect(pull, 52, 29, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "reject pre-P2 effect");
            Check(!opening.ObserveEffect(pull, 52, 45, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "reject delayed effect from before confirmed retirement");
            Check(!opening.ObserveEffect(pull, 53, 53, (uint)OID.NaelGeminus, (uint)AID.SeventhUmbralEra), "reject unrelated actor");
            Check(opening.ObserveEffect(pull, 54, 54, (uint)OID.Helper, (uint)AID.SeventhUmbralEra), "record transition effect");
            Check(!opening.ObserveEffect(pull, 55, 55, (uint)OID.Helper, (uint)AID.SeventhUmbralEra) &&
                  opening.PhaseThreeTransitionAnchor == 54, "duplicate cannot rewrite anchor");
            opening.ObserveActor(pull, 56, (uint)OID.BahamutPrime, 81, false);
            Check(opening.Phase == 2, "Bahamut is not yet targetable");
            opening.ObserveActor(pull, 60, (uint)OID.BahamutPrime, 81, true);
            Check(opening.Phase == 3 && opening.PhaseThreeAnchor == 60, "Bahamut active phase after verified transition");
            Check(!opening.ObserveCast(pull, 61, 49, 73, (uint)AID.Ravensbeak), "P2 hint cannot replay");
            Check(opening.ObserveCast(pull, 62, 62, 81, (uint)AID.Flatten), "Bahamut tankbuster");
            Check(!opening.ObserveCast(pull, 63, 63, 73, (uint)AID.QuickmarchTrio), "Quickmarch must belong to Bahamut");
            Check(opening.ObserveCast(pull, 65, 65, 81, (uint)AID.QuickmarchTrio) &&
                  !opening.ObserveCast(pull, 66, 65, 81, (uint)AID.QuickmarchTrio), "show Quickmarch exactly once");
            opening.ObserveActor(pull, 67, (uint)OID.Twintania, 71, true);
            Check(opening.Phase == 3, "pre-Octet targetability cannot enter adds");
            Check(opening.ObserveCast(pull, 70, 70, 81, (uint)AID.GrandOctet), "Octet starts phase mechanic, not adds");
            opening.ObserveActor(pull, 71, (uint)OID.Twintania, 71, true);
            Check(opening.Phase == 3, "Octet cast alone cannot enter adds");
            opening.ObserveActor(pull, 72, (uint)OID.BahamutPrime, 81, false);
            opening.ObserveActor(pull, 73, (uint)OID.NaelDeusDarnus, 73, true);
            opening.ObserveActor(pull, 74, (uint)OID.Twintania, 171, true);
            Check(opening.Phase == 3, "wrong actor or instance cannot enter adds");
            opening.ObserveActor(pull, 80, (uint)OID.Twintania, 71, true);
            opening.ObserveActor(pull, 81, (uint)OID.NaelDeusDarnus, 73, true);
            Check(opening.Phase == 4 && opening.PhaseFourAnchor == 80, "Twintania locks adds anchor; Nael cannot move it");
            Check(!opening.ObserveCast(pull, 82, 82, 71, (uint)AID.Plummet), "Plummet is not a CastStart");
            Check(opening.ObserveEffect(pull, 83, 83, (uint)OID.Twintania, (uint)AID.Plummet, 71) &&
                  !opening.ObserveEffect(pull, 84, 83, (uint)OID.Twintania, (uint)AID.Plummet, 71), "adds effect deduplication");
            Check(opening.ObserveEffect(pull, 85, 85, (uint)OID.NaelDeusDarnus, (uint)AID.BahamutsClaw, 73), "Nael claw effect");
            opening.ObserveActor(pull, 90, (uint)OID.Twintania, 71, false, 0);
            opening.ObserveActor(pull, 91, (uint)OID.NaelDeusDarnus, 73, false, 1);
            Check(opening.GoldenTransitionAnchor == null, "one defeated add and temporary downtime cannot open golden transition");
            opening.ObserveActor(pull, 100, (uint)OID.NaelDeusDarnus, 73, false, 0);
            Check(opening.Phase == 4 && opening.GoldenTransitionAnchor == 100 && opening.PhaseFiveAnchor == null, "separate cinematic and active anchors");
            Check(!opening.ObserveEffect(pull, 101, 101, (uint)OID.BahamutPrime, (uint)AID.BecomeGolden, 81), "BecomeGolden alone does not switch");
            Check(!opening.ObserveEffect(pull, 102, 102, (uint)OID.Phoenix, (uint)AID.FlamesOfRebirth, 84), "reject out-of-order rebirth");
            Check(!opening.ObserveStatus(pull, 103, 103, false, (uint)SID.DownForTheCount), "ignore status on unrelated actor");
            Check(opening.ObserveStatus(pull, 104, 104, true, (uint)SID.DownForTheCount), "confirmed party status");
            Check(!opening.ObserveCast(pull, 105, 105, 81, (uint)AID.Teraflare), "Teraflare has no CastStart");
            Check(!opening.ObserveEffect(pull, 106, 106, (uint)OID.BahamutPrime, (uint)AID.Teraflare, 181), "reject wrong Bahamut instance");
            Check(opening.ObserveEffect(pull, 107, 107, (uint)OID.BahamutPrime, (uint)AID.Teraflare, 81), "scripted Teraflare effect");
            Check(!opening.ObserveEffect(pull, 108, 107, (uint)OID.BahamutPrime, (uint)AID.Teraflare, 81), "duplicate Teraflare cannot move the anchor");
            opening.ObserveActor(pull, 109, (uint)OID.BahamutPrime, 81, true);
            Check(opening.Phase == 4, "Bahamut cannot activate before rebirth");
            Check(opening.ObserveEffect(pull, 110, 110, (uint)OID.Phoenix, (uint)AID.FlamesOfRebirth, 84), "Phoenix rebirth effect");
            opening.ObserveActor(pull, 120, (uint)OID.BahamutPrime, 81, true);
            opening.ObserveActor(pull, 121, (uint)OID.BahamutPrime, 81, true);
            Check(opening.Phase == 5 && opening.PhaseFiveAnchor == 120 && opening.GoldenTransitionAnchor == 100, "golden active anchor locks once");
            Check(!opening.ObserveEffect(pull, 122, 85, (uint)OID.NaelDeusDarnus, (uint)AID.BahamutsClaw, 73), "late adds cue cannot replay");
            Check(opening.ObserveCast(pull, 125, 125, 81, (uint)AID.AkhMorn) &&
                  opening.ObserveCast(pull, 130, 130, 81, (uint)AID.MornAfah) &&
                  opening.ObserveCast(pull, 135, 135, 81, (uint)AID.Exaflare), "Golden read-only cast cues");
            opening.Stop(pull);
            opening.Begin(pull);
            Check(opening.Phase == 0 && opening.PhaseFourAnchor == null && opening.GoldenTransitionAnchor == null &&
                  opening.PhaseFiveAnchor == null, "wipe clears anchors and rejects old pull ID");
        }
        Console.WriteLine("PASS: UCoB P1 through active P5; ordered transition effects, no stale adds cues, two pulls.");
    }
}
