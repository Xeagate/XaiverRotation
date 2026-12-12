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
        NativeSource();
    }

    private static void NativeSource()
    {
        const uint left = XaiverDsrRaidPreview.LeftEye, right = XaiverDsrRaidPreview.RightEye;
        static XaiverDsrActor Sample(ulong id, uint oid, bool dead, bool targetable = false, uint cast = 0, long onset = -1)
            => new(id, oid, dead, cast, onset, Targetable: targetable, NativeSnapshot: true);
        var observer = new XaiverDsrRaidPreview();
        observer.Reset();
        observer.Observe(100, [Sample(10, left, false), Sample(11, right, false), Sample(12, 0x3147, false)], false);
        observer.Observe(200, [Sample(10, left, true), Sample(11, right, true)], false);
        observer.Observe(300, [Sample(60, Spear, true), Sample(70, ThordanP5, false, true)], false);
        if (observer.CurrentAttackableBoss is not null) throw new Exception("DSR disappearance cannot prove all three terminal.");
        observer.Observe(400, [Sample(12, 0x3147, true), Sample(60, Spear, false, true)], false);
        observer.Observe(500, [Sample(61, Spear, true), Sample(70, ThordanP5, false, true)], false);
        if (observer.CurrentAttackableBoss is not null) throw new Exception("DSR wrong spear does not unlock P5.");
        observer.Observe(600, [Sample(60, Spear, true), Sample(70, ThordanP5, false)], false);
        if (observer.CurrentAttackableBoss is not null) throw new Exception("DSR P5 still untargetable.");
        var verified = observer.Observe(700, [Sample(70, ThordanP5, false, true, 27526, 690)], false).Single();
        if (verified.ExecutableBossCast is not { Boss.Phase: 5, Boss.Instance: 70, Cast: 27526, CastOnset: 690 })
            throw new Exception("DSR missing positive scoped P5 evidence.");
        observer.Observe(800, [Sample(70, ThordanP5, false, true), Sample(90, XaiverDsrRaidPreview.NidhoggP6, false, true)], false);
        observer.Observe(900, [Sample(70, ThordanP5, false, true)], false);
        if (observer.CurrentAttackableBoss is not null)
            throw new Exception("DSR P6 arrival permanently closes former P5 execution window.");
        observer.Reset();
        observer.Observe(100, [Sample(70, ThordanP5, false, true)], false);
        if (observer.CurrentAttackableBoss is not null) throw new Exception("DSR late phase cannot open next pull.");
    }
}
