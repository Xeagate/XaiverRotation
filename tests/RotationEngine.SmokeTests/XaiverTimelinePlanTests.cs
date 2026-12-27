using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelinePlanTests
{
    public static void Run()
    {
        if (XaiverTimelineJobNodes.Supported.Count != 1 || XaiverTimelineJobNodes.Supported[0].Job != 23 ||
            XaiverTimelineJobNodes.Supported[0].Type != "bardsongduration")
            throw new Exception("Only the registered Bard setting may change a job configuration.");

        var combat = new XaiverCombatTimeline();
        if (combat.TryClaimOpener(10, 50, 100))
            throw new Exception("No opener before an observed fight.");
        combat.ObserveCombat(10, 50, true, 1_000);
        if (combat.TryClaimOpener(10, 51, 1_100) || combat.TryClaimOpener(10, 50, 999) ||
            combat.TryClaimOpener(10, 50, 6_001) || !combat.TryClaimOpener(10, 50, 6_000))
            throw new Exception("Opener must bind to the current fight and the bounded entry window.");
        combat.ObserveCombat(10, 50, true, 6_000);
        if (combat.TryClaimOpener(10, 50, 6_000))
            throw new Exception("Toggling the rotation must not repeat the opener.");
        combat.ObserveCombat(10, 50, false, 6_001);
        combat.ObserveCombat(10, 50, true, 10_000);
        if (!combat.TryClaimOpener(10, 50, 10_000))
            throw new Exception("A newly observed fight must permit a fresh opener.");
        combat.ObserveCombat(10, 51, false, 10_001);
        if (combat.TryClaimOpener(10, 51, 10_001))
            throw new Exception("Changing territory out of combat must not allow an opener.");

        var trigger = XaiverTimelinePlan.Parse("""
          {"Meta":{"Name":"測試","JobId":23,"TerritoryId":55},"Root":{"Type":"parallel","Children":[
              {"Type":"serial","Children":[{"Type":"condition","Condition":{"Type":"CastStart","Regex":"401|402"}},
                  {"Type":"delay","DelayMs":500},{"Type":"action","Actions":[{"Type":"EnqueueSkill","ActionId":90}]}]},
              {"Type":"serial","Children":[{"Type":"delay","DelayMs":1100},
                  {"Type":"action","Action":{"Type":"bardsongduration","Params":{"wanderer":"42.6","mage":"42","army":"33"}}}]},
              {"Type":"serial","Children":[{"Type":"condition","Condition":{"Type":"Unsupported"}},
                  {"Type":"action","Action":{"Type":"ShowHint","Text":"Do not guess"}}]},
              {"Type":"action","Enabled":false,"Action":{"Type":"ShowHint","Text":"Disabled"}}
          ]}}
          """);
        if (!trigger.Matches(23, 55) || trigger.Matches(24, 55) || trigger.Matches(23, 56) ||
            trigger.Evaluate(1000, []).Count != 0 || trigger.Evaluate(1200, []).Single().SongDurations?.WanderersMinuet != 43 ||
            trigger.Evaluate(6000, [new(399, 1000)]).Count != 1 || trigger.Warnings.Count != 1 ||
            trigger.Evaluate(1600, [new(402, 1000)]).Last().ActionId != 90)
            throw new Exception("PR branches must align with observed conditions, support durations, and never guess unknown triggers.");

        var skillModes = XaiverTimelinePlan.Parse("""
          {"Root":{"Type":"action","Actions":[
            {"Type":"queueskill","ActionId":10},
            {"Type":"enqueueskill","ActionId":11},
            {"Type":"forceskill","ActionId":12},
            {"Type":"queueskill","ActionId":13}
          ]}}
          """);
        var ordered = skillModes.Evaluate(0, []);
        if (skillModes.ExecutesOpener || ordered.Count != 4 ||
            ordered[0].SkillMode != XaiverTimelineSkillMode.Force || ordered[0].ActionId != 12 ||
            ordered[1].ActionId != 10 || ordered[2].ActionId != 13 ||
            ordered[3].SkillMode != XaiverTimelineSkillMode.Hint)
            throw new Exception("Explicit timeline skill modes retain legacy hints and prioritize simultaneous rehearsal cues without executing actions.");

        var modePlayback = new XaiverTimelinePlayback();
        modePlayback.Load(skillModes);
        XaiverTimelineContext modeContext = new(1, 23, 55);
        if (!modePlayback.Arm(modeContext, false)) throw new Exception("Skill-mode hint plan could not be armed.");
        modePlayback.Observe(modeContext, true, 1000);
        modePlayback.Process();
        if (modePlayback.LatestCue?.SkillMode != XaiverTimelineSkillMode.Force)
            throw new Exception("Highest-priority simultaneous hint must appear first.");

        var liveNodes = XaiverTimelinePlan.Parse("""
          {"Root":{"Type":"action","Actions":[
            {"Type":"queueaction","JobId":23,"ActionId":97},
            {"Type":"queueaction","JobId":23,"ActionId":98},
            {"Type":"forceaction","JobId":23,"ActionId":99},
            {"Type":"forceaction","JobId":31,"ActionId":100},
            {"Type":"queueskill","JobId":23,"ActionId":101},
            {"Type":"forceaction","ActionId":102}
          ]}}
          """);
        var live = new XaiverTimelinePlayback();
        live.Load(liveNodes);
        if (!live.Arm(modeContext, false)) throw new Exception("Live-node preview must still arm without consent.");
        live.Observe(modeContext, true, 10_000);
        live.Process();
        if (live.NextLiveSkill() != null || liveNodes.Preview.Any(x => x.ActionId == 102))
            throw new Exception("Missing consent or missing job must never produce a live action.");
        live.Stop();
        if (!live.Arm(modeContext, false, useLiveSkills: true)) throw new Exception("Live consent could not arm.");
        live.Observe(modeContext, true, 20_000);
        live.Process();
        var firstLive = live.NextLiveSkill();
        if (firstLive?.ActionId != 99) throw new Exception("Force must be before regular FIFO actions.");
        live.FinishLiveSkill(firstLive.Value, true, "accepted");
        live.Process();
        var secondLive = live.NextLiveSkill();
        if (secondLive?.ActionId != 97) throw new Exception("Force may be consumed only once, before FIFO.");
        live.FinishLiveSkill(secondLive.Value, true, "accepted");
        if (live.NextLiveSkill()?.ActionId != 98) throw new Exception("Same-priority actions must retain FIFO.");
        live.Observe(modeContext, true, 23_001);
        if (live.NextLiveSkill() != null) throw new Exception("Expired nodes must not be replayed.");
        live.Stop();
        live.Arm(modeContext, false, useLiveSkills: true);
        live.Observe(modeContext, true, 30_000);
        live.Process();
        live.Observe(modeContext, true, 30_100, isPlayerDead: true);
        live.Observe(modeContext, true, 30_500);
        live.Process();
        if (live.NextLiveSkill() != null) throw new Exception("Resurrection must not restore the old queue.");
        live.Stop();
        if (live.NextLiveSkill() != null) throw new Exception("Stop must empty the queue.");

        var optionPlan = XaiverTimelinePlan.Parse("""
          {"Root":{"Type":"action","Actions":[
            {"Type":"joboptions","JobId":23,"Options":[{"Key":"skill:3558","Enabled":false},{"Key":"skill:100","Enabled":true}]},
            {"Type":"joboptions","JobId":31,"Options":[{"Key":"skill:2864","Enabled":true}]},
            {"Type":"joboptions","JobId":23,"Options":[{"Key":"skill:114","Enabled":true},{"Key":"skill:114","Enabled":false}]}
          ]}}
          """);
        var optionsPlayback = new XaiverTimelinePlayback();
        optionsPlayback.Load(optionPlan);
        if (!optionsPlayback.Arm(modeContext, false)) throw new Exception("Option preview must arm without permission.");
        optionsPlayback.Observe(modeContext, true, 40_000);
        optionsPlayback.Process();
        if (optionsPlayback.JobOptionsFor(23).Count != 0)
            throw new Exception("Unapproved timeline options must not modify the job.");
        optionsPlayback.Stop();
        if (!optionsPlayback.Arm(modeContext, false, useJobOptions: true)) throw new Exception("Option consent could not arm.");
        optionsPlayback.Observe(modeContext, true, 50_000);
        optionsPlayback.Process();
        if (!optionsPlayback.JobOptionsFor(23).SequenceEqual(new XaiverTimelineJobOption[]
            { new("skill:3558",false), new("skill:100",true) }) || optionsPlayback.JobOptionsFor(31).Count != 0)
            throw new Exception("Only the intended job's explicitly set switches may apply; malformed groups are rejected.");
        optionsPlayback.Observe(modeContext, true, 50_100, isPlayerDead: true);
        optionsPlayback.Observe(modeContext, true, 50_200);
        optionsPlayback.Process();
        if (optionsPlayback.JobOptionsFor(23).Count != 0)
            throw new Exception("Dead frames must clear old options and revival must not apply them again.");
        optionsPlayback.Stop();
        if (optionsPlayback.JobOptionsFor(23).Count != 0) throw new Exception("Stop must restore original options.");

        var mchSwitchPlan = XaiverTimelinePlan.Parse("""
          {"Root":{"Type":"action","Actions":[
            {"Type":"joboptions","JobId":31,"Options":[{"Key":"skill:2864","Enabled":false}]}
          ]}}
          """);
        var mchOptions = new XaiverTimelinePlayback();
        XaiverTimelineContext machinist = new(1, 31, 55);
        mchOptions.Load(mchSwitchPlan);
        if (!mchOptions.Arm(machinist, false, useJobOptions: true))
            throw new Exception("Machinist single-option switch must arm.");
        mchOptions.Observe(machinist, true, 60_000);
        mchOptions.Process();
        bool ActualSwitch(uint action) => XaiverTimelineJobOptionPolicy.EffectiveSkill(
            mchOptions.JobOptionsFor(31), action, XaiverSkillSwitches.Allows(null, 31, action),
            (key, candidate) => key == "skill:2864" && candidate is 2864 or 16501);
        if (ActualSwitch(2864) || ActualSwitch(16501) || !ActualSwitch(2878))
            throw new Exception("Turning off Robot must affect the turret and Queen, without changing Wildfire.");
        mchOptions.Stop();
        if (!ActualSwitch(2864) || !ActualSwitch(16501))
            throw new Exception("Robot permission must restore immediately at stop.");

        var ptl = XaiverTimelinePlan.Parse("""
          {"Version":1,"Meta":{"Name":"PTL"},"Anchors":[
            {"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
            {"Guid":"label","Time":4,"IsTechnicalAnchor":true},
            {"Guid":"b","Time":10,"Sync":{"Type":"CastStart","ActionId":601}},
            {"Guid":"c","Time":20}
          ],"Entries":[
            {"Name":"Before","StartAnchorGuid":"a","Offset":5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Message":"Safe"}}},
            {"Name":"Equal is invalid","StartAnchorGuid":"a","Offset":10,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint"}}},
            {"Name":"Rounds onto boundary","StartAnchorGuid":"a","Offset":9.9998,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint"}}},
            {"Name":"Negative","StartAnchorGuid":"a","Offset":-1,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint"}}},
            {"Name":"After","StartAnchorGuid":"b","Offset":2.5,"EntryGroupDef":{"Type":"action","Action":{"Type":"Action","ActionId":101}}}
          ]}
          """);
        if (ptl.Evaluate(15000, []).Single().At != 5000 || ptl.Warnings.Count != 3 ||
            ptl.Evaluate(15499, [new(601, 13000)]).Count != 1 ||
            ptl.Evaluate(15500, [new(601, 13000)]).Last().ActionId != 101)
            throw new Exception("PTL offsets must exclude the end anchor and rebase to actual selected-enemy casts.");
        var earlyPhase = XaiverTimelinePlan.Parse("""
          {"Anchors":[{"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
            {"Guid":"b","Time":10,"IsPhaseAnchor":true,"Sync":{"Type":"CastStart","ActionId":601,"NpcNameId":700,"WindowBefore":3,"WindowAfter":3}},
            {"Guid":"end","Time":20}],"Entries":[
            {"StartAnchorGuid":"a","Offset":7.5,"EntryGroup":{"Type":"action","Action":{"Type":"queueaction","JobId":23,"ActionId":97}}},
            {"StartAnchorGuid":"a","Offset":9,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"舊階段"}}},
            {"StartAnchorGuid":"b","Offset":0.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"新階段"}}}]}
          """);
        if (earlyPhase.Evaluate(9000,[new(601,8000,42,700,false)]).Any(x => x.Label == "舊階段") ||
            !earlyPhase.Evaluate(9000,[new(601,8000,42,700,false)]).Any(x => x.Label == "新階段" && x.At == 8500))
            throw new Exception("An observed early phase boundary must drop old-phase cues, not merely rebase the next phase.");
        if (!earlyPhase.Evaluate(9000,[new(601,8000,42,701,false)]).Any(x => x.Label == "舊階段"))
            throw new Exception("An unrelated cast must not end the old phase.");
        var phasePlayback = new XaiverTimelinePlayback();
        phasePlayback.Load(earlyPhase);
        if (!phasePlayback.Arm(modeContext,false,useLiveSkills:true)) throw new Exception("Phase fixture could not arm.");
        phasePlayback.Observe(modeContext,true,1000);
        phasePlayback.Observe(modeContext,true,8500);
        phasePlayback.Process();
        if (phasePlayback.NextLiveSkill()?.ActionId != 97) throw new Exception("Old phase should still queue before evidence of transition.");
        phasePlayback.Observe(modeContext,true,9000);
        phasePlayback.RecordCast(601,9000,42,700,false);
        phasePlayback.Process();
        if (phasePlayback.NextLiveSkill() != null || !phasePlayback.Journal.Snapshot().Any(x=>x.Row==97 && x.State==XaiverTimelineJournalState.Cancelled))
            throw new Exception("Confirmed transition must cancel only pending earlier-phase skills.");
        phasePlayback.Observe(modeContext,true,10000);
        phasePlayback.Process();
        if (phasePlayback.LatestCue?.Label != "新階段") throw new Exception("New phase cue should rebase to the observed transition.");
        phasePlayback.Stop();
        if (!earlyPhase.Evaluate(9000,[new(601,8000,0,700,true)]).Any(x => x.Label == "舊階段"))
            throw new Exception("Unverified source must not retire the previous phase.");
        if (!phasePlayback.Arm(modeContext,false,useLiveSkills:true)) throw new Exception("Second phase fixture could not arm.");
        phasePlayback.Observe(modeContext,true,20000);
        phasePlayback.Observe(modeContext,true,27500);
        phasePlayback.Process();
        var acceptedPhaseCue = phasePlayback.NextLiveSkill() ?? throw new Exception("Missing initial phase cue.");
        phasePlayback.FinishLiveSkill(acceptedPhaseCue,true,"accepted before transition");
        phasePlayback.Observe(modeContext,true,28000);
        phasePlayback.RecordCast(601,28000,42,700,false);
        phasePlayback.Process();
        if (phasePlayback.NextLiveSkill() != null ||
            !phasePlayback.Journal.Snapshot().Any(x=>x.Row==97 && x.State==XaiverTimelineJournalState.Accepted) ||
            phasePlayback.Journal.Snapshot().Any(x=>x.Row==97 && x.State==XaiverTimelineJournalState.Cancelled))
            throw new Exception("Previously accepted actions must not be cancelled or replayed after phase transition.");
        phasePlayback.Stop();

        const string dynamicJson = """
          {"Version":1,"Meta":{"Name":"Shared cast anchors","JobId":23,"TerritoryId":55},"Anchors":[
            {"Guid":"a","Time":0,"Sync":{"Type":"InCombat"}},
            {"Guid":"b","Time":10,"Sync":{"Type":"CastStart","ActionId":601,"NpcNameId":700,"FollowActualCast":true}},
            {"Guid":"c","Time":20,"Sync":{"Type":"CastStart","ActionId":601,"NpcNameId":700,"FollowActualCast":true,"CastOccurrence":2}},
            {"Guid":"end","Time":60,"IsEndAnchor":true}],"Entries":[
            {"StartAnchorGuid":"a","Offset":7.5,"EntryGroup":{"Type":"action","Action":{"Type":"queueaction","JobId":23,"ActionId":97}}},
            {"StartAnchorGuid":"b","Offset":0.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"B"}}},
            {"StartAnchorGuid":"c","Offset":0.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"C"}}}]}
          """;
        var dynamicPlan = XaiverTimelinePlan.Parse(dynamicJson);
        if (!dynamicPlan.Evaluate(3500,[new(601,3000,42,700,false)]).Any(x=>x.Label=="B" && x.At==3500) ||
            dynamicPlan.Evaluate(9000,[new(601,3000,42,700,false)]).Any(x=>x.ActionId==97) ||
            !dynamicPlan.Evaluate(25500,[new(601,25000,42,700,false)]).Any(x=>x.Label=="B" && x.At==25500) ||
            dynamicPlan.Evaluate(45500,[new(601,25000,42,700,false),new(601,45000,42,700,false)]).Any(x=>x.Label=="C") ||
            !dynamicPlan.Evaluate(45500,[new(601,25000,42,700,false),new(601,30000,42,700,false),new(601,45000,42,700,false)]).Any(x=>x.Label=="C" && x.At==45500))
            throw new Exception("Actual casts must drive early and late transition intervals and never reuse an earlier cast.");
        if (dynamicPlan.Evaluate(45000,[new(601,25000,0,700,false),new(601,30000,42,701,false)]).Any(x=>x.Label is "B" or "C"))
            throw new Exception("Unknown and wrong-NPC sources must not confirm strict anchors.");
        if (dynamicPlan.Evaluate(45500,[new(601,25000,42,700,false),new(601,30000,42,700,false),new(601,45000,43,700,false)]).Any(x=>x.Label=="C"))
            throw new Exception("Ambiguous source for a repeated cast cannot be used as confirmation.");
        foreach(var invalidStrict in new[]{
            dynamicJson.Replace("\"NpcNameId\":700,\"FollowActualCast\":true","\"FollowActualCast\":true"),
            dynamicJson.Replace("\"ActionId\":601,\"NpcNameId\":700","\"Regex\":\"601|602\",\"NpcNameId\":700"),
            dynamicJson.Replace("\"CastOccurrence\":2","\"CastOccurrence\":\"two\"")})
        {
            try { XaiverTimelinePlan.Parse(invalidStrict); throw new Exception("Invalid strict anchor was accepted."); }
            catch (FormatException) {}
        }
        var sharedOriginal = XaiverTimelineDraft.Open(dynamicJson);
        var savedOriginal = sharedOriginal.ToJson();
        var shared = sharedOriginal.SharedAnchorDraft();
        if (sharedOriginal.ToJson()!=savedOriginal ||
            !JsonNode.DeepEquals(shared.Root["Anchors"], sharedOriginal.Root["Anchors"]) ||
            XaiverTimelineDraft.Text(shared.Root["Meta"] as JsonObject,"JobId")!="0" ||
            XaiverTimelineDraft.Text(shared.Root["Meta"] as JsonObject,"TerritoryId")!="55" ||
            shared.Validate().Preview.Any(x=>x.ActionId!=0))
            throw new Exception("Creating shared boss anchors cannot mutate the original or transfer job skills.");
        var multiJobDynamic = XaiverTimelinePlan.Parse(dynamicJson.Replace("\"JobId\":23,\"TerritoryId\":55","\"JobId\":0,\"TerritoryId\":55").Replace(
            "{\"Type\":\"ShowHint\",\"Text\":\"B\"}","{\"Type\":\"queueaction\",\"JobId\":31,\"ActionId\":2864}"));
        var multiJobPlayback = new XaiverTimelinePlayback();
        multiJobPlayback.Load(multiJobDynamic);
        multiJobPlayback.Arm(modeContext,false,useLiveSkills:true);
        multiJobPlayback.Observe(modeContext,true,1000);
        multiJobPlayback.Observe(modeContext,true,4500);
        multiJobPlayback.RecordCast(601,4000,42,700,false);
        multiJobPlayback.Process();
        if (multiJobPlayback.NextLiveSkill()!=null) throw new Exception("Shared anchors cannot execute another job's skill.");
        multiJobPlayback.Stop();
        var dynamicMch = new XaiverTimelineContext(1,31,55);
        multiJobPlayback.Arm(dynamicMch,false,useLiveSkills:true);
        multiJobPlayback.Observe(dynamicMch,true,10000);
        multiJobPlayback.Observe(dynamicMch,true,13500);
        multiJobPlayback.RecordCast(601,13000,42,700,false);
        multiJobPlayback.Process();
        if (multiJobPlayback.NextLiveSkill()?.ActionId!=2864) throw new Exception("The same boss anchor must support the selected job's own action.");
        multiJobPlayback.Stop();

        var castTrack = XaiverTimelinePlan.Parse("""
            {"Anchors":[
                {"Guid":"a","Time":1,"Sync":{"Type":"CastStart","ActionId":601}},
                {"Guid":"b","Time":2,"Sync":{"Type":"CastStart","ActionId":601}},
                {"Guid":"c","Time":3,"Sync":{"Type":"CastStart","ActionId":601}},{"Guid":"end","Time":4}],
             "Entries":[
                {"StartAnchorGuid":"a","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"a"}}},
                {"StartAnchorGuid":"b","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"b"}}},
                {"StartAnchorGuid":"c","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"c"}}}]}
            """);
        var track = new XaiverTimelinePlayback();
        track.Load(castTrack);
        var context = new XaiverTimelineContext(10, 31, 55);
        if (!track.Arm(context, false)) throw new Exception("Could not arm repeated-cast fixture.");
        track.Observe(context, true, 100);
        track.Observe(context, true, 900);
        track.RecordCast(601, 200, 11);
        track.RecordCast(601, 282, 11); // rediscovered cast, must not trigger b
        track.RecordCast(601, 300, 12); // same ID from another selected target is independent
        track.RecordCast(601, 800, 11); // genuine recast by the first target
        track.Process();
        if (!track.Recent.Select(x => x.At).SequenceEqual(new long[] { 700, 200, 100 }))
            throw new Exception("Cast deduplication must keep separate targets and genuinely new casts.");

        TestLateCastAcrossDeath();
        TestEditorPtl();
        TestEditorImportParity();
        var own = XaiverTimelinePlan.Parse("""
          {"schemaVersion":1,"title":"自己規劃","durationSeconds":5,
           "events":[{"name":"自己按","id":"a","startSeconds":3,"durationSeconds":1,"category":"manual"}]}
          """);
        if (own.Evaluate(2999, []).Count != 0 || own.Evaluate(3000, []).Single().Label != "自己按")
            throw new Exception("Xaiver editor JSON must work without a converter.");

        const string webJson = """
          {"meta":{"source":"WebTimeline"},"Meta":{"Name":"test"},
           "Root":{"Name":"__WEB_CAPTION__","Type":"folder","Children":[
                {"Type":"action","Actions":[{"Type":"Action","ActionId":111}]}]},
           "manual":[{"kind":"player-action","timeMs":5500,"actionId":111,"name":"late"}]}
          """;
        const string oldSimplifiedCaption = "WebTimeline \u5BFC出";
        foreach (var name in new[] { oldSimplifiedCaption, "WebTimeline 導出", "WebTimeline 匯出" })
        {
            var web = XaiverTimelinePlan.Parse(webJson.Replace("__WEB_CAPTION__", name, StringComparison.Ordinal));
            if (web.Evaluate(0, []).Count != 0 || web.Evaluate(5499, []).Count != 0 ||
                web.Evaluate(5500, []).Single().ActionId != 111)
                throw new Exception("Localized synthetic WebTimeline Root must not move flat export markers to zero.");
        }
        try
        {
            XaiverTimelinePlan.Parse(webJson.Replace("__WEB_CAPTION__", "WebTimeline 匯出", StringComparison.Ordinal)
                .Replace("\"manual\"", "\"missing\"", StringComparison.Ordinal));
            throw new Exception("A localized WebTimeline export without timing data must fail closed.");
        }
        catch (FormatException ex) when (ex.Message.Contains("manual 時間資料", StringComparison.Ordinal))
        {
            // Explicit diagnostic rather than guessing from the synthetic Root.
        }

        try
        {
            XaiverTimelinePlan.Parse("""
              {"Root":{"Type":"action","Action":{"Type":"bardsongduration","Params":
               {"wanderer":"NaN","mage":42,"army":33}}}}
              """);
            throw new Exception("An invalid registered job setting must not be armed.");
        }
        catch (FormatException ex) when (ex.Message.Contains("3–45 秒", StringComparison.Ordinal)) { }

        var run = new XaiverTimelinePlayback();
        var bard = new XaiverTimelineContext(10, 23, 55);
        run.Load(trigger);
        if (run.Arm(bard, true) || run.Arm(new(10, 24, 55), false) || !run.Arm(bard, false, useBardSettings: true))
            throw new Exception("Timeline must be deliberately armed with matching job/duty before combat.");
        run.Observe(bard, true, 10000);
        run.Observe(bard, true, 11000);
        run.RecordCast(402, 11000, 12);
        // Swapping targets can resample a cast from the same actor every time we return.
        for (var i = 0; i < 600; i++)
            run.RecordCast(402, 10_970 - i % 40, 12);
        run.Observe(bard, true, 11500);
        run.Observe(bard, true, 10400);
        if (!run.InProgress || run.Elapsed != 1500)
            throw new Exception("Duplicate cast samples may not exhaust the buffer, and a stale frame must not rewind playback.");
        run.Process();
        run.Process();
        if (run.Recent.Count != 2 || run.SongOverride?.WanderersMinuet != 43)
            throw new Exception("Cues must not replay each frame; a trusted Bard setting changes only this fight.");
        run.Observe(bard, false, 11600);
        if (run.IsArmed || run.SongOverride.HasValue)
            throw new Exception("Leaving battle must stop playback and restore default configuration.");
        if (!run.Arm(bard, false)) throw new Exception("A stopped plan should be possible to re-arm manually.");
        run.Observe(bard, true, 20000);
        run.Observe(bard, true, 24000);
        run.Process();
        if (run.Recent.Count != 0 || run.SongOverride.HasValue)
            throw new Exception("A late frame may not burst old actions or changes.");
        run.Observe(new(10, 23, 56), true, 24100);
        if (run.IsArmed) throw new Exception("Territory identity changes must stop the plan.");
        if (!run.Arm(bard, false)) throw new Exception("Could not preview without opt-in.");
        run.Observe(bard, true, 30000);
        run.Observe(bard, true, 31100);
        run.Process();
        if (run.SongOverride.HasValue || !run.Recent.Single().Label.StartsWith("未套用", StringComparison.Ordinal))
            throw new Exception("Loaded job settings must stay inactive without explicit opt-in.");
    }

    private static void TestLateCastAcrossDeath()
    {
        var plan = XaiverTimelinePlan.Parse("""
          {"Anchors":[
            {"Guid":"pull","Time":0,"Sync":{"Type":"InCombat"}},
            {"Guid":"old","Time":9,"Sync":{"Type":"CastStart","ActionId":30001}},
            {"Guid":"new","Time":10,"Sync":{"Type":"CastStart","ActionId":30001}},{"Guid":"end","Time":12}],
           "Entries":[
            {"StartAnchorGuid":"pull","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"Opening"}}},
            {"StartAnchorGuid":"old","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"Old cast"}}},
            {"StartAnchorGuid":"old","Offset":0.1,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"Timed while down"}}},
            {"StartAnchorGuid":"old","Offset":0.5,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"Later synced timer"}}},
            {"StartAnchorGuid":"new","Offset":0,"EntryGroup":{"Type":"action","Action":{"Type":"ShowHint","Text":"New cast"}}}]}
          """);
        var context = new XaiverTimelineContext(10, 31, 55);
        var run = new XaiverTimelinePlayback();
        run.Load(plan);
        if (!run.Arm(context, false)) throw new Exception("Could not arm late-cast replay.");
        run.Observe(context, true, 1000);
        run.Process();
        if (run.LatestCue?.Label != "Opening") throw new Exception("Expected opening cue.");
        run.Observe(context, false, 10000, isPlayerDead: true);
        if (run.Recent.Count != 0 || run.Elapsed != 9000 || !run.InProgress)
            throw new Exception("An individual death hides previous cues without stopping the fight.");
        run.Observe(context, true, 10200);
        run.Observe(context, true, 10250);
        run.RecordCast(30001, 10050, 99); // First sampled after raising; reported onset is during death.
        run.Process();
        var events = run.Journal.Snapshot();
        if (run.Recent.Count != 0 ||
            !events.Any(x => x.State == XaiverTimelineJournalState.Synced && x.ObservedAt == 9050) ||
            !events.Any(x => x.State == XaiverTimelineJournalState.Expired && x.Label == "Old cast") ||
            !events.Any(x => x.State == XaiverTimelineJournalState.Expired && x.Label == "Timed while down"))
            throw new Exception("Old cast must still synchronize but must not replay either missed personal cue.");
        run.Observe(context, true, 10550);
        run.RecordCast(30001, 10400, 99); // Same source and action, but a genuine new cast.
        run.Process();
        if (!run.Recent.Any(cue => cue.Label == "New cast") ||
            !run.Recent.Any(cue => cue.Label == "Later synced timer" && cue.At == 9550) ||
            run.Recent.Any(cue => cue.Label == "Old cast"))
            throw new Exception("A new cast and independent timer aligned by the old cast must both work after raising.");
        run.Stop("Wipe");
        if (run.Recent.Count != 0 || run.Elapsed != 0 || run.IsArmed || run.Plan != plan ||
            !run.Arm(context, false))
            throw new Exception("Wipe must clear hints and time but permit a fresh attempt.");
        run.Observe(context, true, 1000);
        run.Observe(context, true, 10250);
        run.RecordCast(30001, 10050, 99); // Identical test clock, a different pull.
        run.Process();
        if (!run.Recent.Any(cue => cue.Label == "Old cast"))
            throw new Exception("A new pull must not inherit the prior pull's death window.");

        var legacy = XaiverTimelinePlan.Parse("""
          {"Root":{"Type":"serial","Children":[
            {"Type":"condition","Condition":{"Type":"CastStart","ActionId":30001}},
            {"Type":"delay","DelayMs":400},
            {"Type":"action","Action":{"Type":"ShowHint","Text":"Legacy cast"}}]}}
          """);
        run.Load(legacy);
        if (!run.Arm(context, false)) throw new Exception("Could not arm the legacy cast replay.");
        run.Observe(context, true, 1000);
        run.Observe(context, true, 10000, isPlayerDead: true);
        run.Observe(context, true, 10200);
        run.Observe(context, true, 10450);
        run.RecordCast(30001, 10050, 99);
        run.Process();
        if (run.Recent.Count != 0 ||
            !run.Journal.Snapshot().Any(x => x.Label == "Legacy cast" && x.State == XaiverTimelineJournalState.Expired))
            throw new Exception("A delayed legacy cast cue must carry its original cast onset.");
    }

    private static void TestEditorPtl()
    {
        var path = "docs/examples/timeline/xaiver-pr-cast-sync.json";
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, path))) root = root.Parent;
        if (root is null) throw new FileNotFoundException(path);
        var authored = XaiverTimelinePlan.Parse(File.ReadAllText(Path.Combine(root.FullName,
            "docs/examples/timeline/xaiver-native-editor-sample.json")));
        if (authored.ExecutesOpener || authored.Countdown.Count != 1 || authored.Evaluate(8000, []).Count != 5)
            throw new Exception("Native editor sample should import a non-executing three-GCD opener with a weave and a handoff.");
        var text = File.ReadAllText(Path.Combine(root.FullName, path));
        var plan = XaiverTimelinePlan.Parse(text);
        if (!plan.WatchedActions.SetEquals(new uint[] { 900001 }) || plan.ExecutesOpener ||
            plan.Warnings.Count != 0 || plan.CueCount != 4)
            throw new Exception("Editor PTL must import nested ActionId and skill group as hints, not executable actions.");
        if (plan.Evaluate(20_000, [new(900001, 12_999),new(900001, 18_001)]).Count != 1)
            throw new Exception("Cast outside the editor sync window must never fire its section.");
        if (plan.Evaluate(20_000, [new(900001, 16_000)]).Select(x => x.At)
            .SequenceEqual(new long[] { 1000, 17500, 17750, 17750 }) is false)
            throw new Exception("Matching a real cast must shift the segment and preserve offsets and serial delay.");
        if (plan.Evaluate(20_000, [new(900001, 13_000)]).Count != 4 ||
            plan.Evaluate(20_000, [new(900001, 18_000)]).Count != 4)
            throw new Exception("Cast window edges must be inclusive.");
        var blocked = XaiverTimelinePlan.Parse(text.Replace("CastStart", "ActionEffect", StringComparison.Ordinal));
        if (blocked.Evaluate(20_000, [new(900001, 16_000)]).Count != 1 || blocked.WatchedActions.Count != 0)
            throw new Exception("An observed cast may not satisfy ActionEffect.");
        var jumpDraft = XaiverTimelineDraft.Open(text);
        jumpDraft.Root["Anchors"]![1]!["Sync"]!["JumpTargetTime"] = 1;
        var jump = XaiverTimelinePlan.Parse(jumpDraft.ToJson());
        if (jump.Evaluate(20_000, [new(900001, 16_000)]).Count != 1 || jump.ExecutesOpener)
            throw new Exception("Unsupported custom jumps must never be treated as normal playback.");
    }


    private static void TestEditorImportParity()
    {
        const string fixturePath = "tests/fixtures/timeline-editor-import-parity.json";
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, fixturePath))) root = root.Parent;
        if (root is null) throw new FileNotFoundException(fixturePath);
        var fixtures = JsonNode.Parse(File.ReadAllText(Path.Combine(root.FullName, fixturePath)))!.AsArray();
        foreach (var row in fixtures)
        {
            var fixture = row!.AsObject();
            var name = fixture["name"]!.GetValue<string>();
            var source = Path.Combine(root.FullName, "docs/examples/timeline", fixture["base"]!.GetValue<string>());
            var document = JsonNode.Parse(File.ReadAllText(source))!;
            foreach (var edit in fixture["edits"]!.AsObject())
            {
                var keys = edit.Key.Split('/');
                var target = document;
                foreach (var key in keys.Take(keys.Length - 1))
                    target = (target is JsonArray ? target[int.Parse(key)] : target[key])!;
                if (target is JsonArray a) a[int.Parse(keys[^1])] = edit.Value?.DeepClone();
                else target[keys[^1]] = edit.Value?.DeepClone();
            }

            var accepted = fixture["accepted"]!.GetValue<bool>();
            try
            {
                var plan = XaiverTimelinePlan.Parse(document.ToJsonString());
                if (!accepted) throw new InvalidOperationException($"Importer unexpectedly accepted {name}.");
                if (fixture["cueCount"] is { } cues && (plan.CueCount != cues.GetValue<int>() || plan.ExecutesOpener))
                    throw new InvalidOperationException($"Notes-only document did not retain its cues: {name}.");
            }
            catch (FormatException error) when (!accepted)
            {
                if (fixture["feedback"] is { } message && !error.Message.Contains(message.GetValue<string>(), StringComparison.Ordinal))
                    throw new InvalidOperationException($"Unexpected validation error for {name}: {error.Message}");
            }
        }
        Console.WriteLine($"PASS: {fixtures.Count} shared Xaiver editor/import parity fixtures.");
    }

}
