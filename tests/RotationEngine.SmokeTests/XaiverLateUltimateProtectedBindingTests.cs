using System.Text.Json.Nodes;
using XaiverRotation.Engine;

internal static class XaiverLateUltimateProtectedBindingTests
{
    internal static void Run()
    {
        static XaiverTimelinePlayback Bound(XaiverTimelineContext ctx, string source, uint action)
        {
            var json = JsonNode.Parse(source)!.AsObject();
            json["xaiverRaidBindings"] = new JsonArray(new JsonObject
            {
                ["TriggerActionId"] = JsonValue.Create(action),
                ["RequireObservedBoss"] = true,
                ["Action"] = new JsonObject { ["Type"] = "queueaction", ["JobId"] = 31, ["ActionId"] = 17209 },
            });
            var playback = new XaiverTimelinePlayback();
            playback.Load(XaiverTimelinePlan.Parse(json.ToJsonString()));
            if (!playback.Arm(ctx, false, useLiveSkills: true)) throw new Exception("Protected fixture failed to arm.");
            return playback;
        }

        const uint top = XaiverTopRaidPreview.OmegaP3, hello = 31573;
        var tc = new XaiverTimelineContext(9, 31, XaiverTopRaidPreview.Territory);
        var p = Bound(tc, XaiverTimelinePlan.TopRaidPreviewSource(), hello);
        p.Observe(tc, true, 2000);
        p.ObserveTopRaid([new(81, top, true, hello, 0)]);
        var t = p.NextLiveSkill() ?? throw new Exception("TOP P3 should issue its protected binding.");
        if (p.CheckObservedBossSubmission(t, 81, top, true, 2050) != XaiverRaidBindingPermit.Permit)
            throw new Exception("TOP P3 real boss must pass the protected binding seam.");
        p.Observe(tc, true, 2100);
        p.ObserveTopRaid([new(81, top, true), new(82, top, true)]);
        p.Observe(tc, true, 2200);
        p.ObserveTopRaid([new(81, top, true, hello, 0)]);
        if (p.NextLiveSkill().HasValue)
            throw new Exception("TOP ambiguous boss cannot retain/replay a previously authorized skill.");

        const uint fru = XaiverFruRaidPreview.Fatebreaker, burn = 40144;
        var fc = new XaiverTimelineContext(9, 31, XaiverFruRaidObserver.Territory);
        var f = Bound(fc, XaiverTimelinePlan.FruRaidPreviewSource(), burn);
        f.Observe(fc, true, 1000);
        f.ObserveFruRaid([new(100, fru, true, false, burn, 0)], false);
        var b = f.NextLiveSkill() ?? throw new Exception("FRU P1 should issue its protected binding.");
        if (f.CheckObservedBossSubmission(b, 100, fru, true, 1050) != XaiverRaidBindingPermit.Permit ||
            f.CheckObservedBossSubmission(b, 100, fru, false, 1050) == XaiverRaidBindingPermit.Permit)
            throw new Exception("FRU binding must check actual targetability at submit.");
        f.Observe(fc, true, 1100);
        f.ObserveFruRaid([new(100, fru, false, false)], false);
        f.Observe(fc, true, 1200);
        f.ObserveFruRaid([new(100, fru, true, false, burn, 0)], false);
        if (f.NextLiveSkill().HasValue)
            throw new Exception("FRU boss reappearance cannot replay prior-window skills.");

        var gap = Bound(fc, XaiverTimelinePlan.FruRaidPreviewSource(), burn);
        gap.Observe(fc, true, 2000);
        gap.ObserveFruRaid([new(100, fru, true, false, burn, 0)], false);
        if (!gap.NextLiveSkill().HasValue) throw new Exception("Expected before observation gap.");
        gap.Observe(fc, true, 2600);
        gap.ObserveFruRaid([new(100, fru, true, false, burn, 0)], false);
        if (gap.NextLiveSkill().HasValue) throw new Exception("Fresh object after an unobserved gap cannot rescue a timed-out ticket.");

        try
        {
            Bound(tc, XaiverTimelinePlan.TopRaidPreviewSource(), 31624);
            throw new Exception("Unapproved TOP cast must not be admitted as an executable binding.");
        }
        catch (FormatException) { }
    }
}
