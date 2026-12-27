using XaiverRotation.Engine;
using Xaiver.Dalamud;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUcobAuthoredDefenseTests
{
    public static void Run()
    {
        const string relative = "examples/ucob-pld-st-garuda-conditional-v4.json";
        string? file = null;
        for (DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate)) { file = candidate; break; }
        }
        var json = File.ReadAllText(file ?? throw new Exception("Missing user-facing timeline fixture."));
        var plan = XaiverTimelinePlan.Parse(json);
        static void Check(bool ok, string note) { if (!ok) throw new Exception(note); }
        static void Reject(string json)
        {
            try { XaiverTimelinePlan.Parse(json); }
            catch (FormatException) { return; }
            throw new Exception("Invalid authored defense must be rejected.");
        }
        Check(plan.UcobPldStMitigationVersion == 4 && plan.UcobPldStDefenses.Count == 6 &&
            plan.UcobPldStMornOrdinals.SequenceEqual(new[] { 1 }), "Exact attachment does not load what it claims.");
        Reject(json.Replace("\"ActionId\": 17", "\"ActionId\": 30"));
        Reject(json.Replace("\"ActionId\": 17", "\"ActionId\": 7535"));
        Reject(json.Replace("\"xaiverUcobPldStMitigation\": 4", "\"xaiverUcobPldStMitigation\": 3"));
        var (original, _) = XaiverTimelineEditorData.ReadDraftFile(file);
        Check(XaiverUcobDefenseEditor.Handles(original), "Missing v4 workspace.");
        var before = original.ToJson();
        var edited = XaiverUcobDefenseEditor.Replace(original, 0, 2, 7531);
        Check(original.ToJson() == before && edited.Validate().UcobPldStDefenses[0] == new XaiverUcobDefenseAssignment(1,9897,2,7531),
            "Draft isolation / named skill change failed.");
        void InvalidEdit(int index, int ordinal, uint action)
        {
            try { XaiverUcobDefenseEditor.Replace(edited, index, ordinal, action); }
            catch (FormatException) { return; }
            throw new Exception("Invalid edit accepted.");
        }
        InvalidEdit(0, 3, 17);
        InvalidEdit(0, 1, 7535);
        InvalidEdit(0, 13, 17);
        InvalidEdit(6, 6, 3540);
        InvalidEdit(6, 1, 7531);
        var saved = XaiverUcobDefenseEditor.Replace(edited, 6, 2, 3540);
        var output = Path.Combine(Path.GetTempPath(), $"st-editor-{Guid.NewGuid():N}.json");
        XaiverTimelineEditorData.WriteNewDraftFile(output, saved.ToJson());
        XaiverTimelinePlan restored;
        try
        {
            var (text, _) = XaiverTimelineEditorData.ReadTimelineFile(output);
            restored = XaiverTimelinePlan.Parse(text);
            Check(restored.UcobPldStMornOrdinals.SequenceEqual(new[] { 2 }) &&
                restored.UcobPldStDefenses.Skip(1).SequenceEqual(plan.UcobPldStDefenses.Skip(1)) &&
                text.Contains("xaiverMitigationReference") && restored.RaidBindings.Count == 1,
                "Save/reload lost defensive assignments, notes or binding.");
        }
        finally { File.Delete(output); }
        var context = new XaiverTimelineContext(9, 19, 733);
        var pb = new XaiverTimelinePlayback();
        const long begin = 200000;
        const uint t = XaiverUcobRaidPreview.Twintania, n = XaiverUcobRaidPreview.Nael, b = XaiverUcobRaidPreview.Bahamut;
        void Frame(long time, uint oid, ulong instance, uint cast = 0, long onset = -1, ulong target = 0, bool targetable = true)
        {
            pb.Observe(context, true, begin + time);
            pb.ObserveUcobRaid([new(instance, oid, targetable, false, cast, onset, NativeCastTarget: target,
                NativeCastLength: cast == 0 ? 0 : 4000)], false, false);
        }
        void Samples(long from, long until, uint oid, ulong instance, uint cast = 0, long onset = -1, ulong target = 0)
        {
            for (long at = from; at < until; at += 100)
                Frame(at, oid, instance, cast, onset, target);
        }
        void Expect(uint action, long at, uint oid, ulong instance, uint cast)
        {
            var current = pb.NextLiveSkill() ?? throw new Exception("Authored verified defense was not queued.");
            Check(current.ActionId == action, "Wrong defense or attempted fallback after author assignment.");
            var sample = new XaiverUcobSheltronSample(oid, instance, cast, 9, begin + at, begin + at + 4000, true);
            Check(pb.CheckScopedSheltronSubmission(current, sample, 9, begin + at + 1800, 0, false) == XaiverSheltronPermit.Permit &&
                pb.CheckScopedSheltronSubmission(current, sample with { Target = 10 }, 9, begin + at + 1800, 0, false) == XaiverSheltronPermit.Reject,
                "Non-gauge mitigation must still only pass for a positively confirmed local cast.");
            pb.FinishLiveSkill(current, true, "fixture native acceptance");
        }
        pb.Load(plan);
        Frame(0, t, 11, 9897, 0, 9);
        Check(pb.NextLiveSkill() == null, "Loading is not authorization.");
        Check(pb.EnableUcobPldStAutoMitigation(context, false), "Explicit v4 lease rejected.");
        pb.Observe(context, false, begin - 40);
        Frame(0, t, 11);
        Samples(100, 500, t, 11);
        Frame(500, t, 11, 9897, 500, 9);
        Expect(17, 500, t, 11, 9897);
        Samples(600, 4500, t, 11, 9897, 500, 9);
        Samples(4500, 5000, t, 11);
        Frame(5000, t, 11, 9897, 5000, 10);
        Check(pb.NextLiveSkill() == null, "Other tank's second cast must count without spending a defense.");
        Samples(5100, 9000, t, 11, 9897, 5000, 10);
        Samples(9000, 9500, t, 11);
        Frame(9500, t, 11, 9897, 9500, 9);
        Expect(7531, 9500, t, 11, 9897);
        // Verify phase-specific mask, plus that a stalled frame cannot reclassify an ordinal.
        Frame(10000, n, 12);
        Frame(11500, n, 12, 9910, 11500, 9);
        Check(pb.NextLiveSkill() == null, "A stale source gap must fail closed for the rest of that phase.");
        Frame(12000, b, 13);
        Samples(12100, 12500, b, 13);
        Frame(12500, b, 13, 9941, 12500, 10);
        Samples(12600, 16500, b, 13, 9941, 12500, 10);
        Samples(16500, 17000, b, 13);
        // Quickmarch completes, then native same boss is untargetable before
        // the second Flatten. No scripted wall-clock correction is used.
        Samples(17000, 21000, b, 13, 9954, 17000);
        for(long t0=21000;t0<23000;t0+=100) Frame(t0,b,13,targetable:false);
        Samples(23000,23500,b,13);
        Frame(23500, b, 13, 9941, 23500, 9);
        Expect(7535, 23500, b, 13, 9941);
        pb.Stop("fixture end");
        pb.Load(restored);
        Check(!pb.IsAutoFollowEnabled && !pb.IsArmed && pb.NextLiveSkill() == null, "Applied edits must not inherit execution.");
        Check(pb.EnableUcobPldStAutoMitigation(context, false), "Edited plan needs explicit activation.");
        pb.Observe(context, false, begin - 40);
        Frame(0, t, 11);
        Samples(100, 500, t, 11);
        Samples(500, 4500, t, 11, 9897, 500, 10);
        Check(pb.NextLiveSkill() == null, "First strike targeted the co-tank.");
        Samples(4500, 5000, t, 11);
        Frame(5000, t, 11, 9897, 5000, 9);
        Expect(7531, 5000, t, 11, 9897);
    }
}
