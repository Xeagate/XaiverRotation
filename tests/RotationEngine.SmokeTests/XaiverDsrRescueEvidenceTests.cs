using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverDsrRescueEvidence;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDsrRescueEvidenceTests
{
    public static void Run()
    {
        const uint territory = XaiverDsrRaidPreview.Territory;
        var probe = new XaiverDsrRescueEvidence();
        void Stage(XaiverDsrRescueStage expected, string label)
        {
            if (probe.Stage != expected) throw new Exception("DSR rescue " + label + ": " + probe.Stage);
        }
        if (probe.BeginAfterVerifiedRescueEntry(1122, 1) || !probe.BeginAfterVerifiedRescueEntry(territory, 1))
            throw new Exception("DSR wrong duty or first pull entry");
        probe.Observe(1, 1, [new(31, ThordanP5, true, false), new(12, Spear, false, true)]);
        Stage(XaiverDsrRescueStage.WaitingForSpear, "dead spear alone and early P5 cannot pass");
        probe.Observe(1, 2, [new(11, Spear, true, false), new(12, Spear, true, false)]);
        Stage(XaiverDsrRescueStage.WaitingForSpear, "ambiguous spear");
        probe.Observe(1, 3, [new(11, Spear, true, false)]);
        probe.Observe(1, 4, [new(12, Spear, false, true), new(31, ThordanP5, true, false)]);
        probe.Observe(1, 5, []);
        Stage(XaiverDsrRescueStage.WaitingForSpearTerminal, "wrong instance and absence are not terminal");
        probe.Observe(1, 4, [new(11, Spear, false, true)]);
        Stage(XaiverDsrRescueStage.WaitingForSpearTerminal, "stale sample");
        probe.Observe(1, 6, [new(11, Spear, false, false, ObservedDestroyed: true)]);
        probe.Observe(1, 7, [new(31, ThordanP5, false, false)]);
        Stage(XaiverDsrRescueStage.WaitingForThordan, "true targetability still needed");
        probe.Observe(1, 8, [new(31, ThordanP5, true, true)]);
        Stage(XaiverDsrRescueStage.WaitingForThordan, "dead selectable P5 is not ready");
        probe.Observe(1, 9, [new(31, ThordanP5, true, false)]);
        Stage(XaiverDsrRescueStage.P5Available, "positive rescue and same pull");
        if (probe.ThordanInstance != 31) throw new Exception("DSR P5 identity not retained");
        probe.Reset();
        Stage(XaiverDsrRescueStage.Stopped, "wipe");
        if (probe.BeginAfterVerifiedRescueEntry(territory, 1) || !probe.BeginAfterVerifiedRescueEntry(territory, 2))
            throw new Exception("DSR wipe must require a new generation");
        probe.Observe(1, 10, [new(11, Spear, true, false)]);
        Stage(XaiverDsrRescueStage.WaitingForSpear, "previous pull ignored");
        probe.Observe(2, 11, [new(21, Spear, true, false)]);
        probe.Observe(2, 12, [new(41, Checkpoint, true, false), new(21, Spear, false, true),
            new(31, ThordanP5, true, false)]);
        Stage(XaiverDsrRescueStage.RewindFailed, "explicit checkpoint return wins over conflicting positive samples");
        probe.Observe(2, 13, [new(31, ThordanP5, true, false)]);
        Stage(XaiverDsrRescueStage.RewindFailed, "failed pull never releases");
    }
}
