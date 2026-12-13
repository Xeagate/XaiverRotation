using System.Text;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

if (OperatingSystem.IsWindows())
{
    var target = $"XaiverRotation/FFLogs/Test/{Guid.NewGuid():N}";
    try
    {
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) is not null) throw new Exception("unexpected credential");
        Xaiver.Dalamud.XaiverFfLogsCredentialStore.Write("test-id", "mock-secret", target);
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) != ("test-id", "mock-secret"))
            throw new Exception("credential round trip failed");
        Xaiver.Dalamud.XaiverFfLogsCredentialStore.Write("new-id", "new-secret", target);
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) != ("new-id", "new-secret"))
            throw new Exception("credential update failed");
    }
    finally { Xaiver.Dalamud.XaiverFfLogsCredentialStore.Forget(target); }
    if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) is not null) throw new Exception("credential cleanup failed");
    Console.WriteLine("PASS: Windows generic credential round trip, update, isolated removal.");
}

var ffLogsJson = """
{"data":{"reportData":{"report":{
  "fights":[{"id":1,"name":"測試一","startTime":10000,"endTime":15000.0},{"id":2,"startTime":15000,"endTime":20000}],
  "masterData":{"actors":[{"id":7,"name":"甲"},{"id":8,"name":"乙"}],"abilities":[{"gameID":16500,"name":"原技能"}]},
  "events":{"nextPageTimestamp":null,"data":[
    {"type":"cast","timestamp":11235,"sourceID":7,"abilityGameID":16500},
    {"type":"begincast","timestamp":10100,"sourceID":7,"abilityGameID":16500},
    {"type":"cast","timestamp":10000,"sourceID":7,"abilityGameID":16498},
    {"type":"cast","timestamp":10100,"sourceID":8,"abilityGameID":36979},
    {"type":"cast","timestamp":10900,"sourceID":7,"abilityGameID":36979,"isFake":true},
    {"type":"cast","timestamp":15000,"sourceID":7,"abilityGameID":36979},
    {"type":"damage","timestamp":10150,"sourceID":7,"abilityGameID":16500}
  ]}
}}}}
""";
var ffLogs = XaiverFfLogsTimelineImport.Read(ffLogsJson);
if (ffLogs.Fights.Count != 2 || ffLogs.Skipped != 3 ||
    !XaiverFfLogsTimelineImport.ActorsFor(ffLogs, ffLogs.Fights[0]).Select(x => x.Id).SequenceEqual([7, 8]))
    throw new InvalidOperationException("FF Logs choice must filter completed casts to valid sources.");
