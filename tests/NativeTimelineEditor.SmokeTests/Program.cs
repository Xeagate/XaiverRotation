using System.Text;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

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

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
