using System.Text.Json.Nodes;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverJobTimelineRowsTests
{
    private static void Assert(bool result, string cause)
    {
        if (!result) throw new Exception("Job editor: " + cause);
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (FormatException) { return; }
        throw new Exception("An invalid edit was accepted.");
    }

    public static void Run()
    {
        var options = new JsonArray();
        var optionAction = new JsonObject { ["Type"] = "joboptions", ["Options"] = options };
        for (int i = 0; i < 10; i++) options.Add(new JsonObject { ["Key"] = $"option{i}", ["Enabled"] = i < 6 });
        var before = optionAction.ToJsonString();
        Assert(XaiverTimelineOverview.OptionSummary(optionAction) == "批次｜開 6／關 4" && before == optionAction.ToJsonString(),
            "batch count changes draft or counts inherited settings");
        options.RemoveAt(0);
        Assert(XaiverTimelineOverview.OptionSummary(optionAction) == "批次｜開 5／關 4", "reset to inherited");
        // A small offline per-job fixture, not a replacement for the in-client Action sheet.
        Dictionary<uint, uint> samples = new()
        {
            [19] = 9, [21] = 31, [32] = 3617, [37] = 16137,
            [24] = 119, [28] = 185, [33] = 3596, [40] = 24283,
            [20] = 53, [22] = 75, [30] = 2240, [34] = 7477, [39] = 24373, [41] = 34606,
            [23] = 97, [31] = 2866, [38] = 15989, [25] = 141, [27] = 163, [35] = 7503, [42] = 34650
        };
        bool Catalog(uint job, uint action, bool live, uint zone) =>
            samples.TryGetValue(job, out var id) && id == action && zone == 733;
        Assert(XaiverRoleLab.Jobs.Select(j => j.Row).ToHashSet().SetEquals(samples.Keys), "job registry");
        int tested = 0;
        foreach (var role in XaiverRoleLab.Jobs)
        foreach (var mode in new[] { "skillhint", "queueaction", "forceaction" })
        {
            uint job = role.Row;
            uint other = job == 19 ? 21u : 19u;
            var initial = XaiverTimelineDraft.NewPtl();
            initial.Root["Meta"]!["JobId"] = job;
            initial.Root["Meta"]!["TerritoryId"] = 733;
            var entry = initial.Root["Entries"]![0]!;
            var first = role.Role switch
            {
                "Tank" => 7531u, "Healer" or "Caster" => 7561u, _ => 7541u
            };
            var skill = XaiverTimelineDraft.NewSkillHint(job, first, "before");
            skill["Type"] = mode;
            entry["EntryGroup"]!["Actions"] = new JsonArray(skill);
            var original = initial.ToJson();
            var source = XaiverTimelineDraft.Open(original);
            var next = XaiverJobTimelineRows.Edit(source, 0, job, 733, samples[job], role.Code, 1.25, Catalog);
            Assert(source.ToJson() == original, "source mutated");
            Reject(() => XaiverJobTimelineRows.Edit(source, 0, other, 733, samples[other], "wrong job", 1, Catalog));
            Reject(() => XaiverJobTimelineRows.Edit(source, 0, job, 733, samples[other], "wrong skill", 1, Catalog));
            Reject(() => XaiverJobTimelineRows.Edit(source, 0, job, 734, samples[job], "zone", 1, Catalog));
            Reject(() => XaiverJobTimelineRows.Edit(source, 0, job, 733, samples[job], "outside", 60, Catalog));
            var path = Path.Combine(Path.GetTempPath(), $"xaiver-jobs-{Guid.NewGuid():N}.json");
            XaiverTimelineEditorData.WriteNewDraftFile(path, next.ToJson());
            XaiverTimelinePlan plan;
            try
            {
                var (text, _) = XaiverTimelineEditorData.ReadTimelineFile(path);
                plan = XaiverTimelinePlan.Parse(text);
                var row = XaiverJobTimelineRows.Read(XaiverTimelineDraft.Open(text), plan).Single();
                Assert(row.Job == job && row.Action == samples[job] && row.Value == 1.25, "readback");
            }
            finally { File.Delete(path); }
            var live = mode != "skillhint";
            var context = new XaiverTimelineContext(9, job, 733);
            var pb = new XaiverTimelinePlayback();
            string Display(bool retry = false) => XaiverTimelineOverview.State(pb, retry, false);
            Assert(Display() == "尚未載入", "empty");
            pb.Load(plan);
            Assert(Display() == "已載入，未啟用" && Display(true) == "等待重新預備", "inactive versus retry");
            if (!live)
            {
                Assert(pb.EnableAutoHints(context, false) && Display() == "自動跟隨，等待新戰鬥", "follow not running");
                pb.Stop();
            }
            Assert(!pb.IsArmed && !pb.IsAutoFollowEnabled && plan.HasLiveSkillNodes == live &&
                plan.CanAutoFollowHints == !live, "authorization changed");
            Assert(!pb.Arm(new(9, other, 733), false) && !pb.Arm(new(9, job, 734), false), "scope");
            Assert(pb.Arm(context, false), "arm inert");
            Assert(Display() == "已預備，等待進戰", "armed not running");
            pb.Observe(context, true, 1000);
            Assert(Display() == "本場計時中", "timer");
            pb.Observe(context, true, 2250);
            pb.Process();
            Assert(pb.NextLiveSkill() == null && pb.LatestCue?.ActionId == samples[job], "inert edit");
            pb.Load(plan);
            Assert(Display() == "已載入，未啟用", "reload");
            Assert(pb.Arm(context, false, useLiveSkills: true), "authorize");
            pb.Observe(context, true, 3000);
            pb.Observe(context, true, 4249);
            pb.Process();
            Assert(pb.NextLiveSkill() == null && pb.LatestCue == null, "early cue");
            pb.Observe(context, true, 4250);
            pb.Process();
            Assert(pb.LatestCue?.At == 1250 && pb.LatestCue?.ActionId == samples[job] &&
                (live ? pb.NextLiveSkill()?.ActionId == samples[job] : pb.NextLiveSkill() == null), "timed callback");
            Assert(pb.LatestCue?.SkillMode == (mode == "forceaction" ? XaiverTimelineSkillMode.Force :
                live ? XaiverTimelineSkillMode.Queue : XaiverTimelineSkillMode.Hint), "mode mismatch");
            tested++;
        }
        Assert(tested == 63, "expected 21 jobs times three modes");
        var legacy = XaiverTimelineDraft.Open("""
            {"Meta":{"JobId":19,"TerritoryId":733},"Root":{"Type":"serial","Children":[
              {"Type":"condition","Condition":{"Type":"CastStart","ActionId":9897,"NpcNameId":77}},
              {"Type":"delay","DelayMs":100},
              {"Type":"action","Action":{"Type":"skillhint","ActionId":7531}}
            ]}}
            """);
        var cast = XaiverJobTimelineRows.Edit(legacy, 0, 19, 733, 0, "", 9910, Catalog);
        var delay = XaiverJobTimelineRows.Edit(cast, 1, 19, 733, 0, "", 500, Catalog);
        var signal = XaiverJobTimelineRows.Edit(delay, 2, 19, 733, 9, "PLD", 0, Catalog);
        Assert(signal.Validate().WatchesCast(77, 9910, false) && !signal.Validate().WatchesCast(77, 9897, false)
            && XaiverJobTimelineRows.Read(signal, signal.Validate())[1].Value == 500, "legacy clock or NPC");
        var observed = XaiverTimelineDraft.Open("""
            {"Meta":{"TerritoryId":733},"xaiverRaidPreview":"ucob-observed-raid-v1","xaiverRaidBindings":[
              {"TriggerActionId":9964,"RequireObservedBoss":true,"Action":{"Type":"queueaction","JobId":19,"ActionId":7531}}
            ]}
            """);
        var changed = XaiverJobTimelineRows.Edit(observed, 0, 19, 733, 9, "PLD", 9964, Catalog);
        Assert(changed.Validate().RaidBindings.Single() is { RequireObservedBoss:true, TriggerAction:9964,
            Cue:{ Job:19, ActionId:9, LiveSkill:true } }, "binding gate lost");
        Reject(() => XaiverJobTimelineRows.Edit(observed, 0, 19, 733, 9, "PLD", 9897, Catalog));
        Console.WriteLine("21 jobs x 3 modes: 63 edit/save/import/playback checks; trigger and observed gate checks passed.");
    }
}
