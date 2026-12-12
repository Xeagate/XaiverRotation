using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverTopRaidPreview;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTopLiveObservationTests
{
    public static void Run()
    {
        var plan = XaiverTimelinePlan.Parse(XaiverTimelinePlan.TopRaidPreviewSource());
        Assert(plan.IsTopRaidPreview && plan.IsObservedRaidPreview && plan.CanArm &&
            plan.Preview.All(c => c.Label.StartsWith("參考｜")), "separate reference/observation mode");
        var p = new XaiverTimelinePlayback();
        var context = new XaiverTimelineContext(1, 31, Territory);
        p.Load(plan);
        Assert(!p.Arm(context with { Territory = 733 }, false), "wrong territory");
        Assert(!p.Arm(context, true), "cannot arm after pull");
        Assert(p.Arm(context, false, true, true, true, true), "can arm outside combat");
        p.Observe(context, false, 1);
        p.ObserveTopRaid([new(500, OmegaP3, true, HelloWorld, 0)]);
        Assert(!p.InProgress && p.Recent.Count == 0, "no observational cues while out of combat");

        p.Observe(context, true, 1000);
        p.ObserveTopRaid([new(500, OmegaP3, true, HelloWorld, 0), new XaiverTopActor(10, Helper, false, RotRed, 0)]);
        Assert(p.Recent.Count == 1 && p.LatestCue?.Label == "Hello, World", "cast polling never invents instant effects");
        p.Observe(context, true, 1400);
        p.ObserveTopRaid([new(500, OmegaP3, true, HelloWorld, 1), new XaiverTopActor(10, Helper, false, TowerRed, 200)]);
        Assert(p.Recent.Count == 2 && p.LatestCue?.Label == "潛在錯誤：下溢", "known helper poll and onset dedup");
        p.Observe(context, true, 1500, isPlayerDead: true);
        p.Observe(context, true, 1600, isPlayerDead: false);
        p.ObserveTopRaid([new(500, OmegaP3, true, CriticalError, 550)]);
        Assert(p.InProgress && p.Recent.Count == 0, "death onset suppressed after revival");
        Assert(p.NextLiveSkill() is null && p.HudOverride is null && p.SongOverride is null &&
            p.JobOptionsFor(context.Job).Count == 0, "observed mode does not execute or write settings");

        var supply = new XaiverTopLiveObservation();
        var hello = supply.Observe([new(81, OmegaP3, true, HelloWorld, 0)], 100, false, _ => false).Single();
        Assert(hello.ExecutableBossCast is { Boss.Phase: 3, Boss.Instance: 81, Cast: HelloWorld, CastOnset: 0 },
            "TOP supplies positively locked live P3 and trigger evidence");
        var firstWindow = hello.ExecutableBossCast!.Value.Boss.AttackWindow;
        supply.Observe([], 180, false, _ => false).ToArray();
        Assert(supply.CurrentAttackableBoss is null, "TOP observation gap invalidates execution window only");
        supply.Observe([new(81, OmegaP3, true)], 260, false, _ => false).ToArray();
        Assert(supply.CurrentAttackableBoss is { } back && back.AttackWindow != firstWindow, "TOP return cannot reuse expired ticket");
        supply.Observe([new(81, OmegaP3, true), new(82, OmegaP3, true)], 340, false, _ => false).ToArray();
        Assert(supply.CurrentAttackableBoss is null, "TOP same-OID ambiguity is not executable");
        var readOnly = supply.Observe([new(83, OmegaP5, true, Delta, 400)], 420, false, _ => false).Single();
        Assert(readOnly.Action == Delta && readOnly.ExecutableBossCast is null && supply.CurrentAttackableBoss is null,
            "TOP trio remains a prompt, not an attack window");
        supply.Reset();
        Assert(supply.CurrentAttackableBoss is null, "TOP reset erases execution supply");

        var adapter = new XaiverTopLiveObservation();
        long time = 0;
        XaiverTopSignal[] Observe(params XaiverTopActor[] actors)
            => adapter.Observe(actors, time += 250, false, _ => false).ToArray();
        Assert(Observe(new XaiverTopActor(500, OmegaP3, true, HelloWorld, 0, Dead: true)).Length == 0 &&
            adapter.Stage == XaiverTopStage.Waiting, "dead selectable sample does not start P3 or cast");
        Observe(new XaiverTopActor(500, OmegaP3, true), new XaiverTopActor(502, OmegaP5, true));
        const ulong gold = 502;
        foreach (var trio in new[] { Delta, Sigma, Omega })
        {
            Assert(Observe(new XaiverTopActor(gold, OmegaP5, true, trio, time)).Single().Action == trio, "trio witnessed");
            Assert(Observe().Length == 0 && Observe(new XaiverTopActor(gold, OmegaP5, true)).Length == 0,
                "missing object is not a confirmed blackout");
            Observe(new XaiverTopActor(gold, OmegaP5, false, Dead: true));
            Assert(Observe(new XaiverTopActor(gold, OmegaP5, true)).Length == 0, "dead sample is not verified blackout");
            Observe(new XaiverTopActor(gold, OmegaP5, false));
            Assert(Observe(new XaiverTopActor(gold, OmegaP5, true)).Length == 1, "explicit blackout and return");
        }
        Observe(new XaiverTopActor(gold, OmegaP5, true, BlindFaith, time));
        const ulong alpha = 901;
        Assert(Observe(new XaiverTopActor(10, Helper, false, BlindFaithPass, time), new XaiverTopActor(alpha, AlphaOmega, true)).Single().Action
            == BlindFaithPass && adapter.Stage == XaiverTopStage.WaitingForAlpha, "same-frame alpha not proof of later transition");
        Assert(Observe(new XaiverTopActor(alpha, AlphaOmega, true)).Length == 0, "repeated early alpha not truth");
        Observe(new XaiverTopActor(alpha, AlphaOmega, false));
        Assert(Observe(new XaiverTopActor(alpha, AlphaOmega, true, Dead: true)).Length == 0 &&
            adapter.Stage == XaiverTopStage.WaitingForAlpha, "dead Alpha cannot release P6");
        Assert(Observe(new XaiverTopActor(alpha, AlphaOmega, true)).Single().Label == "P6 阿爾法歐米茄可打", "later explicit alpha");
        Assert(Observe(new XaiverTopActor(902, AlphaOmega, true, CosmoMemory, time)).Length == 0 &&
            Observe(new XaiverTopActor(alpha, AlphaOmega, true, CosmoMemory, time)).Single()
                .ExecutableBossCast is { Boss.Phase: 6, Boss.Instance: alpha, Cast: CosmoMemory },
            "P6 casts and execution evidence are bound to actual actor");

        p.Observe(context, false, 1700);
        p.ObserveTopRaid([new(500, OmegaP3, true, HelloWorld, 0)]);
        Assert(!p.IsArmed && p.Recent.Count == 0 && p.Arm(context, false), "ends on combat exit and re-arms for new attempt");
    }

    private static void Assert(bool value, string label)
    {
        if (!value) throw new Exception("TOP live: " + label);
    }
}
