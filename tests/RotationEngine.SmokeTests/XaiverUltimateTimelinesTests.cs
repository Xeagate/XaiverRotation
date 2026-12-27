using System.Text.Json.Nodes;
using XaiverRotation.Engine;

internal static class XaiverUltimateTimelinesTests
{
    internal static void Run()
    {
        TestUcobRaidObserver();
        TestUwuRaidObserver();
        TestTeaRaidObserver();
        TestDsrCastObserver();
        TestObservedRaidIsolationAcrossVariants();
        TestEarlyUltimateBindings();
        TestUcobObservedBossSubmit();
        var raids = XaiverUltimateTimelines.Encounters;
        uint[] expected = [733, 777, 887, 968, 1122, 1238, 1363];
        if (!raids.Select(x => x.Territory).SequenceEqual(expected))
            throw new Exception("All seven source-backed Ultimate timelines must exist.");
        var official = XaiverUltimateTimelines.CreateFullDraft(raids[0]);
        var original = official.ToJson();
        var wood = XaiverUltimateTimelines.CreateUcobDummyCopy(official);
        var woodPlan = wood.Validate();
        var actor = new XaiverTimelineContext(1, 31, 979);
        var woodPlayback = new XaiverTimelinePlayback();
        woodPlayback.Load(woodPlan);
        if (!woodPlan.CanArm || woodPlan.ReferenceOnly || woodPlan.ExecutesOpener || woodPlan.Territory != 0 ||
            !woodPlan.Preview.Any() || woodPlan.Preview.Any(c => c.ActionId != 0) ||
            woodPlan.CueCount != official.Validate().CueCount || official.ToJson() != original ||
            !woodPlayback.Arm(actor, alreadyInCombat: false))
            throw new Exception("UCoB dummy copy must play by time outside the duty without changing or executing the reference.");
        woodPlayback.Observe(actor, inCombat: true, tick: 1_000);
        var elapsedRows = woodPlan.Evaluate(3_599_999, Array.Empty<XaiverTimelineCast>());
        if (elapsedRows.Count != woodPlan.CueCount || woodPlan.WatchedActions.Count != 0)
            throw new Exception("The dummy file may not require a recorded boss cast.");
        var firstWood = elapsedRows[0].At;
        woodPlayback.Observe(actor, inCombat: true, tick: 1_000 + firstWood);
        woodPlayback.Process();
        if (woodPlayback.LatestCue?.At != firstWood)
            throw new Exception("A real dummy pull must emit the first elapsed cue with no boss cast event.");
        woodPlayback.Observe(actor, inCombat: false, tick: 2_000 + firstWood);
        if (woodPlayback.InProgress || !woodPlayback.Arm(actor, alreadyInCombat: false))
            throw new Exception("A dummy copy must stop on disengage and permit a fresh arm.");
        var hudDraft = XaiverTimelineDraft.NewPtl();
        var probe = hudDraft.Root["Entries"]![0]!.AsObject();
        probe["Offset"] = 4;
        probe["EntryGroup"] = new JsonObject
        {
            ["Type"] = "action",
            ["Actions"] = new JsonArray(
                new JsonObject { ["Type"] = "hudvisible", ["Visible"] = true },
                new JsonObject { ["Type"] = "skillhint", ["JobId"] = 31, ["ActionId"] = 2876, ["Name"] = "整備" },
                new JsonObject { ["Type"] = "skillhint", ["JobId"] = 19, ["ActionId"] = 9, ["Name"] = "快速劍" }),
        };
        var hudPlan = hudDraft.Validate();
        foreach (bool allowed in new[] { false, true })
        {
            woodPlayback.Load(hudPlan);
            if (!woodPlayback.Arm(actor, false, useHudSettings: allowed)) throw new Exception("Arm rejected.");
            woodPlayback.Observe(actor, true, 10_000);
            woodPlayback.Observe(actor, true, 14_000);
            woodPlayback.Process();
            if (woodPlayback.HudOverride != (allowed ? (bool?)true : null) ||
                !woodPlayback.Recent.Any(x => x.ActionId == 2876) ||
                woodPlayback.Recent.Any(x => x.ActionId == 9) || hudPlan.ExecutesOpener)
                throw new Exception("Allowlist HUD setting is opt-in and skill cues must be job-scoped and read-only.");
            woodPlayback.Stop();
            if (woodPlayback.HudOverride is not null)
                throw new Exception("The HUD override must clear when playback stops.");
        }
        var count = 0;
        foreach (var raid in raids)
        {
            for (var i = 0; i < raid.Phases.Count; i++)
                foreach (var part in XaiverUltimateTimelines.ReadPhase(raid, i))
                {
                    var draft = XaiverUltimateTimelines.CreateDraft(raid, part);
                    var plan = draft.Validate();
                    var events = draft.Root["events"]!.AsArray();
                    if (plan.Territory != raid.Territory || plan.ExecutesOpener || plan.Countdown.Count != 0 ||
                        plan.CueCount != part.Cues.Count || part.Cues.Count > 120 ||
                        events[0]!["startSeconds"]!.GetValue<decimal>() != 0 ||
                        events[^1]!["startSeconds"]!.GetValue<decimal>() != part.Cues[^1].SourceSeconds - part.SourceOrigin)
                        throw new Exception($"Broken rehearsal draft for {raid.Name} / {part.Name}.");
                    count += part.Cues.Count;
                }
            if (Enumerable.Range(0, raid.Phases.Count).Sum(i => XaiverUltimateTimelines.ReadPhase(raid, i).Sum(s => s.Cues.Count)) < 80)
                throw new Exception($"{raid.Name} is missing most of the pinned source timeline.");
        }

        int[][] phaseCounts =
        [
            [22,83,72,62,23], [30,34,41,5,4,24,31,25,6,5,6,10], [37,18,28,11,17,24,6,17,22,27],
            [20,13,49,22,12,13,50,44,3,39], [23,21,25,18,68,52], [38,39,16,26,36,29],
            [45,38,115,42,64,9,1,1,2,1,1,1],
        ];
        for (var index = 0; index < raids.Count; index++)
        {
            var raid = raids[index];
            var draft = XaiverUltimateTimelines.CreateFullDraft(raid);
            var plan = draft.Validate();
            var layout = XaiverUltimateTimelines.EditablePhases(raid);
            int[] expectedVisible = [5, 4, 4, 7, 6, 5, 5];
            if (layout.Count != expectedVisible[index] || !layout.SelectMany(p => p.SourcePhases).Order()
                    .SequenceEqual(Enumerable.Range(0, raid.Phases.Count)))
                throw new Exception("Only canonical phases are listed; original source contents are assigned exactly once.");
            var anchors = draft.Root["Anchors"]!.AsArray().OfType<JsonObject>().ToArray();
            var entries = draft.Root["Entries"]!.AsArray().OfType<JsonObject>().ToArray();
            if (anchors.Length != layout.Count + 1 || plan.Territory != raid.Territory ||
                plan.CueCount != phaseCounts[index].Sum() || entries.Length != plan.CueCount ||
                !plan.ReferenceOnly || plan.CanArm || plan.ExecutesOpener || plan.Countdown.Count != 0 ||
                !XaiverTimelineDraft.Flag(anchors[^1], "IsEndAnchor") ||
                XaiverTimelineDraft.Seconds(anchors[^1], "Time") >= 3600)
                throw new Exception($"{raid.Name}: expected one inert complete PTL with per-phase anchors.");
            var rehearsal = plan.ReferenceRehearsal();
            if (rehearsal.Count != plan.CueCount || rehearsal.Any(c => c.ActionId != 0) || rehearsal[^1].At <= rehearsal[0].At)
                throw new Exception("Reference rehearsal must preserve nominal cue times without dispatch.");
            var playback = new XaiverTimelinePlayback();
            playback.Load(plan);
            if (playback.Arm(new(1, 19, raid.Territory), alreadyInCombat: false))
                throw new Exception("A merged reference ruler must never masquerade as a live pull.");

            for (var phase = 0; phase < layout.Count; phase++)
            {
                var anchor = anchors[phase];
                var key = XaiverTimelineDraft.Text(anchor, "Guid");
                var start = XaiverTimelineDraft.Seconds(anchor, "Time");
                var end = XaiverTimelineDraft.Seconds(anchors[phase + 1], "Time");
                var rows = entries.Where(e => XaiverTimelineDraft.Text(e, "StartAnchorGuid") == key).ToArray();
                var pieces = layout[phase].SourcePhases.SelectMany(p => XaiverUltimateTimelines.ReadPhase(raid, p));
                if (!XaiverTimelineDraft.Flag(anchor, "IsPhaseAnchor") || start >= end ||
                    XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, raid, phase) != phase ||
                    rows.Length != layout[phase].SourcePhases.Sum(i => phaseCounts[index][i]) || rows.Any(e =>
                        XaiverTimelineDraft.Seconds(e, "Offset") < 0 || XaiverTimelineDraft.Seconds(e, "Offset") >= end - start))
                    throw new Exception($"{raid.Name}: phase {phase + 1} has bad grouping or a hidden event.");
                int offset = 0;
                foreach (var part in pieces)
                {
                    var first = XaiverTimelineDraft.Seconds(rows[offset], "Offset");
                    foreach (var cue in part.Cues)
                    {
                        var row = rows[offset++];
                        var source = row["xaiverUltimateCue"]!.AsObject();
                        if (source["line"]!.GetValue<int>() != cue.Line ||
                            source["sourceSeconds"]!.GetValue<decimal>() != cue.SourceSeconds ||
                            source["sourceLabel"]?.GetValue<string>() != part.SourceLabel ||
                            Math.Abs(XaiverTimelineDraft.Seconds(row, "Offset") - first - (double)(cue.SourceSeconds - part.SourceOrigin)) > .0001)
                            throw new Exception("Source evidence and intervals must survive the merge.");
                    }
                }
            }

            anchors[1]["Name"] = "自訂 Phase";
            var selected = entries.First(e => XaiverTimelineDraft.Text(e, "StartAnchorGuid") ==
                XaiverTimelineDraft.Text(anchors[1], "Guid"));
            selected["Offset"] = 0.25m;
            selected["EntryGroup"]!["Actions"]![0]!["Message"] = "自訂減傷提示";
            draft.AddEntry(XaiverTimelineDraft.Text(anchors[1], "Guid"), "新增此 Phase 的提示");
            var saved = XaiverTimelineDraft.Open(draft.ToJson());
            var reopened = saved.Validate();
            if (!saved.IsFullUltimateReference || reopened.CanArm || reopened.CueCount != entries.Length + 1 ||
                XaiverUltimateTimelines.EditablePhaseAnchorIndex(saved, raid, 1) != 1 ||
                XaiverUltimateTimelines.EditablePhaseAnchorIndex(saved, raids[(index + 1) % raids.Count], 1) is not null ||
                XaiverTimelineDraft.Text(saved.Root["Anchors"]!.AsArray()[1] as JsonObject, "Name") != "自訂 Phase")
                throw new Exception("Phase edits, added notes, and playback guard must round trip.");
        }

