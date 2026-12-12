using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineAutoHintTests
{
    public static void Run()
    {
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        var plan = XaiverTimelinePlan.Parse("""
          {"Meta":{"Name":"提示","JobId":31,"TerritoryId":55},"Root":{"Type":"serial","Children":[
              {"Type":"action","Action":{"Type":"ShowHint","Text":"Pull"}},
              {"Type":"delay","DelayMs":1000},
              {"Type":"action","Action":{"Type":"ShowHint","Text":"Later"}}]}}
          """);
        var ctx = new XaiverTimelineContext(42, 31, 55);
        var playback = new XaiverTimelinePlayback();
        playback.Load(plan);
        Check(plan.CanAutoFollowHints && !playback.EnableAutoHints(ctx, true) &&
            !playback.EnableAutoHints(ctx with { Job = 30 }, false) &&
            playback.EnableAutoHints(ctx, false), "Auto hints require an explicit matched idle selection.");
        void HostFrame(long t, bool combat, bool dead = false)
        {
            playback.Observe(ctx, combat, t, dead);
            playback.Process();
        }
        HostFrame(1000, true);
        Check(!playback.InProgress, "A first in-combat frame must not start or catch up.");
        HostFrame(1100, false);
        HostFrame(3000, true);
        Check(!playback.InProgress, "A stale idle frame must not start a partial pull.");
        HostFrame(3050, false);
        HostFrame(3090, true);
        Check(playback.InProgress && playback.Elapsed == 0 && playback.LatestCue?.Label == "Pull",
            "A witnessed fresh pull must start hints at zero.");
        HostFrame(3500, false, dead: true);
        HostFrame(4100, true, dead: true);
        HostFrame(4200, true);
        Check(playback.InProgress && playback.Elapsed == 1110 && playback.Recent.Count == 0,
            "Individual death must preserve pull time and not replay expired hints.");
        playback.OnDutyWipe(allowAutoHintRetry: true);
        HostFrame(4300, true);
        HostFrame(4350, true);
        Check(!playback.InProgress && playback.IsAutoHintEnabled && playback.Recent.Count == 0,
            "Wipe must reset promptly but a stale native combat flag cannot restart.");
        HostFrame(4400, false);
        HostFrame(4460, true);
        Check(playback.InProgress && playback.Elapsed == 0 && playback.LatestCue?.Label == "Pull" &&
            playback.NextLiveSkill() == null && playback.HudOverride == null &&
            playback.SongOverride == null && playback.JobOptionsFor(31).Count == 0,
            "A fresh retry should play a new hint but have no execution or configuration authority.");
        HostFrame(4500, false);
        playback.Observe(ctx with { Territory = 56 }, false, 4550);
        HostFrame(4600, true);
        Check(playback.IsAutoHintEnabled && !playback.InProgress, "An out-of-zone idle sample must not start the authored duty.");
        HostFrame(4610, false);
        HostFrame(4620, true);
        Check(playback.InProgress, "A fresh authored-duty pull must start the retained hint plan.");
        playback.Stop();
        Check(playback.EnableAutoHints(ctx with { Territory = 56 }, false), "Could not select an idle hint file outside duty.");
        playback.Load(plan);
        Check(!playback.IsAutoHintEnabled, "Replacing the selected file must cancel automatic hints.");
        Check(playback.EnableAutoHints(ctx, false), "Could not reenable after loading.");
        playback.Stop();
        HostFrame(4650, false);
        HostFrame(4700, true);
        Check(!playback.IsAutoHintEnabled && !playback.InProgress, "Explicit Stop must not rearm.");
        var livePlan = XaiverTimelinePlan.Parse("""
          {"Meta":{"JobId":31,"TerritoryId":55},"Root":{"Type":"action",
            "Action":{"Type":"queueaction","JobId":31,"ActionId":97}}}
          """);
        playback.Load(livePlan);
        Check(livePlan.HasLiveSkillNodes && !playback.EnableAutoHints(ctx, false) && playback.Arm(ctx, false, useLiveSkills: true),
            "Executable plans must remain manual.");
        playback.OnDutyWipe(allowAutoHintRetry: true);
        HostFrame(4750, false);
        HostFrame(4800, true);
        Check(!playback.IsAutoHintEnabled && !playback.InProgress, "Prompt-only rewind cannot rearm an executable plan.");

        var wildcard = XaiverTimelinePlan.Parse("""
          {"Meta":{"JobId":0,"TerritoryId":55},"Root":{"Type":"action",
            "Action":{"Type":"ShowHint","Text":"Manual wildcard"}}}
          """);
        playback.Load(wildcard);
        Check(wildcard.CanArm && !wildcard.CanAutoFollowHints &&
            !playback.EnableAutoHints(ctx, false) && playback.Arm(ctx, false),
            "The general JobId=0 hint file stays manually usable and never auto follows.");

        var protectedSource = System.Text.Json.Nodes.JsonNode.Parse(XaiverTimelinePlan.UcobRaidPreviewSource())!.AsObject();
        protectedSource["xaiverRaidBindings"] = System.Text.Json.Nodes.JsonNode.Parse("""
            [{"TriggerActionId":9964,"RequireObservedBoss":true,"Action":{"Type":"queueaction","JobId":31,"ActionId":17209}}]
            """);
        var protectedLive = XaiverTimelinePlan.Parse(protectedSource.ToJsonString());
        var ucob = new XaiverTimelineContext(42, 31, XaiverUcobRaidPreview.Territory);
        playback.Load(protectedLive);
        Check(protectedLive.HasLiveSkillNodes && !protectedLive.CanAutoFollowHints &&
            !playback.EnableAutoHints(ucob, false) && playback.Arm(ucob, false, useLiveSkills: true),
            "A native boss-protected binding still requires explicit executable arm.");

    }
}
