using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

public static class XaiverFruLiveObservationTests
{
    public static void Run()
    {
        const uint fatebreaker = XaiverFruRaidPreview.Fatebreaker, p2 = XaiverFruRaidPreview.ShivaP2,
            ice = XaiverFruRaidPreview.IceVeil, p3 = XaiverFruRaidPreview.GaiaP3,
            shiva4 = XaiverFruRaidPreview.ShivaP4, gaia4 = XaiverFruRaidPreview.GaiaP4;
        var plan = XaiverTimelinePlan.Parse(XaiverTimelinePlan.FruRaidPreviewSource());
        if (!plan.CanArm || !plan.IsObservedRaidPreview || !plan.IsFruRaidPreview || plan.Territory != 1238 ||
            plan.Preview.Any(x => !x.Label.StartsWith("參考｜")))
            throw new Exception("FRU observed plan leaked reference playback or has invalid scope.");
        var session = new XaiverTimelinePlayback();
        session.Load(plan);
        var context = new XaiverTimelineContext(77, 31, 1238);
        if (session.Arm(new(77, 31, 979), false) ||
            !session.Arm(context, false, useHudSettings: true, useLiveSkills: true, useJobOptions: true))
            throw new Exception("FRU observer must arm before combat in its duty only.");

        session.Observe(context, true, 1000);
        session.ObserveFruRaid([new(100, fatebreaker, true, false, 40144, 0)], false);
        session.Observe(context, true, 1100);
        session.ObserveFruRaid([new(100, fatebreaker, true, false, 40144, 8)], false);
        if (session.Recent.Count(c => c.Label == "暴風破") != 1)
            throw new Exception("FRU polling repeated a cast.");
        session.Observe(context, true, 2000);
        session.ObserveFruRaid([new(200, p2, true, false, 40224, 999)], false);
        session.Observe(context, false, 2100);
        session.ObserveFruRaid([new(302, ice, false, false), new(300, ice, false, false)], false);
        session.ObserveFruRaid([new(302, ice, false, true), new(400, p3, true, false)], false);
        if (session.Recent.Any(c => c.Label.Contains("P3｜")))
            throw new Exception("FRU ambiguous Ice Veil sample must not pick a terminal identity by order.");
        session.ObserveFruRaid([new(300, ice, false, false)], false);
        session.Observe(context, false, 2200);
        session.ObserveFruRaid([new(301, ice, false, false)], false);
        session.ObserveFruRaid([new(301, ice, false, true), new(400, p3, true, false)], false);
        if (!session.InProgress || session.Recent.Any(c => c.Label.Contains("P3｜")))
            throw new Exception("FRU requires positive same-instance ice death.");
        session.Observe(context, true, 2300);
        session.ObserveFruRaid([new(300, ice, false, true), new(400, p3, false, false)], false);
        if (session.Recent.Any(c => c.Label.Contains("P3｜")))
            throw new Exception("FRU did not wait for native P3 targetability.");
        session.Observe(context, true, 2400);
        session.ObserveFruRaid([new(400, p3, true, false)], false);
        if (session.Recent.All(c => c.Label != "P3｜蓋婭可選取"))
            throw new Exception("FRU omitted confirmed P3 targetability.");

        session.Observe(context, true, 2500);
        session.ObserveFruRaid([new(500, shiva4, true, false)], false);
        session.Observe(context, true, 2600, isPlayerDead: true);
        session.ObserveFruRaid([new(500, shiva4, false, false), new(600, gaia4, true, false)], false);
        session.Observe(context, true, 2700, isPlayerDead: false);
        session.ObserveFruRaid([new(500, shiva4, false, false), new(600, gaia4, true, false, 40298, 1650)], false);
        if (!session.InProgress || session.Recent.Any(c => c.Label.Contains("雙王") || c.Label.Contains("時間結晶")) ||
            session.NextLiveSkill() is not null || session.JobOptionsFor(31).Count != 0 || session.HudOverride is not null)
            throw new Exception("FRU leaked stale hints or mutable actions.");
        session.Stop("合成團滅");
        session.Arm(context, false);
        session.Observe(context, true, 3000);
        session.ObserveFruRaid([new(600, gaia4, true, false, 40298, 0)], false);
        if (session.Recent.Count != 0)
            throw new Exception("FRU previous instances survived a reset.");
        Console.WriteLine("FRU live observation bridge checks passed.");
    }
}