        var scheduled = XaiverUltimateTimelines.CreateFullDraft(raids[0]);
        var phaseAnchors = scheduled.Root["Anchors"]!.AsArray();
        var secondPhase = phaseAnchors[1]!.AsObject();
        var assigned = XaiverTimelineDraft.NewSkillHint(37, 16138, "無情");
        var mitigation = XaiverTimelineDraft.NewSkillHint(19, 7531, "鐵壁");
        var group = XaiverTimelineDraft.NewNode("action");
        group["Actions"] = new JsonArray(assigned, mitigation);
        scheduled.AddEntry(XaiverTimelineDraft.Text(secondPhase, "Guid"), "第二階段技能", group);
        scheduled.Root["Entries"]!.AsArray()[^1]!["Offset"] = 3.5;
        var reopenedSchedule = XaiverTimelineDraft.Open(scheduled.ToJson());
        var planned = reopenedSchedule.Validate();
        if (planned.CanArm || planned.ExecutesOpener ||
            !planned.Preview.Any(cue => cue.ActionId == 16138 && cue.Label == "無情") ||
            !planned.Preview.Any(cue => cue.ActionId == 7531 && cue.Label == "鐵壁") ||
            XaiverTimelineDraft.Seconds(reopenedSchedule.Root["Entries"]!.AsArray()[^1]!.AsObject(), "Offset") != 3.5 ||
            XaiverUltimateTimelines.DutyLevel(733) != 70 || XaiverUltimateTimelines.DutyLevel(887) != 80 ||
            XaiverUltimateTimelines.DutyLevel(1122) != 90 || XaiverUltimateTimelines.DutyLevel(1363) != 100 ||
            XaiverUltimateTimelines.DutyLevel(0) != 0)
            throw new Exception("Planned skills must retain IDs, labels and phase offsets without arming the combined reference.");
        secondPhase["Sync"] = new JsonObject { ["Type"] = "CastStart", ["ActionId"] = 100, ["NpcNameId"] = 200 };
        var originalText = scheduled.ToJson();
        var syncDraft = XaiverUltimateTimelines.CreatePhaseSyncTest(scheduled, 1, 37);
        var testPlan = syncDraft.Validate();
        if (scheduled.ToJson() != originalText || testPlan.ReferenceOnly || !testPlan.CanArm || testPlan.ExecutesOpener ||
            testPlan.Job != 37 || testPlan.Territory != 733 || testPlan.CueCount != 1 ||
            testPlan.Evaluate(50_000, []).Count != 0 ||
            testPlan.Evaluate(50_000, [new(100, 20_000, 1, 201)]).Count != 0 ||
            testPlan.Evaluate(23_499, [new(100, 20_000, 1, 200)]).Count != 0 ||
            testPlan.Evaluate(23_500, [new(100, 20_000, 1, 200)]).Single().ActionId != 16138)
            throw new Exception("Phase test must preserve the original, wait for observed identity and copy only the chosen job.");
        secondPhase["Sync"] = new JsonObject { ["Type"] = "None" };
        try
        {
            _ = XaiverUltimateTimelines.CreatePhaseSyncTest(scheduled, 1, 37);
            throw new Exception("Unverified phase may not use nominal reference time.");
        }
        catch (FormatException) { }

