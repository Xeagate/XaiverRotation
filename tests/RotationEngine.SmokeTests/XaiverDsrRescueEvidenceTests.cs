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
        ProtectedPlayback();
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

    private static void ProtectedPlayback()
    {
        static XaiverDsrActor Native(ulong id, uint oid, bool dead, bool targetable = false, uint cast = 0, long onset = -1)
            => new(id, oid, dead, cast, onset, Targetable: targetable, NativeSnapshot: true);

        static XaiverTimelinePlan Plan(uint anchor)
        {
            var source = System.Text.Json.Nodes.JsonNode.Parse(XaiverTimelinePlan.DsrRaidPreviewSource())!.AsObject();
            source["xaiverRaidBindings"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject
            {
                ["TriggerActionId"] = System.Text.Json.Nodes.JsonValue.Create(anchor),
                ["RequireObservedBoss"] = true,
                ["Action"] = new System.Text.Json.Nodes.JsonObject
                    { ["Type"] = "queueaction", ["JobId"] = 31, ["ActionId"] = 17209 }
            });
            return XaiverTimelinePlan.Parse(source.ToJsonString());
        }

        try
        {
            Plan(27529);
            throw new Exception("DSR unsupported departure cast admitted as executable.");
        }
        catch (FormatException) { }
        const uint left = XaiverDsrRaidPreview.LeftEye, right = XaiverDsrRaidPreview.RightEye;
        var context = new XaiverTimelineContext(9, 31, XaiverDsrRaidPreview.Territory);
        var player = new XaiverTimelinePlayback();
        player.Load(Plan(27526));
        if (!player.Arm(context, false, useLiveSkills: true))
            throw new Exception("DSR protected execution fixture should arm before combat.");
        player.Observe(context, true, 1000);
        player.ObserveDsrRaid([Native(10, left, false), Native(11, right, false), Native(12, 0x3147, false)]);
        player.Observe(context, true, 1100);
        player.ObserveDsrRaid([Native(10, left, true), Native(11, right, true), Native(70, ThordanP5, false, true, 27526, 95)]);
        if (player.NextLiveSkill() is not null || player.MayObserveDsrCutscene)
            throw new Exception("DSR matching P5 cast alone cannot execute without the missing third terminal.");
        player.Observe(context, true, 1200);
        player.ObserveDsrRaid([Native(12, 0x3147, true), Native(60, Spear, false, true)]);
        player.Observe(context, false, 1300, ucobCutscene: true);
        player.ObserveDsrRaid([Native(60, Spear, true)], cutscene: true);
        if (!player.InProgress || player.NextLiveSkill() is not null || !player.MayObserveDsrCutscene)
            throw new Exception("DSR verified rescue permits read-only cutscene carry, not skill execution.");
        player.Observe(context, true, 1900);
        player.ObserveDsrRaid([Native(70, ThordanP5, false, true, 27526, 890)]);
        var cue = player.NextLiveSkill() ?? throw new Exception("DSR source-confirmed P5 should issue a protected binding.");
        if (player.CheckObservedBossSubmission(cue, 70, ThordanP5, true, 1950) != XaiverRaidBindingPermit.Permit ||
            player.CheckObservedBossSubmission(cue, 71, ThordanP5, true, 1950) == XaiverRaidBindingPermit.Permit ||
            player.CheckObservedBossSubmission(cue, 70, ThordanP5, false, 1950) == XaiverRaidBindingPermit.Permit)
            throw new Exception("DSR guarded send must require the same actual boss at submit.");
        player.Observe(context, true, 2000);
        player.ObserveDsrRaid([Native(70, ThordanP5, false, false)]);
        player.Observe(context, true, 2100);
        player.ObserveDsrRaid([Native(70, ThordanP5, false, true, 27526, 890)]);
        if (player.NextLiveSkill() is not null || player.CheckObservedBossSubmission(cue, 70, ThordanP5, true, 2150) == XaiverRaidBindingPermit.Permit)
            throw new Exception("DSR boss reappearance cannot replay expired attack-window skills.");
    }
}
