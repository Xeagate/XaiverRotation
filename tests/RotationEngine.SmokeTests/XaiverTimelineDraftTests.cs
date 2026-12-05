using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineDraftTests
{
    internal static void Run()
    {
        var ruler = new XaiverTimelineRuler(600000, 100, [(1, 100), (2, 0), (3, 100), (4, 600000), (5, -1)]);
        if (ruler.RowCount != 6003 || ruler.At(0) != (0, null) || ruler.At(1) != (-1, 2) ||
            ruler.At(2) != (100, null) || ruler.At(3) != (-1, 1) || ruler.At(4) != (-1, 3) ||
            ruler.At(6002) != (599900, null) || XaiverTimelineRuler.ExactOffsetMs(.251) != 251 ||
            XaiverTimelineRuler.ExactOffsetMs(-.001) != -1)
            throw new Exception("Timeline ruler lost a duplicate offset, invalid row, or position on a long interval.");

        var imported = XaiverStaticTimelineImport.Parse("# comment\n12 \"減傷準備\"\n2.5 \"開場提示\" # note\n1 \"--sync--\"\n20 \"不轉換\" sync /pattern/ jump 0");
        if (imported.Imported != 2 || imported.Skipped != 2 ||
            imported.Draft.Validate().CueCount != 2 || imported.Draft.Validate().ExecutesOpener)
            throw new Exception("Static text import must keep only the two inert hints and skip sync/hidden rows.");
        Reject(() => XaiverStaticTimelineImport.Parse("9 \"不能匯入\" jump 0"), "沒有可匯入");

        var draft = XaiverTimelineDraft.NewPtl();
        var root = draft.Root;
        var anchors = (JsonArray)root["Anchors"]!;
        var entries = (JsonArray)root["Entries"]!;
        var first = (JsonObject)anchors[0]!;
        var anchorId = XaiverTimelineDraft.Text(first, "Guid");
        if (draft.Format != XaiverTimelineDraftFormat.Ptl || draft.Validate().Evaluate(0, []).Count != 1)
            throw new Exception("The native PTL starter must contain a playable in-combat hint.");

        var preserved = XaiverTimelineDraft.Open(draft.ToJson());
        ((JsonObject)preserved.Root["Meta"]!)["UnrecognizedVendorField"] = new JsonObject { ["key"] = "keep" };
        var edited = XaiverTimelineDraft.Open(preserved.ToJson());
        if (edited.Root["Meta"]?["UnrecognizedVendorField"]?["key"]?.GetValue<string>() != "keep")
            throw new Exception("The draft round trip discarded an unknown metadata field.");
        Reject(() => XaiverTimelineDraft.Open("{\"Anchors\":[],\"anchors\":[]}"), "重複");
        Reject(() => XaiverTimelineDraft.Open("[]"), "物件");

        var node = XaiverTimelineDraft.NewNode("serial");
        var children = (JsonArray)node["Children"]!;
        children.Add(XaiverTimelineDraft.NewNode("condition"));
        var delay = XaiverTimelineDraft.NewNode("delay");
        delay["DelayMs"] = 250;
        children.Add(delay);
        children.Add(XaiverTimelineDraft.NewNode("action"));
        draft.AddEntry(anchorId, "第一組", node);
        draft.AddEntry(anchorId, "第二組", node);
        var a = (JsonObject)entries[1]!["EntryGroup"]!;
        var b = (JsonObject)entries[2]!["EntryGroup"]!;
        if (XaiverTimelineDraft.Text(a, "Id") == XaiverTimelineDraft.Text(b, "Id") ||
            XaiverTimelineDraft.Text((JsonObject)a["Children"]![1]!, "Id") ==
            XaiverTimelineDraft.Text((JsonObject)b["Children"]![1]!, "Id"))
            throw new Exception("Cloned behavior groups must receive new node IDs recursively.");
        if (draft.Validate().Evaluate(249, []).Count != 1 || draft.Validate().Evaluate(250, []).Count != 3)
            throw new Exception("The native editor's group order and delay do not replay in the runtime.");

        var entry = (JsonObject)entries[1]!;
        entry["Offset"] = 60;
        Reject(() => draft.Validate(), "偏移");
        entry["Offset"] = 0;
        var middle = XaiverTimelineDraft.NewAnchor("機制", 15, "CastStart");
        var sync = (JsonObject)middle["Sync"]!;
        sync["ActionId"] = "12345|12346";
        sync["NpcNameId"] = 1001;
        sync["WindowBefore"] = 2;
        sync["WindowAfter"] = 3;
        anchors.Insert(1, middle);
        draft.AddEntry(XaiverTimelineDraft.Text(middle, "Guid"), "讀條提示");
        var synced = XaiverTimelineDraft.Open(draft.ToJson()).Validate();
        if (synced.Evaluate(16_000, [new(12345, 16_000, 5, 999)]).Count != 3 ||
            synced.Evaluate(16_000, [new(12345, 16_000, 5, 1001)]).Count != 4)
            throw new Exception("An edited CastStart anchor must preserve the numeric NPC source condition.");
        sync.Remove("ActionId");
        Reject(() => draft.Validate(), "CastStart");

        CheckDraftIntegrity();

        var opener = XaiverTimelineDraft.NewOpener();
        if (opener.Format != XaiverTimelineDraftFormat.Opener || opener.Validate().ExecutesOpener)
            throw new Exception("A new native opener draft must default to hints only.");
        ((JsonObject)opener.Root["Meta"]!)["JobId"] = 31;
        opener.Root["executeOpener"] = true;
        ((JsonArray)opener.Root["countdown"]!).Add(new JsonObject
        {
            ["name"] = "爆發藥", ["secondsRemaining"] = 2, ["itemId"] = 101, ["hq"] = true
        });
        var weaves = new JsonArray(new JsonObject { ["name"] = "第一插", ["offsetSeconds"] = .65, ["actionId"] = 2878 },
            new JsonObject { ["name"] = "第二插", ["offsetSeconds"] = 1.5, ["actionId"] = 2874 });
        var slot = new JsonObject { ["gcd"] = "空氣錨", ["gcdSeconds"] = 2.5, ["actionId"] = 16500, ["weaves"] = weaves };
        ((JsonArray)opener.Root["opener"]!).Add(slot);
        if (XaiverTimelineDraft.Open(opener.ToJson()).Validate().OpenerActions.Count != 4)
            throw new Exception("Countdown items and two oGCDs must survive native opener editing.");
        slot["gcdSeconds"] = 1.5;
        Reject(() => opener.Validate(), "最多 1 筆");
        Console.WriteLine("PASS: native timeline drafts, PTL groups/windows, format checks, opener fixtures and round-trip.");
    }

    private static void CheckDraftIntegrity()
    {
        if (XaiverTimelineRuler.SpanMs(.0004, .0006) != 1 ||
            XaiverTimelineRuler.SpanMs(.0006, .0014) != -1)
            throw new Exception("Ruler must compute intervals from the same rounded anchors as playback.");

        var draft = XaiverTimelineDraft.NewPtl();
        var anchors = (JsonArray)draft.Root["Anchors"]!;
        var entries = (JsonArray)draft.Root["Entries"]!;
        var end = (JsonObject)anchors[1]!;
        end["Time"] = .001;
        Reject(() => draft.InsertFunctionalAnchor("invalid duplicate"), "沒有可插入");
        if (anchors.Count != 2) throw new Exception("Failed insertion must not alter the draft.");
        end["Time"] = .003;
        var between = draft.InsertFunctionalAnchor("valid interior");
        if (!ReferenceEquals(anchors[1], between) || XaiverTimelineDraft.Seconds(between, "Time") != .001)
            throw new Exception("An inserted functional anchor must be strictly inside the interval.");

        var firstEntry = (JsonObject)entries[0]!;
        firstEntry["Offset"] = -.0001;
        Reject(() => draft.Validate(), "偏移");
        firstEntry["Offset"] = 0;

        var node = (JsonObject)firstEntry["EntryGroup"]!;
        draft.AddEntry(XaiverTimelineDraft.Text((JsonObject)anchors[0]!, "Guid"), "仍可播放");
        node["IsEnabled"] = false;
        if (draft.Validate().Evaluate(0, []).Count != 1)
            throw new Exception("Legacy inactive node must not execute a cue.");
        XaiverTimelineDraft.SetEnabled(node, true);
        if (!XaiverTimelineDraft.Flag(node, "IsEnabled") || draft.Validate().Evaluate(0, []).Count != 2)
            throw new Exception("Re-enabling a legacy node must update both enabled keys.");

        between["Sync"] = new JsonObject { ["Type"] = "CastStart" };
        between["IsEnabled"] = false;
        var disabled = draft.Validate();
        if (disabled.Evaluate(0, []).Count != 2)
            throw new Exception("A disabled anchor must not require an active cast rule.");
        XaiverTimelineDraft.SetEnabled(between, true);
        Reject(() => draft.Validate(), "CastStart");

        var parent = XaiverTimelineDraft.NewNode("serial");
        var child = XaiverTimelineDraft.NewNode("action");
        var children = (JsonArray)parent["Children"]!;
        children.Add(child);
        if (!XaiverTimelineDraft.ContainsNode(parent, child)) throw new Exception("Existing child not found.");
        children.Remove(child);
        if (XaiverTimelineDraft.ContainsNode(parent, child))
            throw new Exception("A removed node must no longer be editable from its old group.");

        var imported = XaiverStaticTimelineImport.Parse("1.0005 \"半毫秒\"\n1 \"--SYNC--\"");
        if (imported.Imported != 1 || imported.Skipped != 1 ||
            XaiverTimelineDraft.Seconds((JsonObject)imported.Draft.Root["Entries"]![0]!, "Offset") != 1.001)
            throw new Exception("Static text imports must use Xaiver's time precision and skip case variants of sync markers.");
    }

    private static void Reject(Action action, string keyword)
    {
        try { action(); }
        catch (FormatException ex) when (ex.Message.Contains(keyword, StringComparison.Ordinal)) { return; }
        throw new Exception($"The editor should reject invalid configuration: {keyword}.");
    }
}