        try
        {
            _ = XaiverTimelineDraft.NewSkillHint(37, 0, "非法 ID");
            throw new Exception("Do not save an empty chosen skill.");
        }
        catch (ArgumentException) { }

        var bossDraft = XaiverUltimateTimelines.CreateFullDraft(raids[0]);
        var bossAnchors = bossDraft.Root["Anchors"]!.AsArray();
        var phaseOne = bossAnchors[0]!.AsObject();
        var track = XaiverUltimateTimelines.BossTrack(bossDraft, phaseOne);
        if (track.Count != 22 || track[0].Name != "垂直下落" || track[0].OriginalName != "Plummet" || track[0].Kind != XaiverUltimateBossCueKind.ActionEffect ||
            track[0].SourceSeconds != 6.5m || track[0].PhaseSeconds != 6.5 || track[0].TimelineSeconds != 6.5)
            throw new Exception("The boss track should expose the source skill and both reference clocks.");
        var raw = bossDraft.Root["Entries"]!.AsArray()[track[0].EntryIndex]!.AsObject();
        raw["Name"] = "Plummet"; // Older saved stock name.
        if (XaiverUltimateTimelines.DisplayEntryName(bossDraft, raw) != "垂直下落" ||
            XaiverTimelineDraft.Text(raw, "Name") != "Plummet")
            throw new Exception("Existing drafts display localized stock names without rewriting the saved JSON.");
        raw["Name"] = "自訂名稱";
        if (XaiverUltimateTimelines.DisplayEntryName(bossDraft, raw) != "自訂名稱")
            throw new Exception("User labels must not be overwritten.");
        raw["Offset"] = 4.25;
        raw["Enabled"] = false;
        bossDraft.AddEntry(XaiverTimelineDraft.Text(phaseOne, "Guid"), "玩家安排的技能", group: group);
        var editedTrack = XaiverUltimateTimelines.BossTrack(bossDraft, phaseOne);
        if (editedTrack.Count != track.Count || editedTrack[0].Name != "垂直下落" ||
            editedTrack[0].PhaseSeconds != 4.25 || editedTrack[0].SourceSeconds != 6.5m || editedTrack[0].Enabled)
            throw new Exception("Player actions never masquerade as boss cues; provenance survives editing and disabling.");
        var secondTrack = XaiverUltimateTimelines.BossTrack(bossDraft, bossAnchors[1]!.AsObject());
        if (secondTrack.Count != 83 || secondTrack[0].TimelineSeconds <= secondTrack[0].PhaseSeconds ||
            !secondTrack.Any(cue => cue.SourceLabel.Length > 0))
            throw new Exception("Phase changes must show the correct encounter cues, full offsets and branch evidence.");

        int total = 0;
        foreach (var raid in raids)
        {
            var full = XaiverUltimateTimelines.CreateFullDraft(raid);
            var cues = full.Root["Anchors"]!.AsArray().OfType<JsonObject>()
                .SelectMany(phase => XaiverUltimateTimelines.BossTrack(full, phase)).ToArray();
            total += cues.Length;
            if (cues.Any(c => !c.Name.Any(ch => ch is >= '\u3400' and <= '\u9fff') && c.Name != "Hello, World") ||
                !cues.Any(c => c.Tags.HasFlag(XaiverUltimateMechanicTags.Tankbuster)) ||
                !cues.Any(c => c.Tags.HasFlag(XaiverUltimateMechanicTags.Raidwide)) ||
                !cues.Any(c => c.Tags.HasFlag(XaiverUltimateMechanicTags.Area)))
                throw new Exception($"Missing localized coverage or mechanic tags: {raid.Name}.");
        }
        if (total != 1666 ||
            !secondTrack.Any(c => c.OriginalName == "Thermionic Burst" && c.Name == "熱離子爆發" && c.Tags == XaiverUltimateMechanicTags.Area) ||
            !secondTrack.Any(c => c.OriginalName == "Bahamut's Claw x5" && c.Tags == XaiverUltimateMechanicTags.Tankbuster))
            throw new Exception("Every existing cue must survive; localized labels must distinguish tankbusters and area damage.");

