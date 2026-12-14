using Gate = XaiverRotation.Engine.XaiverDmuBombDecisionGate;

internal static class XaiverDmuBombDecisionGateTests
{
    internal static void Run()
    {
        var k = new Gate.Instance(1, 10, 0x40000012, 1);
        var start = new Gate.Frame(1363, 1094, true, true, k, 1000, 4000, 1, Gate.Mode.Stay, true);
        var end = start with { TickMs = 1125, MatchingEffects = 0,
            End = Gate.EndReason.VerifiedNormalRemoval, ControllerAppliedForInstance = true };
        Check(new Gate().Step(start with { AssignmentVerified = false }) == Gate.Signal.ObserveOnly, "unverified mode");
        Check(new Gate().Step(start with { Territory = 698, Duty = 259 }) == Gate.Signal.ObserveOnly, "O4S excluded");
        Check(new Gate().Step(start with { Assigned = Gate.Mode.Move }) == Gate.Signal.KeepMoving, "verified motion");
        Check(new Gate().Step(start with { Key = k with { Source = 0 } }) == Gate.Signal.ObserveOnly, "unknown source");
        Check(new Gate().Step(start with { MatchingEffects = 2 }) == Gate.Signal.ObserveOnly, "duplicate effect");
        Check(new Gate().Step(end) == Gate.Signal.ObserveOnly, "no acquired lease");

        var g = new Gate();
        Check(g.Step(start) == Gate.Signal.KeepStill, "verified stay");
        Check(g.Step(end) == Gate.Signal.ConfirmedRelease, "verified same-instance normal removal and receipt");
        Check(g.Step(end with { TickMs = 1250 }) == Gate.Signal.ObserveOnly, "duplicate release");
        Check(g.Step(start with { TickMs = 1375 }) == Gate.Signal.ObserveOnly, "old wave cannot reopen");

        Gate.Frame[] invalidEnds =
        [
            end with { Key = k with { Player = 11 } },
            end with { Key = k with { Wave = 2 } },
            end with { Key = k with { Source = 0x40000013 } },
            end with { AliveAndInCombat = false },
            end with { ControllerAppliedForInstance = false },
            end with { MatchingEffects = 1 },
            end with { End = Gate.EndReason.Death },
            end with { End = Gate.EndReason.LostEvidence },
            end with { End = Gate.EndReason.Transition },
            end with { End = Gate.EndReason.None },
            end with { TickMs = 1600 },
            end with { TickMs = 1000 },
        ];
        foreach (var invalid in invalidEnds)
        {
            g = new Gate();
            g.Step(start);
            Check(g.Step(invalid) == Gate.Signal.ObserveOnly, $"no synthetic release: {invalid}");
            Check(g.Step(end with { TickMs = 1750 }) == Gate.Signal.ObserveOnly, "late removal cannot resume");
        }

        g = new Gate();
        var shortStart = start with { ExpectedEndMs = 1120 };
        g.Step(shortStart);
        Check(g.Step(end with { ExpectedEndMs = 1120, End = Gate.EndReason.None }) == Gate.Signal.ObserveOnly, "deadline alone cannot release");
        g = new Gate();
        g.Step(shortStart);
        Check(g.Step(end with { ExpectedEndMs = 1120 }) == Gate.Signal.ConfirmedRelease, "verified receipt may arrive shortly after timer");
        g = new Gate();
        g.Step(shortStart);
        Check(g.Step(end with { ExpectedEndMs = 1120, TickMs = 1380 }) == Gate.Signal.ObserveOnly, "late removal outside 250ms evidence allowance");
        g = new Gate();
        g.Step(start);
        Check(g.Step(start with { TickMs = 1125, ExpectedEndMs = 4100 }) == Gate.Signal.ObserveOnly, "refresh invalidates");
        Check(g.Step(start with { TickMs = 1250, Key = k with { Wave = 2 } }) == Gate.Signal.KeepStill, "fresh second wave");
        Check(g.Step(start with { TickMs = 1375, Key = k with { Encounter = 2 } }) == Gate.Signal.KeepStill, "new pull");
        Check(g.Step(end with { TickMs = 1500 }) == Gate.Signal.ObserveOnly, "late prior-pull event");
        Console.WriteLine("PASS: DMU P4 decision gate fails closed without verified same-instance evidence.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("DMU decision gate: " + message);
    }
}