var ffPreview = XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 1, 7);
if (!ffPreview.Rows.Select(x => x.OffsetMs).SequenceEqual([0L, 1235L]) ||
    !ffPreview.Rows.Select(x => x.ActionId).SequenceEqual([16498u, 16500u]) ||
    ffPreview.Rows[1].Name != "原技能" || ffPreview.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("Report offsets must subtract the selected fight start, never arm the draft, and omit other sources.");
var ffEntry = (JsonObject)((JsonArray)ffPreview.Draft.Root["Entries"]!)[1]!;
var ffAction = (JsonObject)((JsonArray)ffEntry["EntryGroup"]!["Actions"]!)[0]!;
ffAction["ActionId"] = 36979;
ffEntry["Offset"] = 1.5;
var ffEdited = XaiverTimelineDraft.Open(ffPreview.Draft.ToJson()).Validate();
if (!ffEdited.Evaluate(1500, []).Any(x => x.ActionId == 36979 && x.At == 1500) || ffEdited.ExecutesOpener)
    throw new InvalidOperationException("FF Logs cues must use the same editable PTL schema, without executing.");
if (XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 2, 7).Rows.Single().OffsetMs != 0)
    throw new InvalidOperationException("An event at the second fight start belongs to the second fight.");
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read(ffLogsJson.Replace("nextPageTimestamp\":null", "nextPageTimestamp\":12000")));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read(ffLogsJson.Replace("\"nextPageTimestamp\":null,", "")));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 2, 8));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read("https://www.fflogs.com/reports/example"));
var calibrated = XaiverFfLogsTimelineImport.Read("""
{"fights":[{"id":9,"startTime":100000,"endTime":120000}],"events":[
 {"type":"begincast","sourceID":3,"abilityGameID":9901,"timestamp":103125,"xaiverEnemy":true},
 {"type":"begincast","sourceID":3,"abilityGameID":9950,"timestamp":103125,"xaiverEnemy":true},
 {"type":"cast","sourceID":3,"abilityGameID":9901,"timestamp":106500,"xaiverEnemy":true},
 {"type":"begincast","sourceID":7,"abilityGameID":42,"timestamp":102000},
 {"type":"begincast","sourceID":3,"abilityGameID":9950,"timestamp":119000,"xaiverEnemy":true,"isFake":true},
 {"type":"cast","sourceID":7,"abilityGameID":7535,"timestamp":103125},
 {"type":"cast","sourceID":7,"abilityGameID":7535,"timestamp":103626},
 {"type":"cast","sourceID":7,"abilityGameID":42,"timestamp":104203}
]}
""");
var focused = XaiverFfLogsTimelineImport.CreatePreview(calibrated, 9, 7, new HashSet<uint> { 7535 });
var calibratedAnchors = focused.Draft.Root["Anchors"]!.AsArray();
var calibratedRows = focused.Draft.Root["Entries"]!.AsArray();
if (focused.AnchorCount != 1 || calibratedAnchors.Count != 3 ||
    calibratedAnchors[1]!["Time"]!.GetValue<double>() != 3.125 ||
    calibratedAnchors[1]!["Sync"]!["Type"]!.GetValue<string>() != "None" ||
    focused.Rows.Count != 2 || focused.Rows[1].OffsetMs != 3626 ||
    calibratedRows[0]!["StartAnchorGuid"]!.GetValue<string>() != calibratedAnchors[1]!["Guid"]!.GetValue<string>() ||
    calibratedRows[0]!["Offset"]!.GetValue<double>() != 0 ||
    calibratedRows[1]!["Offset"]!.GetValue<double>() != .501 ||
    focused.Draft.Validate().CueCount != 2 || focused.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("FF Logs must preserve absolute mechanics and interval offsets as advisory drafts.");
var ffLegacy = XaiverFfLogsTimelineImport.Read("""
{"fights":[{"id":1,"startTime":140,"endTime":3000}],"friendlies":[{"id":2,"name":"乙"}],
"events":[{"type":"cast","timestamp":1040,"sourceID":2,"ability":{"guid":251,"name":"技能"}}]}
""");
var ffLegacyRow = XaiverFfLogsTimelineImport.CreatePreview(ffLegacy, 1, 2).Rows.Single();
if (ffLegacyRow is not { OffsetMs: 900, ActionId: 251, Name: "技能" })
    throw new InvalidOperationException("FF Logs flat event envelopes preserve exact v1 cast keys.");
var prLog = XaiverFfLogsTimelineImport.Read("""
{"$type":"LogsTimeline","version":1,"name":"NIN 對照","lengthMs":125000,"offsetMs":-3000,
 "events":[{"timeMs":900,"skillId":9000,"text":"敵人讀條"}],
 "gcds":[{"timeMs":0,"skill":"雙刃旋","skillId":2240},{"timeMs":1500,"skill":"無 ID"}],
 "columns":[{"id":"burst","kind":"ability","name":"夢幻三段","skillId":3566},
            {"id":"other","kind":"gcd","name":"不在能力列","skillId":2222}],
 "skillUses":{"burst":[{"timeMs":781},{"timeMs":781},{"timeMs":125000}],"other":[{"timeMs":500}]}}
""");
var prRows = XaiverFfLogsTimelineImport.CreatePreview(prLog, 1, 1);
if (!prRows.Rows.Select(x => x.OffsetMs).SequenceEqual([0L, 781L]) ||
    !prRows.Rows.Select(x => x.ActionId).SequenceEqual([2240u, 3566u]) || !prLog.IsMappedExport ||
    prRows.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("PureTimeline reference export uses existing relative timestamps, no enemy casts, and an advisory draft.");
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read("""{"$type":"LogsTimeline","version":2}"""));
Console.WriteLine("PASS: FF Logs fight/source selection, millisecond cast offsets and editable non-executing hints.");

var dir = Directory.CreateTempSubdirectory("xaiver-native-editor-");
try
{
    var path = Path.Combine(dir.FullName, "draft.json");
    var large = "{\"title\":\"" + new string('繁', 350_000) + "\"}";
    if (EncodeDraft(large).Length <= XaiverTimelinePlan.MaxJsonChars)
        throw new InvalidOperationException("The Traditional-Chinese draft must exceed the old byte limit.");
    WriteNewDraftFile(path, large);
    var (opened, origin) = ReadDraftFile(path);
    if (XaiverTimelineDraft.Text(opened.Root, "title") != new string('繁', 350_000) || origin.FullPath != path)
        throw new InvalidOperationException("A large Unicode draft should reopen with original file provenance.");
    Throws<FormatException>(() => WriteNewDraftFile(path, "{}"));
    if (File.ReadAllText(path) != large)
        throw new InvalidOperationException("An existing draft may never be overwritten.");
    Throws<EncoderFallbackException>(() => WriteNewDraftFile(Path.Combine(dir.FullName, "invalid.json"), "\ud800"));
    if (dir.GetFiles().Length != 1)
        throw new InvalidOperationException("A failed write must not leave a partial output or temporary file.");
    File.WriteAllBytes(path, [0xff, 0xfe, 0x20]);
    Throws<DecoderFallbackException>(() => ReadDraftFile(path));
    File.WriteAllText(path, "{\"title\":\"" + new string('繁', XaiverTimelinePlan.MaxJsonChars) + "\"}");
    Throws<FormatException>(() => ReadDraftFile(path));
}
finally { dir.Delete(recursive: true); }

if (!TryRowId(uint.MaxValue, out var max) || max != uint.MaxValue || !TryRowId(0, out _) ||
    new[] { -1d, 42.5, (double)uint.MaxValue + 1, double.NaN, double.PositiveInfinity }.Any(n => TryRowId(n, out _)))
    throw new InvalidOperationException("Numeric editor IDs must match the UInt32 runtime range.");

var drafts = XaiverTimelineDraft.Open("""
    {"conditions":{"Condition":{"Type":"CastStart","ActionId":601},"Conditions":null},
     "multiple":{"Condition":{"Type":"InCombat"},"Conditions":[{"Type":"CastStart"},{"Type":"Weather"}]},
     "actions":{"Action":{"Type":"ShowHint","Params":{"text":"原本內容"}}},
     "precedence":{"Action":{"Type":"ShowHint"},"Actions":[]}}
    """).Root;
if (SingleCondition((JsonObject)drafts["conditions"]!)?["ActionId"]?.GetValue<int>() != 601 ||
    SingleCondition((JsonObject)drafts["multiple"]!) is not null ||
    SingleAction((JsonObject)drafts["precedence"]!) is not null)
    throw new InvalidOperationException("The editor must honor both singular legacy forms and array precedence.");
var hint = SingleAction((JsonObject)drafts["actions"]!)!;
var (owner, key) = ResolveHintText(hint);
if (XaiverTimelineDraft.Text(owner, key) != "原本內容")
    throw new InvalidOperationException("The editor should read the same nested hint text as the runtime.");
owner[key] = "修改內容";
var tree = new JsonObject { ["Root"] = new JsonObject { ["Type"] = "action", ["Action"] = hint.DeepClone() } };
if (XaiverTimelinePlan.Parse(tree.ToJsonString()).Evaluate(0, []).Single().Label != "修改內容")
    throw new InvalidOperationException("Editing nested text should change the rendered runtime cue.");

var doc = XaiverTimelineDraft.NewPtl();
var anchors = (JsonArray)doc.Root["Anchors"]!;
var first = (JsonObject)anchors[0]!;
var end = (JsonObject)anchors[^1]!;
var note = XaiverTimelineDraft.NewAnchor("備註", 0, "None");
note["IsCommentAnchor"] = true;
anchors.Insert(1, note);
var missingEndFlag = XaiverTimelineDraft.NewAnchor("末尾", 80, "None");
anchors.Add(missingEndFlag);
if (!CanBindEntry(anchors, first) || CanBindEntry(anchors, end) || CanBindEntry(anchors, note) ||
    CanBindEntry(anchors, missingEndFlag))
    throw new InvalidOperationException("Only playable anchors with a real following interval may accept entries.");

static string Group(int depth) => "{\"Type\":\"action\",\"extra\":" + new string('[', depth - 1) + "0" + new string(']', depth - 1) + "}";
var group = ReadClipboardGroup(Group(45));
doc.AddEntry(XaiverTimelineDraft.Text(first, "Guid"), group: group);
XaiverTimelineDraft.Open(doc.ToJson());
Throws<FormatException>(() => ReadClipboardGroup(Group(46)));
Throws<FormatException>(() => ReadClipboardGroup("""{"Name":"不是行為組"}"""));

Console.WriteLine("PASS: native timeline editor Unicode I/O, no clobber/partial writes, unsigned IDs, legacy nodes and hints, playable anchors and paste-depth bounds.");

// Exercise the same example generator, parser and job scoping used by the editor button.
(uint Job, uint Starter)[] jobExamples = [
    (19, 9), (20, 53), (21, 31), (22, 75), (23, 97), (24, 119), (25, 141),
    (27, 163), (28, 17869), (30, 2240), (31, 2866), (32, 3617), (33, 3596), (34, 7477),
    (35, 7503), (37, 16137), (38, 15989), (39, 24373), (40, 24283), (41, 34606), (42, 34650)
];
if (!jobExamples.Select(x => x.Job).Order().SequenceEqual(XaiverRoleLab.Jobs.Select(x => x.Row).Order()))
    throw new InvalidOperationException("Editor example coverage must match the job selector.");
foreach (var (job, starter) in jobExamples)
{
    var textExample = JobOpenerExample(job, XaiverPveActionIdentity.Key);
    var parsed = XaiverPrOpenerText.Parse(textExample, 2.5);
    ScopeOpenerExample(parsed.Draft, job);
    var reopened = XaiverTimelineDraft.Open(parsed.Draft.ToJson());
    if (reopened.Root["Meta"]!["JobId"]!.GetValue<uint>() != job || reopened.Root["executeOpener"]!.GetValue<bool>() ||
        !textExample.Contains("倒數爆發藥") || !textExample.Contains("偏移 1 秒") || !textExample.Contains("自身減傷"))
        throw new InvalidOperationException($"Invalid scope, execution or notes for job {job}");
    var sequence = new List<uint>();
    foreach (var action in reopened.Root["opener"]!.AsArray())
    {
        sequence.Add(action!["actionId"]!.GetValue<uint>());
        foreach (var weave in action["weaves"]!.AsArray())
            sequence.Add(weave!["actionId"]!.GetValue<uint>());
    }
    uint[] expected = job switch
    {
        31 => [16500, 16498, 25788, 36981],
        34 => [7481, 16482, 7482, 7480, 36966, 16481, 36968, 7499, 7481, 36964, 7489, 25781,
            16487, 25782, 7481, 7490, 7482, 7492, 36963, 7480, 36966, 36968],
        _ => [starter]
    };
    if (!sequence.SequenceEqual(expected) || parsed.CountdownCount != 0)
        throw new InvalidOperationException($"Wrong job action, order or active comment for {job}.");
}
var localized = JobOpenerExample(28, XaiverPveActionIdentity.Key, _ => "同名換行\nnew PAction(163, ActionType.Gcd, ActionTargetType.Target),");
if (XaiverPrOpenerText.Parse(localized, 2.5).GcdCount != 1)
    throw new InvalidOperationException("A display label cannot introduce instructions into the example.");
Throws<FormatException>(() => JobOpenerExample(999, XaiverPveActionIdentity.Key));
Throws<FormatException>(() => JobOpenerExample(31, id => id == 36981 ? null : XaiverPveActionIdentity.Key(id)));
if (XaiverUltimateTimelines.Encounters.Select(e => e.Territory).Distinct().Count() != 7)
    throw new InvalidOperationException("Expected seven distinct Ultimate selector entries.");
Console.WriteLine("PASS: 21 scoped PvE text examples: MCH tools, SAM after Meikyo, 19 dynamic-job starters, inert notes and seven Ultimate choices.");

foreach (var light in new[] { true, false })
foreach (var r in new[] { 0, 32, 96, 128, 192, 255 })
foreach (var g in new[] { 0, 32, 96, 128, 192, 255 })
foreach (var b in new[] { 0, 32, 96, 128, 192, 255 })
{
    static double Linear8(float x)
    {
        var c = Math.Round(x * 255) / 255;
        return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }
    var tab = TabSurface(new System.Numerics.Vector4(r / 255f, g / 255f, b / 255f, .2f), light);
    var luma = .2126 * Linear8(tab.X) + .7152 * Linear8(tab.Y) + .0722 * Linear8(tab.Z);
    var ratio = light ? (luma + .05) / .05 : 1.05 / (luma + .05);
    if (tab.W != 1 || ratio < 4.5) throw new InvalidOperationException($"Low tab contrast {ratio}.");
}
Console.WriteLine("PASS: 432 light and dark tab surfaces meet 4.5:1 after colour quantization.");

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
