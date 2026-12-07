using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUwuEncounterReplayTests
{
    public static void Run()
    {
        var runtime = new XaiverUwuEncounterReplay();
        var pull = new XaiverEncounterScope(5, 539, 44, 51);
        var boss = new XaiverEncounterActor(51, 0x2212, 99, true);
        var mark = new XaiverUwuReplayEvent(XaiverUwuReplayEventKind.TargetIcon, 16, 45);
        var resolve = new XaiverUwuReplayEvent(XaiverUwuReplayEventKind.ActionEffect, 11074, 51);
        XaiverUwuReplayReadout Frame(long time, bool combat = true, bool continuous = true, bool wipe = false,
            XaiverUwuReplayEvent[]? events = null, ulong target = 46) =>
            runtime.Observe(pull, time, combat, wipe, continuous, true, target, [boss], [44, 45, 46], events ?? []);
        void Check(bool passed, string message)
        {
            if (!passed) throw new Exception(message);
        }

        Check(Frame(100, events: [mark]) == new XaiverUwuReplayReadout(XaiverUwuPhase.Garuda, null),
            "Late observation can identify Garuda without claiming the opener.");
        runtime.Reset();
        Frame(200, combat: false);
        Check(Frame(300, events: [mark with { Actor = 999 }]).OpeningMistralSong is null,
            "An unverified party recipient must be ignored.");
        Check(Frame(400, events: [mark]).OpeningMistralSong?.Role == XaiverMistralSongRole.Intercept,
            "A continuous, scoped pull edge admits the marker without a cast snapshot.");
        Check(Frame(500, events: [resolve]).OpeningMistralSong is null &&
            Frame(600, events: [mark]).OpeningMistralSong is null,
            "Same-pull icon reuse cannot start the opener after the resolve.");

        Frame(700, wipe: true);
        Check(Frame(800, events: [mark]).OpeningMistralSong is null, "Wipe alone is not a new pull edge.");
        Frame(900, combat: false);
        Check(Frame(950, events: [mark]).OpeningMistralSong is null,
            "A one-frame combat flag drop does not establish another pull.");
        runtime.Reset();
        Frame(975, combat: false);
        Check(Frame(1000, events: [mark], target: 999).OpeningMistralSong is { Role: null },
            "Unverified boss targets cannot establish off-tank assignment.");
        Check(Frame(1100, continuous: false) == default &&
            Frame(1200, events: [mark]).OpeningMistralSong is null,
            "An explicit gap cannot resurrect a stale marker.");

        runtime.Reset();
        Frame(1300, combat: false);
        Check(Frame(2301, events: [mark]).OpeningMistralSong is null, "A silent gap must not fake a pull edge.");
        runtime.Reset();
        Frame(2400, combat: false);
        Frame(2500);
        for (var time = 3000; time < 17500; time += 500) Frame(time);
        Check(Frame(17500, events: [mark]).OpeningMistralSong is null,
            "Even if both the opener mark and resolution are lost, a late sister icon is not the opener.");

        runtime.Reset();
        Frame(18000, combat: false);
        Frame(18100);
        var other = pull with { Territory = 6 };
        Check(runtime.Observe(other, 18200, true, false, true, true, 46, [boss], [44, 45, 46], [mark])
            .OpeningMistralSong is null, "Changing territory mid-combat must not preserve opener eligibility.");
    }
}