        var dmu = raids[^1];
        var fragments = Enumerable.Range(0, dmu.Phases.Count).SelectMany(i => XaiverUltimateTimelines.ReadPhase(dmu, i)).ToArray();
        if (!fragments.Any(x => x.SourceOrigin >= 10_000) || fragments.Any(x => x.Cues[^1].SourceSeconds - x.SourceOrigin > 500))
            throw new Exception("DMU branch/enrage virtual clocks must not be concatenated.");
        Console.WriteLine($"PASS: Seven source-pinned Ultimate rehearsal libraries, {count} source events, full editable phase anchors, isolated segment drafts, no live playback of full references.");
    }

    private static void TestUcobRaidObserver()
    {
        var source = XaiverTimelinePlan.UcobRaidPreviewSource();
        var plan = XaiverTimelinePlan.Parse(source);
        if (!plan.CanArm || !plan.IsUcobRaidPreview || plan.ReferenceOnly || plan.ExecutesOpener ||
            plan.Territory != 733 || plan.CueCount < 80 || plan.Countdown.Count != 0 ||
            plan.Evaluate(3_000_000, []).Count != 0)
            throw new Exception("UCoB raid preview must retain the full reference without scheduling its nominal clock.");
        var marked = JsonNode.Parse(source)!.AsObject();
        marked["Root"] = JsonNode.Parse(
            """{"Type":"action","Actions":[{"Type":"forceskill","ActionId":99},{"Type":"hudvisible","Visible":true}]}""");
        var imported = XaiverTimelinePlan.Parse(marked.ToJsonString());
        if (imported.ExecutesOpener || imported.Preview.Any(x => x.ActionId != 0 || x.HudVisible.HasValue) ||
            imported.Evaluate(10_000, []).Count != 0)
            throw new Exception("A marked UCoB preview must never execute or adopt arbitrary supplied actions.");

        var timeline = new XaiverTimelinePlayback();
        timeline.Load(plan);
        if (timeline.Arm(new(1, 37, 979), false))
            throw new Exception("UCoB raid preview must not arm on the wooden-dummy map.");
        var ctx = new XaiverTimelineContext(1, 37, 733);
        var appliedSource = System.Text.Json.Nodes.JsonNode.Parse(XaiverTimelinePlan.UcobRaidPreviewSource())!.AsObject();
        appliedSource["xaiverRaidBindings"] = System.Text.Json.Nodes.JsonNode.Parse("""
           [
             {"TriggerActionId":9897,"Action":{"Type":"queueaction","JobId":37,"ActionId":16138}},
             {"TriggerActionId":9897,"Action":{"Type":"forceaction","JobId":37,"ActionId":16164}},
             {"TriggerActionId":9897,"Action":{"Type":"forceaction","JobId":31,"ActionId":2878}},
             {"TriggerActionId":9897,"Action":{"Type":"joboptions","JobId":37,"Options":[{"Key":"skill:16138","Enabled":false}]}},
             {"TriggerActionId":9901,"Action":{"Type":"forceaction","JobId":37,"ActionId":16143}}
           ]
           """);
        var raidApplication = XaiverTimelinePlan.Parse(appliedSource.ToJsonString());
        if (!raidApplication.IsUcobRaidPreview || !raidApplication.HasLiveSkillNodes ||
            !raidApplication.HasJobOptionNodes || raidApplication.RaidBindings.Count != 5)
            throw new Exception("Raid application roundtrip must preserve explicit bindings without altering observations.");
        var app = new XaiverTimelinePlayback();
        app.Load(raidApplication);
        if (!app.Arm(ctx, false)) throw new Exception("Read-only rearm should still be permitted.");
        app.Observe(ctx, true, 1000);
        app.ObserveUcobRaid([new(11, XaiverUcobRaidPreview.Twintania, true, false, 9897, 0)], false, false);
        if (app.NextLiveSkill() != null || app.JobOptionsFor(37).Count != 0)
            throw new Exception("Loading an applied profile must not authorize either type of control.");
        app.Stop();
        if (!app.Arm(ctx, false, useLiveSkills: true, useJobOptions: true))
            throw new Exception("Explicit raid controls should arm for correct map and job.");
        app.Observe(ctx, true, 2000);
        app.ObserveUcobRaid([new(11, XaiverUcobRaidPreview.Twintania, true, false, 9901, 0)], false, false);
        if (app.NextLiveSkill() != null) throw new Exception("Effect-only ID may not trigger the live raid binding.");
        app.Observe(ctx, true, 2100);
        app.ObserveUcobRaid([new(11, XaiverUcobRaidPreview.Twintania, true, false, 9897, 100)], false, false);
        var forcedRaid = app.NextLiveSkill();
        if (forcedRaid?.ActionId != 16164 || app.JobOptionsFor(37).Single().Enabled)
            throw new Exception("Actual cast applies the chosen job option, and force precedes ordinary queue.");
        app.FinishLiveSkill(forcedRaid.Value, true, "accepted");
        if (app.NextLiveSkill()?.ActionId != 16138)
            throw new Exception("Regular binding for this job remains queued once.");
        app.Stop();
        if (app.NextLiveSkill() != null || app.JobOptionsFor(37).Count != 0)
            throw new Exception("Stop must discard raid actions and restore settings.");
        if (!timeline.Arm(ctx, false)) throw new Exception("UCoB raid preview did not arm in its own duty.");
        const uint twin = XaiverUcobRaidPreview.Twintania, nael = XaiverUcobRaidPreview.Nael,
            baha = XaiverUcobRaidPreview.Bahamut;
        const long pull = 100_000;
        static XaiverUcobActor A(ulong id, uint oid, bool selectable = true, bool dead = false,
            uint cast = 0, long onset = -1) => new(id, oid, selectable, dead, cast, onset);
        void Frame(long elapsed, XaiverUcobActor[] actors, bool combat = true, bool dead = false,
            bool cutscene = false, bool status = false)
        {
            timeline.Observe(cutscene ? default : ctx, combat, pull + elapsed, dead, cutscene);
            timeline.ObserveUcobRaid(actors, status, cutscene);
            timeline.Process();
        }
        int Hits(uint row) => timeline.Journal.Snapshot().Count(x => x.Row == row &&
            x.State == XaiverTimelineJournalState.Synced);

        Frame(0, [A(11, twin)]);
        Frame(1000, [A(11, twin, cast: 9897, onset: 1000)]);
        Frame(1200, [A(11, twin, cast: 9897, onset: 1040)]);
        Frame(1900, [A(11, twin, cast: 9901, onset: 1900)]); // Liquid Hell is effect-only.
        Frame(2500, [A(11, twin, cast: 9897, onset: 2500)]);
        Frame(3000, [A(12, nael, cast: 9922, onset: 3000)]);
        Frame(4000, [A(13, baha, cast: 9941, onset: 4000)]);
        Frame(5000, [A(13, baha, cast: 9959, onset: 5000)]);
        Frame(5500, [A(11, twin), A(12, nael), A(13, baha, selectable: false)]);
        Frame(5800, [A(12, nael, cast: 9914, onset: 5800)]);
        if (!timeline.MayObserveUcobCutscene || Hits(9897) != 2 || Hits(9922) != 1 ||
            Hits(9941) != 1 || Hits(9959) != 1 || Hits(9914) != 1 || Hits(9901) != 0)
            throw new Exception("P1–P4 must observe only supported actual actor casts, with repeats and deduplication.");
        Frame(6000, [A(11, twin, false, true), A(12, nael, false, true)], combat: false, dead: true,
            cutscene: true, status: true);
        Frame(6500, [], combat: false, dead: true, cutscene: true);
        Frame(7000, [A(99, baha, cast: 9964, onset: 7000)], combat: false);
        Frame(7300, [A(13, baha, false, cast: 9962, onset: 7300)], combat: false);
        if (!timeline.InProgress || timeline.Recent.Count != 0 || Hits(9964) != 0 || Hits(9962) != 0)
            throw new Exception("No Golden cue before the same Bahamut is observed as selectable.");
        Frame(8000, [A(13, baha, cast: 9964, onset: 8000)]);
        Frame(8250, [A(13, baha, cast: 9964, onset: 8050)]);
        if (timeline.MayObserveUcobCutscene || Hits(9964) != 1 ||
            timeline.Recent.Count(x => x.Label.StartsWith("P5", StringComparison.Ordinal)) != 1)
            throw new Exception("Golden Bahamut must open once on the actual selectable actor and a Golden-only cast.");
        timeline.Stop("團滅");
        if (timeline.InProgress || timeline.Recent.Count != 0) throw new Exception("Wipe retained UCoB state.");
        if (!timeline.Arm(ctx, false)) throw new Exception("UCoB did not rearm after wipe.");
        timeline.Observe(ctx, true, pull + 12_000);
        timeline.ObserveUcobRaid([A(13, baha, cast: 9964, onset: 8000)], false, false);
        if (timeline.Recent.Count != 0 || Hits(9964) != 0 || timeline.HudOverride.HasValue)
            throw new Exception("An old Golden event leaked into the next pull.");
    }
    private static void TestDsrCastObserver()
    {
        var plan = XaiverTimelinePlan.Parse(XaiverTimelinePlan.DsrRaidPreviewSource());
        if (!plan.IsDsrRaidPreview || !plan.IsObservedRaidPreview || plan.ExecutesOpener || plan.WatchedActions.Count != 0)
            throw new Exception("DSR preview must not execute reference time or player actions.");

        var playback = new XaiverTimelinePlayback();
        playback.Load(plan);
        var context = new XaiverTimelineContext(100, 23, XaiverDsrRaidPreview.Territory);
        if (playback.Arm(context with { Territory = 788 }, false) || !playback.Arm(context, false, useLiveSkills: true, useJobOptions: true))
            throw new Exception("DSR preview must use the TerritoryType row and arm only in duty.");
        playback.Observe(context, true, 1000);
        playback.ObserveDsrRaid([new(1, XaiverDsrRaidPreview.Grinnaux, false, 25302, 0)]);
        if (playback.Recent.Count != 1 || playback.Recent[0].Label != "P1｜多維空間斬" ||
            playback.NextLiveSkill() is not null || playback.JobOptionsFor(23).Count != 0)
            throw new Exception("DSR cast must produce only one matching cue.");
        playback.Observe(context, true, 1100, true);
        playback.ObserveDsrRaid([new(2, XaiverDsrRaidPreview.Thordan, false, 25544, 100)]);
        playback.Observe(context, true, 1300);
        playback.ObserveDsrRaid([new(2, XaiverDsrRaidPreview.Thordan, false, 25544, 103)]);
        if (!playback.InProgress || playback.Recent.Count != 0)
            throw new Exception("DSR death must not reset playback or replay death-window casts.");
        playback.Observe(context, false, 1400);
        if (playback.InProgress || !playback.Arm(context, false))
            throw new Exception("DSR wipe must allow clean rearming.");
        playback.Observe(context, true, 2000);
        playback.ObserveDsrRaid([new(22, XaiverDsrRaidPreview.Thordan, false, 25544, 0)]);
        if (playback.Recent.Count != 1 || playback.Recent[0].Label != "P2｜阿斯卡隆之仁・隱秘")
            throw new Exception("DSR checkpoint restart must not depend on a P1 cast.");

        var raid = new XaiverDsrRaidPreview();
        static XaiverDsrActor A(ulong id, uint oid, uint action, long t) => new(id, oid, false, action, t);
        // Witness order from fight 2; rescaled sample deliberately not equal to FFLogs clock.
        (uint Oid, uint Action)[] cues =
        [
            (XaiverDsrRaidPreview.Thordan, 25544), (XaiverDsrRaidPreview.Thordan, 25555),
            (XaiverDsrRaidPreview.Thordan, 25569), (XaiverDsrRaidPreview.Nidhogg, 26381),
            (XaiverDsrRaidPreview.RightEye, 26814), (XaiverDsrRaidPreview.ThordanP5, 27526),
            (XaiverDsrRaidPreview.ThordanP5, 27529), (XaiverDsrRaidPreview.ThordanP5, 27538)
        ];
        var now = 500L;
        foreach (var (oid, action) in cues)
        {
            var observations = raid.Observe(now, [A(oid, oid, action, now)], false);
            if (observations.Count != 1 || observations[0].Action != action)
                throw new Exception("A selected DSR report cast was not observed.");
            now += 500;
        }

        if (raid.Observe(now, [A(9, XaiverDsrRaidPreview.Charibert, 25316, now),
                               A(8, XaiverDsrRaidPreview.Thordan, 27529, now)], false).Count != 0)
            throw new Exception("Rewind or mismatched Thordan actors must not trigger unwitnessed transitions.");
        var dragons = raid.Observe(now,
            [A(55, XaiverDsrRaidPreview.NidhoggP6, 27954, now), A(56, XaiverDsrRaidPreview.Hraesvelgr, 27957, now)], false);
        if (dragons.Count != 2 || dragons.Any(x => x.Phase != 6))
            throw new Exception("Concurrent P6 breath cues must not suppress each other.");
        if (raid.Observe(now + 100,
            [A(55, XaiverDsrRaidPreview.NidhoggP6, 27954, now + 20), A(99, XaiverDsrRaidPreview.Hraesvelgr, 27956, now + 100)], false).Count != 0)
            throw new Exception("Duplicate or different-instance DSR casts must not change the current observation.");
        now += 500;
        foreach (var id in new uint[] { 28059, 28051, 28057, 28206 })
        {
            var signals = raid.Observe(now, [A(77, XaiverDsrRaidPreview.DragonKing, id, now)], false);
            if (signals.Count != 1 || signals[0].Action != id ||
                (id == 28206 && !signals[0].Label.Contains("開始讀條")))
                throw new Exception("P7 cast start is not the enrage resolution.");
            now += 500;
        }
        if (raid.Observe(now, [A(55, XaiverDsrRaidPreview.NidhoggP6, 27954, now)], false).Count != 0)
            throw new Exception("P6 cannot resurface after P7.");
    }

    private static void TestTeaRaidObserver()
    {
        const uint liquid = XaiverTeaRaidPreview.LivingLiquid, hand = XaiverTeaRaidPreview.LiquidHand,
            bj = XaiverTeaRaidPreview.BruteJustice, cc = XaiverTeaRaidPreview.CruiseChaser,
            prime = XaiverTeaRaidPreview.AlexanderPrime, perfect = XaiverTeaRaidPreview.PerfectAlexander;
        static XaiverTeaActor A(ulong id, uint oid, bool target = true, uint hp = 100,
            bool dead = false, uint cast = 0, long onset = -1)
            => new(id, oid, target, dead, hp, 100, cast != 0, cast, onset);
        var observer = new XaiverTeaRaidPreview();
        void Must(bool ok, string name) { if (!ok) throw new Exception("TEA: " + name); }
        IReadOnlyList<XaiverTeaSignal> F(int time, params XaiverTeaActor[] a) => observer.Observe(time, a);
        Must(F(0, A(1, liquid, false, cast: 18470, onset: 0)).Count == 0 && observer.Phase == 0,
            "No phase or cast from an untargetable start.");
        Must(F(100, A(1, liquid, cast: 18470, onset: 100)).Any(x => x.Action == 18470),
            "Witnessed TC opening boss cast");
        Must(F(200, A(1, liquid, cast: 18470, onset: 120), A(2, hand, cast: 18477, onset: 190))
            .Select(x => x.Action).SequenceEqual(new uint[] { 18477 }), "Dedup and correct Hand actor");
        Must(F(300, A(3, bj), A(4, cc)).Count == 0 && observer.Phase == 1, "Absence is not death");
        Must(F(400, A(1, liquid, false, 0, true), A(3, bj), A(4, cc, false)).Count == 0 &&
            observer.MayObserveIntermission, "One selectable boss is insufficient");
        F(500, A(3, bj), A(4, cc));
        Must(observer.Phase == 2 &&
            F(600, A(3, bj, cast: 18494, onset: 600), A(4, cc, cast: 18882, onset: 600)).Count == 2,
            "Each P2 boss independently supplies its own cast");
        Must(F(700, A(3, bj, false), A(4, cc, false), A(5, prime)).Count == 0 && observer.Phase == 2,
            "Preplaced full-HP actors do not establish a transition");
        Must(F(800, A(3, bj, false, 1), A(4, cc, false, 1), A(5, prime, false, cast: 18522, onset: 800))
            .Any(x => x.Action == 18522) && observer.Phase == 2, "Stasis is not a targetability signal");
        F(900, A(5, prime));
        Must(observer.Phase == 3 &&
            F(1100, A(5, prime, false, 1, cast: 19029, onset: 1100), A(6, perfect)).Single().Action == 19029,
            "Prime at 1 HP while casting does not enter P4");
        Must(F(1300, A(5, prime, false, 1), A(6, perfect), A(7, perfect)).Count == 0 && observer.Phase == 3,
            "Ambiguous P4 actors fail closed");
        F(1400, A(5, prime, false, 1), A(6, perfect));
        Must(observer.Phase == 4 && F(1600, A(7, perfect, cast: 18557, onset: 1600)).Count == 0,
            "Only the locked Perfect Alexander emits P4 cues");
        Must(observer.Observe(1800, [A(6, perfect, cast: 18557, onset: 1800)], suppressCues: true).Count == 0 &&
            F(1900, A(6, perfect, cast: 18557, onset: 1800)).Count == 0, "Death and revival cannot replay an old cue");
        Must(F(2100, A(6, perfect, cast: 18555, onset: 2100)).Single().Action == 18555, "Fresh P4 cue");
        observer.Reset();
        Must(F(0, A(6, perfect, cast: 18555, onset: 0)).Count == 0 && observer.Phase == 0,
            "Reset clears the encounter and cast anchors");
    }

    private static void TestUwuRaidObserver()
    {
        var plan = XaiverTimelinePlan.Parse(XaiverTimelinePlan.UwuRaidPreviewSource());
        if (!plan.IsUwuRaidPreview || plan.IsUcobRaidPreview || plan.ExecutesOpener ||
            plan.Preview.Any(c => !c.Label.StartsWith("參考｜")) || plan.Territory != 777)
            throw new Exception("UWU preview must be map-limited and reference-only at the cue-list level.");
        var playback = new XaiverTimelinePlayback();
        playback.Load(plan);
        if (playback.Arm(new(1, 19, 733), false) || !playback.Arm(new(1, 19, 777), false, useLiveSkills: true))
            throw new Exception("UWU preview may only arm in its own duty.");
        playback.Observe(new(1, 19, 777), true, 100);
        playback.Process();
        if (playback.Recent.Count != 0 || playback.NextLiveSkill() is not null)
            throw new Exception("Reference rows and native skills may not run in the observation preview.");
        playback.ObserveUwuRaid([new(10, XaiverUwuRaidPreview.Garuda, true, false, 100, 11091, 0)]);
        if (playback.Recent.All(c => c.Label != "螺旋氣流"))
            throw new Exception("Real actor/cast pair should reach playback.");
        playback.Stop("團滅");
        if (playback.InProgress || playback.Recent.Count != 0)
            throw new Exception("A stopped UWU observation must clear its pull evidence.");

        var watch = new XaiverUwuRaidPreview();
        XaiverUwuActor a(ulong id, uint oid, uint action, long time, bool select = true) => new(id, oid, select, false, 100, action, time);
        watch.Observe(100, [a(1, XaiverUwuRaidPreview.Garuda, 11091, 100)], false);
        if (watch.Observe(150, [a(1, XaiverUwuRaidPreview.Garuda, 11091, 102)], false).Count != 0)
            throw new Exception("Read polling must not replay the same cast.");
        watch.Observe(200, [new(1, XaiverUwuRaidPreview.Garuda, false, false, 1), a(2, XaiverUwuRaidPreview.Ifrit, 11102, 200)], false);
        watch.Observe(300, [new(2, XaiverUwuRaidPreview.Ifrit, false, false, 1), a(3, XaiverUwuRaidPreview.Titan, 11517, 300, false)], false);
        if (watch.Phase != 3 || watch.MayHoldIntermission ||
            watch.Observe(400, [a(4, XaiverUwuRaidPreview.Ultima, 11147, 400, false)], false).Count != 0)
            throw new Exception("A cast or FFLogs phase cannot by itself establish Titan departure.");
        watch.Observe(500, [new(3, XaiverUwuRaidPreview.Titan, false, false, 1)], false);
        if (!watch.MayHoldIntermission || watch.Observe(550,
            [a(4, 0x233C, 11509, 550), a(5, 0x221C, 11123, 550)], false).Count != 0)
            throw new Exception("Instant effects are not timed cast triggers and cannot prove targetability.");
        var intro = watch.Observe(600, [a(4, XaiverUwuRaidPreview.Ultima, 11147, 600, false)], false);
        if (intro.All(x => x.Action != 11147) || intro.Any(x => x.Label.Contains("可選取")))
            throw new Exception("Ultima cast alert must not assert targetability.");
        if (watch.Observe(700, [a(4, XaiverUwuRaidPreview.Ultima, 0, 700)], false).All(x => !x.Label.Contains("可選取")))
            throw new Exception("An explicit observation of the same Ultima instance should unlock the P4 targetable cue.");
        uint[] expected = [11143, 11126, 11596, 11597, 11147, 11144];
        var actual = expected.SelectMany((id, index) => watch.Observe(1000 + index * 100,
            [a(4, XaiverUwuRaidPreview.Ultima, id, 1000 + index * 100)], false)).Select(x => x.Action);
        if (!actual.SequenceEqual(expected))
            throw new Exception("The witnessed representative later-weapon casts must retain order.");
        if (watch.Observe(1800, [a(9, XaiverUwuRaidPreview.Garuda, 11093, 1800)], true).Count != 0 ||
            watch.Observe(1850, [a(9, XaiverUwuRaidPreview.Garuda, 11093, 1800)], false).Count != 0)
            throw new Exception("Death suppresses a cue without allowing it to replay later.");
        watch.Reset();
        if (watch.Phase != 0 || watch.Observe(2000, [a(4, XaiverUwuRaidPreview.Ultima, 11147, 2000)], false).Count != 0)
            throw new Exception("Old-pull actors cannot open a newly armed timeline.");
    }
    private static void TestObservedRaidIsolationAcrossVariants()
    {
        (string Source, uint Territory)[] variants =
        [
            (XaiverTimelinePlan.UcobRaidPreviewSource(), XaiverUcobRaidPreview.Territory),
            (XaiverTimelinePlan.UwuRaidPreviewSource(), XaiverUwuRaidPreview.Territory),
            (XaiverTimelinePlan.TeaRaidPreviewSource(), XaiverTeaRaidPreview.Territory),
        ];
        foreach (var (source, territory) in variants)
        {
            var plan = XaiverTimelinePlan.Parse(source);
            var pb = new XaiverTimelinePlayback();
            pb.Load(plan);
            if (!plan.IsObservedRaidPreview || !plan.CanArm || plan.Territory != territory ||
                plan.Evaluate(30_000, []).Count != 0 || !pb.Arm(new(7, 31, territory), false,
                    useHudSettings: true, useLiveSkills: true, useJobOptions: true))
                throw new Exception($"Observed raid {territory} did not preserve explicit map and observation scope.");
            pb.Observe(new(7, 31, territory), true, 1000);
            pb.Process();
            if (pb.JobOptionsFor(31).Count != 0 || pb.NextLiveSkill().HasValue || pb.HudOverride.HasValue ||
                pb.Recent.Count != 0 || !pb.InProgress)
                throw new Exception($"Observed raid {territory} exposed unsupported nominal cues/actions.");
        }
    }

    // Simulated object-table evidence, not a claim of an in-duty or FFLogs targetability capture.
    private static void TestEarlyUltimateBindings()
    {
        static XaiverTimelinePlayback Bound(string source, XaiverTimelineContext ctx, uint verifiedCast, bool requireBoss = false)
        {
            var json = JsonNode.Parse(source)!.AsObject();
            json["xaiverRaidBindings"] = new JsonArray(new JsonObject
            {
                ["TriggerActionId"] = JsonValue.Create(verifiedCast),
                ["RequireObservedBoss"] = requireBoss,
                ["Action"] = new JsonObject
                {
                    ["Type"] = "queueaction",
                    ["JobId"] = 31,
                    ["ActionId"] = 2878,
                },
            });
            var plan = XaiverTimelinePlan.Parse(json.ToJsonString());
            var playback = new XaiverTimelinePlayback();
            playback.Load(plan);
            if (!plan.HasLiveSkillNodes || !playback.Arm(ctx, false, useLiveSkills: true))
                throw new Exception("Fixture must use an explicitly authorized raid binding.");
            return playback;
        }

        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception("Early Ultimate observed binding: " + detail);
        }

        {
            var ctx = new XaiverTimelineContext(1, 31, XaiverUcobRaidPreview.Territory);
            var pb = Bound(XaiverTimelinePlan.UcobRaidPreviewSource(), ctx, 9964);
            const uint twin = XaiverUcobRaidPreview.Twintania, nael = XaiverUcobRaidPreview.Nael, baha = XaiverUcobRaidPreview.Bahamut;
            void Frame(long tick, XaiverUcobActor[] actors)
            {
                pb.Observe(ctx, true, 10_000 + tick);
                pb.ObserveUcobRaid(actors, false, false);
                pb.Process();
            }
            Frame(0, [new(11, twin, true, false, 0, -1)]);
            Frame(500, [new(12, nael, true, false, 0, -1)]);
            Frame(900, [new(13, baha, true, false, 9959, 900)]);
            Frame(1500, [new(11, twin, true, false, 0, -1), new(12, nael, true, false, 0, -1)]);
            Frame(2000, [new(11, twin, false, true, 0, -1), new(14, baha, true, false, 9964, 2000)]);
            Check(!pb.NextLiveSkill().HasValue, "UCoB: one dead add plus a different Bahamut does not authorize P5");
            Frame(2500, [new(12, nael, false, true, 0, -1), new(13, baha, false, false, 9964, 2500)]);
            Check(!pb.NextLiveSkill().HasValue, "UCoB: correct Golden cast but still not selectable");
            Frame(3500, [new(13, baha, true, false, 9964, 3500)]);
            Check(pb.NextLiveSkill()?.ActionId == 2878, "UCoB: matching targetable Golden cast queues a binding");
            pb.Stop("團滅");
            Check(!pb.NextLiveSkill().HasValue, "UCoB: wipe discards queued action");
            Check(pb.Arm(ctx, false, useLiveSkills: true), "UCoB: rearm after wipe");
            Frame(0, [new(13, baha, true, false, 9964, 0)]);
            Check(!pb.NextLiveSkill().HasValue, "UCoB: old phase actor cannot reopen P5 in a new pull");
        }

        {
            var ctx = new XaiverTimelineContext(1, 31, XaiverUwuRaidPreview.Territory);
            var pb = Bound(XaiverTimelinePlan.UwuRaidPreviewSource(), ctx, 11143, requireBoss: true);
            const uint garuda = XaiverUwuRaidPreview.Garuda, ifrit = XaiverUwuRaidPreview.Ifrit,
                titan = XaiverUwuRaidPreview.Titan, ultima = XaiverUwuRaidPreview.Ultima;
            static XaiverUwuActor A(ulong instance, uint oid, long start, uint cast = 0, bool selectable = true, uint hp = 100)
                => new(instance, oid, selectable, false, hp, cast, start, NativeCastLength: cast == 11143 ? 4000 : 0);
            void Frame(long tick, XaiverUwuActor[] actors, bool dead = false)
            {
                pb.Observe(ctx, true, 10_000 + tick, dead);
                pb.ObserveUwuRaid(actors);
                pb.Process();
            }
            Frame(0, [A(11, garuda, 0)]);
            Frame(500, [A(11, garuda, 500, selectable:false, hp:1), A(12, ifrit, 500, 11102)]);
            Frame(900, [A(12, ifrit, 900, selectable:false, hp:1), A(13, titan, 900, 11517, false)]);
            Frame(1500, [A(13, titan, 1500, selectable: false, hp: 1)]);
            Frame(2100, [A(14, ultima, 2100, 11147, false)]);
            Check(pb.Journal.Snapshot().Any(x => x.Row == 11147) && !pb.NextLiveSkill().HasValue,
                "UWU: the debut mechanic may be shown without queueing the separate post-return binding");
            Frame(2800, [A(15, ultima, 2800, 11143)]);
            Check(!pb.NextLiveSkill().HasValue, "UWU: a different Ultima instance cannot release the binding");
            Frame(3500, [A(14, ultima, 3500)]);
            Frame(4000, [A(14, ultima, 4000, 11143)], dead: true);
            Frame(4100, [A(14, ultima, 4000, 11143)]);
            Check(!pb.NextLiveSkill().HasValue, "UWU: revival does not submit the cast seen during personal death");
            Frame(4500, [A(14, ultima, 4500, 11143)]);
            var u = pb.NextLiveSkill();
            Check(u is { ActionId: 2878, ObservedBossTicket: not null } &&
                pb.CheckObservedBossSubmission(u.Value, 14, ultima, true, 14_550) == XaiverRaidBindingPermit.Permit,
                "UWU: a fresh, guarded post-return cast can queue after revival");
            Frame(4600, [A(14, ultima, 4600, selectable: false)]);
            Frame(4700, [A(14, ultima, 4500, 11143)]);
            Check(!pb.NextLiveSkill().HasValue, "UWU: returning Ultima cannot release the previous window.");
        }

        {
            var ctx = new XaiverTimelineContext(1, 31, XaiverTeaRaidPreview.Territory);
            var pb = Bound(XaiverTimelinePlan.TeaRaidPreviewSource(), ctx, 18557, requireBoss: true);
            const uint liquid = XaiverTeaRaidPreview.LivingLiquid, bj = XaiverTeaRaidPreview.BruteJustice, cc = XaiverTeaRaidPreview.CruiseChaser,
                ap = XaiverTeaRaidPreview.AlexanderPrime, pa = XaiverTeaRaidPreview.PerfectAlexander;
            static XaiverTeaActor A(ulong instance, uint oid, long start, uint cast = 0,
                bool selectable = true, uint hp = 100, bool dead = false)
                => new(instance, oid, selectable, dead, hp, 100, cast != 0, cast, start);
            void Frame(long tick, XaiverTeaActor[] actors)
            {
                pb.Observe(ctx, true, 10_000 + tick);
                pb.ObserveTeaRaid(actors, false);
                pb.Process();
            }
            Frame(0, [A(11, liquid, 0)]);
            Frame(500, [A(11, liquid, 500, selectable: false, hp: 0, dead: true), A(12, bj, 500), A(13, cc, 500)]);
            Frame(900, [A(12, bj, 900, selectable: false, hp: 1), A(13, cc, 900), A(14, ap, 900, 18522, false)]);
            Check(!pb.Journal.Snapshot().Any(x => x.Row == 18522) && !pb.NextLiveSkill().HasValue,
                "TEA: a single unavailable twin is insufficient even with incoming Stasis");
            Frame(1500, [A(12, bj, 1500, selectable: false, hp: 1), A(13, cc, 1500, selectable: false),
                A(14, ap, 1500, 18522, false)]);
            Check(pb.Journal.Snapshot().Any(x => x.Row == 18522) && !pb.NextLiveSkill().HasValue,
                "TEA: Stasis can appear as a mechanic hint while weapon binding remains unavailable");
            Frame(2200, [A(14, ap, 2200)]);
            Frame(2800, [A(14, ap, 2800, 19029, false, 1), A(15, pa, 2800, 18557)]);
            Check(!pb.NextLiveSkill().HasValue, "TEA: Prime 1 HP but still casting cannot advance P4");
            Frame(3500, [A(14, ap, 3500, selectable: false, hp: 1), A(15, pa, 3500, 18557, false)]);
            Check(!pb.NextLiveSkill().HasValue, "TEA: a Perfect cast alone is not live targetability");
            Frame(4300, [A(15, pa, 4300, 18557)]);
            var a = pb.NextLiveSkill();
            Check(a is { ActionId: 2878, ObservedBossTicket: not null } &&
                pb.CheckObservedBossSubmission(a.Value, 15, pa, true, 14_350) == XaiverRaidBindingPermit.Permit &&
                pb.CheckObservedBossSubmission(a.Value, 16, pa, true, 14_350) == XaiverRaidBindingPermit.WrongTarget,
                "TEA: fresh, same selectable Perfect admits the guarded binding, not a different instance");
            Frame(4400, [A(15, pa, 4400), A(16, pa, 4400)]);
            Check(!pb.NextLiveSkill().HasValue, "TEA: ambiguous Perfect observations revoke queued skills.");
        }
    }


    private static void TestUcobObservedBossSubmit()
    {
        var json = JsonNode.Parse(XaiverTimelinePlan.UcobRaidPreviewSource())!.AsObject();
        json["xaiverRaidBindings"] = JsonNode.Parse("""
            [{"TriggerActionId":9964,"RequireObservedBoss":true,"Action":{"Type":"queueaction","JobId":31,"ActionId":17209}}]
            """);
        var plan = XaiverTimelinePlan.Parse(json.ToJsonString());
        if (!plan.RaidBindings.Single().RequireObservedBoss) throw new Exception("UCoB boss guard not parsed.");
        var unsupported = JsonNode.Parse(XaiverTimelinePlan.TeaRaidPreviewSource())!.AsObject();
        unsupported["xaiverRaidBindings"] = json["xaiverRaidBindings"]!.DeepClone();
        try
        {
            XaiverTimelinePlan.Parse(unsupported.ToJsonString());
            throw new Exception("Unsupported protected profile must fail closed.");
        }
        catch (FormatException) { }

        var ctx = new XaiverTimelineContext(9, 31, XaiverUcobRaidPreview.Territory);
        var pb = new XaiverTimelinePlayback();
        pb.Load(plan);
        if (!pb.Arm(ctx, false, useLiveSkills: true)) throw new Exception("Protected profile cannot arm.");
        const uint twin = XaiverUcobRaidPreview.Twintania, nael = XaiverUcobRaidPreview.Nael,
            baha = XaiverUcobRaidPreview.Bahamut;
        const long pull = 200_000;
        void Frame(long elapsed, XaiverUcobActor[] actors, bool dead = false)
        {
            pb.Observe(ctx, true, pull + elapsed, dead);
            pb.ObserveUcobRaid(actors, false, false);
            pb.Process();
        }
        Frame(0, [new(11, twin, true, false, 0, -1)]);
        Frame(500, [new(12, nael, true, false, 0, -1)]);
        Frame(900, [new(13, baha, true, false, 9959, 900)]);
        Frame(1500, [new(11, twin, true, false, 0, -1), new(12, nael, true, false, 0, -1)]);
        Frame(2000, [new(11, twin, false, true, 0, -1), new(12, nael, false, true, 0, -1)]);
        Frame(2300, [new(13, baha, false, false, 9964, 2300)]);
        if (pb.NextLiveSkill().HasValue) throw new Exception("Protected UCoB cast may not start before the boss is selectable.");
        Frame(2700, [new(13, baha, true, false, 9964, 2700)]);
        var cue = pb.NextLiveSkill() ?? throw new Exception("Fresh UCoB Golden cast did not queue.");
        if (!cue.ObservedBossTicket.HasValue ||
            pb.CheckObservedBossSubmission(cue, 13, baha, true, pull + 2750) != XaiverRaidBindingPermit.Permit)
            throw new Exception("Observed Golden ticket should admit the same living target.");
        if (pb.CheckObservedBossSubmission(cue, 14, baha, true, pull + 2750) != XaiverRaidBindingPermit.WrongTarget ||
            pb.CheckObservedBossSubmission(cue, 13, baha, false, pull + 2750) == XaiverRaidBindingPermit.Permit ||
            pb.CheckObservedBossSubmission(cue, 13, baha, true, pull + 2990) != XaiverRaidBindingPermit.StaleObservation)
            throw new Exception("Replacement, unavailable or stale target may not send a self-targeted offensive action.");
        Frame(2800, []); // missing object identity revokes the old action; it is not proof of a phase change
        Frame(2900, [new(13, baha, true, false, 9964, 2700)]);
        if (pb.NextLiveSkill().HasValue ||
            pb.CheckObservedBossSubmission(cue, 13, baha, true, pull + 2900) == XaiverRaidBindingPermit.Permit)
            throw new Exception("Returning target cannot replay the cancelled old cast.");

        Frame(3200, [new(13, baha, true, false, 9964, 3200)], dead: true);
        Frame(3300, [new(13, baha, true, false, 9964, 3200)]);
        if (pb.NextLiveSkill().HasValue) throw new Exception("Cast during personal death must not replay on revival.");
        Frame(3650, [new(13, baha, true, false, 9964, 3650)]);
        var afterRevival = pb.NextLiveSkill() ?? throw new Exception("Personal death must retain the observed phase.");
        if (afterRevival.ObservedBossTicket!.Value.Epoch.PersonalEpoch == cue.ObservedBossTicket!.Value.Epoch.PersonalEpoch)
            throw new Exception("Revived player must not share the earlier personal epoch.");
        pb.Stop("團滅");
        if (pb.CheckObservedBossSubmission(afterRevival, 13, baha, true, pull + 3670) == XaiverRaidBindingPermit.Permit)
            throw new Exception("Stopped pull must not retain authorizations.");
    }

}
