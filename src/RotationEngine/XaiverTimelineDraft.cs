using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace XaiverRotation.Engine;

public enum XaiverTimelineDraftFormat { Ptl, Opener, Legacy }

/// <summary>A data-only document; editing never arms or executes a timeline.</summary>
public sealed class XaiverTimelineDraft
{
    private static readonly JsonNodeOptions Keys = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    public JsonObject Root { get; }
    public bool IsFullUltimateReference => Text(Root["xaiverUltimateSource"] as JsonObject, "kind") ==
        XaiverUltimateTimelines.FullReferenceKind;
    public bool IsHighEndReference => IsFullUltimateReference && Text(Root["xaiverUltimateSource"] as JsonObject,"library")==XaiverHighEndTimelines.Library;
    /// <summary>Only a built-in source with an explicitly enabled typed row can
    /// request the existing Apply button without a separate import/save roundtrip.
    /// The actual parser validates all source provenance before any application.</summary>
    public bool HasEnabledBuiltInPartyMitigation => IsFullUltimateReference &&
        Root["Meta"] is JsonObject meta && uint.TryParse(Text(meta,"TerritoryId"),out var territory) &&
        XaiverUltimateTimelines.BuiltInPartyCueLines(territory).Count!=0 &&
        Root["Entries"] is JsonArray entries && entries.OfType<JsonObject>().Any(entry=>
            entry["EntryGroup"] is JsonObject group && group["Actions"] is JsonArray actions &&
            actions.OfType<JsonObject>().Any(action=>Text(action,"Type").Equals("partyMitigationByJob",StringComparison.OrdinalIgnoreCase)&&Flag(action,"Enabled")));
    public bool CanApplyWithoutSave(bool hasFileOrigin,bool dirty) =>
        !IsFullUltimateReference || HasEnabledBuiltInPartyMitigation || hasFileOrigin&&!dirty;
    public int EntryLimit => IsFullUltimateReference ? 440 :
        Text(Root["xaiverFfLogsSource"] as JsonObject, "kind") == XaiverFfLogsTimelineImport.DraftSourceKind
            ? Math.Max(300, (Root["Entries"] as JsonArray)?.Count + 1 ?? 300) : 300;
    public XaiverTimelineDraftFormat Format => Root["Anchors"] is JsonArray && Root["Entries"] is JsonArray
        ? XaiverTimelineDraftFormat.Ptl : Text(Root, "schemaVersion") == "1"
            ? XaiverTimelineDraftFormat.Opener : XaiverTimelineDraftFormat.Legacy;

    private XaiverTimelineDraft(JsonObject root) => Root = root;

    public static XaiverTimelineDraft Open(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > XaiverTimelinePlan.MaxJsonChars)
            throw new FormatException("草稿必須是有效的 JSON，且不超過 100 萬字元。");
        try
        {
            if (JsonNode.Parse(text.TrimStart('\uFEFF'), Keys, new JsonDocumentOptions { MaxDepth = 48 }) is not JsonObject root)
                throw new FormatException("草稿的根節點必須是 JSON 物件。");
            // Materialize all objects now; a repeated property must not throw during an ImGui frame.
            CheckKeys(root);
            return new(root);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new FormatException("JSON 格式不正確、有重複欄位，或節點巢狀太深。", ex);
        }
    }

    private static void CheckKeys(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            foreach (var (_, child) in obj)
                if (child is not null) CheckKeys(child);
        }
        else if (node is JsonArray arr)
            foreach (var child in arr)
                if (child is not null) CheckKeys(child);
    }

    /// <summary>Resolve actual fight timestamps without moving or duplicating saved entries.</summary>
    public static IReadOnlyList<(int Index, double Time)> AbsoluteEntries(JsonArray anchors, JsonArray entries)
    {
        var rows = new List<(int Index, double Time)>();
        var times = anchors.OfType<JsonObject>()
            .Where(a => double.IsFinite(Seconds(a, "Time")))
            .GroupBy(a => Text(a, "Guid"), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => Seconds(g.First(), "Time"), StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < entries.Count; index++)
            if (entries[index] is JsonObject entry && times.TryGetValue(Text(entry, "StartAnchorGuid"), out var at) &&
                double.IsFinite(Seconds(entry, "Offset")))
                rows.Add((index, at + Seconds(entry, "Offset")));
        return rows;
    }

    /// <summary>Explicit editor action choice. Inert until the row is
    /// separately enabled and the player grants live consent for a pull.</summary>
    public static void ConfigurePartyMitigation(JsonObject action, int ordinal = 1, uint territory = 733)
    {
        if (XaiverPartyRaidwideSpec.For(territory) is not { } spec || ordinal < 1 || ordinal > spec.MaxOrdinal) throw new ArgumentOutOfRangeException(nameof(ordinal));
        action.Clear();
        action["Type"] = "partyMitigationByJob";
        action["Enabled"] = false;
        action["Policy"] = "ExistingJobMitigation";
        action["Event"] = new JsonObject {
            ["Version"]=1, ["TerritoryId"]=territory, ["Phase"]=spec.Phase, ["BossBaseId"]=spec.BossOid,
            ["ActionId"]=spec.Action, ["Ordinal"]=ordinal, ["Recipient"]="Party", ["ExpectedCastMs"]=spec.CastMs
        };
    }

    public static XaiverTimelineDraft NewPtl()
    {
        var first = NewAnchor("進入戰鬥", 0, "InCombat");
        var last = NewAnchor("結束", 60, "None");
        last["IsEndAnchor"] = true;
        var doc = new XaiverTimelineDraft(new JsonObject
        {
            ["Version"] = 1,
            ["Meta"] = new JsonObject { ["Name"] = "Xaiver 錨點時間軸", ["JobId"] = 0, ["TerritoryId"] = 0 },
            ["Anchors"] = new JsonArray(first, last),
            ["Entries"] = new JsonArray()
        });
        doc.AddEntry(Text(first, "Guid"), "開場提醒");
        return doc;
    }

    /// <summary>Report enemy skill ID is advisory until the user provides an actual NPC identity.</summary>
    public static uint[] ReportMechanicIds(JsonObject anchor) =>
        (anchor["xaiverFfLogsMechanicActionIds"] as JsonArray ?? [])
        .OfType<JsonValue>().Select(x=>x.TryGetValue<uint>(out var id)?id:0).Where(id=>id!=0).Distinct().ToArray();
    public static void PrepareReportCastAnchor(JsonObject anchor, uint selected)
    {
        if (!ReportMechanicIds(anchor).Contains(selected) || selected==0)
            throw new FormatException("此錨點沒有已匯入的敵方讀條技能 ID。");
        if (anchor["Sync"] is JsonObject current &&
            !string.IsNullOrWhiteSpace(Text(current,"Type")) && !Text(current,"Type").Equals("None",StringComparison.OrdinalIgnoreCase))
            throw new FormatException("已設定同步規則，請保留原設定或手動編輯。");
        // No automatic switch to a guessed timing scope. A new draft must be
        // validated, the user picks NPC NameId and the strict mode independently.
        anchor["Sync"]=new JsonObject{["Type"]="CastStart",["ActionId"]=selected,["WindowBefore"]=0,["WindowAfter"]=0,["xaiverFfLogsPrepared"]=true};
    }

    /// <summary>Copy the existing PTL boss anchor layout without granting the
    /// original job's execution authority to a different job. The source is unchanged.</summary>
    public XaiverTimelineDraft SharedAnchorDraft()
    {
        if (IsHighEndReference || Format != XaiverTimelineDraftFormat.Ptl || Root["Anchors"] is not JsonArray anchors)
            throw new FormatException("只有既有錨點／行為組格式可以複製共用王讀條。專用減傷檔保留原職業限制。");
        var territory = Root["Meta"] is JsonObject meta ? Text(meta, "TerritoryId") : "0";
        uint.TryParse(territory, out var area);
        var first = anchors.OfType<JsonObject>().FirstOrDefault(a => !Flag(a, "IsTechnicalAnchor") &&
            !Flag(a, "IsCommentAnchor") && !Flag(a, "IsEndAnchor"));
        if (first is null) throw new FormatException("沒有可共用的功能錨點。");
        var result = new XaiverTimelineDraft(new JsonObject
        {
            ["Version"] = 1,
            ["Meta"] = new JsonObject
            { ["Name"] = "共用王讀條錨點｜待配置職業技能", ["JobId"] = 0, ["TerritoryId"] = area },
            ["Anchors"] = anchors.DeepClone(),
            ["Entries"] = new JsonArray()
        });
        var hint = NewNode("action");
        ((JsonObject)((JsonArray)hint["Actions"]!)[0]!)["Message"] =
            "共用王讀條錨點已保留；請依目前職業配置技能。";
        result.AddEntry(Text(first, "Guid"), "共用錨點說明", hint);
        result.Validate();
        return result;
    }

    public static XaiverTimelineDraft NewOpener() => new(new JsonObject
    {
        ["schemaVersion"] = 1,
        ["title"] = "Xaiver 起手時間軸",
        ["durationSeconds"] = 45,
        ["Meta"] = new JsonObject { ["JobId"] = 0, ["TerritoryId"] = 0 },
        ["executeOpener"] = false,
        ["countdown"] = new JsonArray(),
        ["opener"] = new JsonArray(),
        ["events"] = new JsonArray(new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["name"] = "進入戰鬥",
            ["category"] = "manual", ["startSeconds"] = 0, ["durationSeconds"] = 1
        })
    });

    public static JsonObject NewAnchor(string name, double seconds, string sync) => new()
    {
        ["Guid"] = Guid.NewGuid().ToString(), ["Name"] = name, ["Time"] = seconds,
        ["Enabled"] = true, ["Sync"] = new JsonObject { ["Type"] = sync }
    };

    /// <summary>Adds a unique playable anchor in the largest existing interval.</summary>
    public JsonObject InsertFunctionalAnchor(string name)
    {
        if (Root["Anchors"] is not JsonArray anchors || anchors.Count >= 300)
            throw new FormatException("錨點最多 300 筆。");
        var playable = anchors.OfType<JsonObject>()
            .Where(a => !Flag(a, "IsTechnicalAnchor") && !Flag(a, "IsCommentAnchor"))
            .Select(a => (Anchor: a, Time: XaiverTimelineRuler.ExactOffsetMs(Seconds(a, "Time")))).ToArray();
        var bestGap = 1;
        var before = -1;
        var previous = -1;
        var at = 0;
        for (var i = 1; i < playable.Length; i++)
        {
            var lo = playable[i - 1].Time;
            var hi = playable[i].Time;
            if (lo < 0 || hi <= lo)
                throw new FormatException("請先修正功能錨點的時間順序。");
            if (hi - lo <= bestGap) continue;
            bestGap = hi - lo;
            at = lo + bestGap / 2;
            previous = anchors.IndexOf(playable[i - 1].Anchor);
            before = anchors.IndexOf(playable[i].Anchor);
        }
        if (before < 0)
            throw new FormatException("沒有可插入錨點的時間間隔；請先拉長區間。");
        // Preserve technical/comment rows by placing the new anchor before the
        // first row in this interval whose displayed time belongs after it.
        for (var i = previous + 1; i < before; i++)
            if (XaiverTimelineRuler.ExactOffsetMs(Seconds(anchors[i] as JsonObject, "Time")) >= at)
            { before = i; break; }
        var next = NewAnchor(name, at / 1000d, "None");
        anchors.Insert(before, next);
        return next;
    }

    public static bool ContainsNode(JsonObject group, JsonObject candidate)
    {
        for (JsonNode? current = candidate; current is not null; current = current.Parent)
            if (ReferenceEquals(group, current)) return true;
        return false;
    }

    public void AddEntry(string anchor, string name = "新行為組", JsonObject? group = null)
    {
        if (Root["Entries"] is not JsonArray entries || entries.Count >= EntryLimit)
            throw new FormatException($"行為組最多 {EntryLimit} 筆。");
        if (Root["Anchors"] is not JsonArray anchors || anchors.OfType<JsonObject>().All(a =>
                !SameGuid(Text(a, "Guid"), anchor) || Flag(a, "IsEndAnchor") || Flag(a, "IsTechnicalAnchor") || Flag(a, "IsCommentAnchor")))
            throw new FormatException("請先選擇有效的非結束功能錨點。");
        entries.Add(new JsonObject
        {
            ["Guid"] = Guid.NewGuid().ToString(), ["Name"] = name, ["StartAnchorGuid"] = anchor,
            ["Offset"] = 0, ["Enabled"] = true, ["EntryGroup"] = FreshNodeIds(group ?? NewNode("action"))
        });
    }

    public static JsonObject NewSkillHint(uint job, uint actionId, string name)
    {
        if (XaiverRoleLab.Find(job).Row == 0 || actionId is 0 or >= 1_000_000 || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("請選擇有效的職業與 PvE 技能。");
        return new JsonObject
        {
            ["Type"] = "queueskill", ["ActionId"] = actionId,
            ["Name"] = name.Trim(), ["JobId"] = job,
        };
    }

    public static JsonObject NewNode(string type)
    {
        var node = new JsonObject { ["Type"] = type, ["Name"] = type switch
        {
            "serial" => "依序", "parallel" => "並行", "delay" => "延遲", "condition" => "等待條件", _ => "提示動作"
        }, ["Enabled"] = true };
        if (type is "serial" or "parallel") node["Children"] = new JsonArray();
        if (type == "delay") node["DelayMs"] = 1000;
        if (type == "condition")
        {
            node["Mode"] = "wait";
            node["Conditions"] = new JsonArray(new JsonObject { ["Type"] = "InCombat" });
        }
        if (type == "action") node["Actions"] = new JsonArray(new JsonObject { ["Type"] = "showhint", ["Message"] = "確認下一步。" });
        return node;
    }

    public JsonObject FreshNodeIds(JsonObject group)
    {
        var max = 0;
        if (Root["Entries"] is JsonArray entries)
            foreach (var e in entries.OfType<JsonObject>())
                if ((e["EntryGroup"] ?? e["EntryGroupDef"]) is JsonObject existing)
                    Walk(existing, n =>
                    {
                        if (int.TryParse(Text(n, "Id"), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                            max = Math.Max(max, id);
                    });
        var copy = (JsonObject)group.DeepClone();
        Walk(copy, n =>
        {
            if (max == int.MaxValue) throw new FormatException("節點識別碼超出範圍，無法複製。");
            n["Id"] = ++max;
        });
        return copy;
    }

    private static void Walk(JsonObject node, Action<JsonObject> action)
    {
        action(node);
        if (node["Children"] is JsonArray children)
            foreach (var child in children.OfType<JsonObject>()) Walk(child, action);
    }

    public string ToJson() => Root.ToJsonString(Pretty);

    public XaiverTimelinePlan Validate()
    {
        var text = ToJson();
        // Keep the importer as the source of truth for execution and legacy compatibility.
        if (text.Length > XaiverTimelinePlan.MaxJsonChars) throw new FormatException("草稿超過 100 萬字元，請拆成較小檔案。");
        if (Format == XaiverTimelineDraftFormat.Ptl) ValidatePtl();
        return XaiverTimelinePlan.Parse(text);
    }

    private void ValidatePtl()
    {
        var all = (JsonArray)Root["Anchors"]!;
        var entries = (JsonArray)Root["Entries"]!;
        if (all.Any(v => v is not JsonObject) || entries.Any(v => v is not JsonObject))
            throw new FormatException("Anchors 與 Entries 都必須是物件陣列。");
        var anchors = all.OfType<JsonObject>().Where(x => !Flag(x, "IsTechnicalAnchor") && !Flag(x, "IsCommentAnchor"))
            .Select(a => (Node: a, Time: Ms(a, "Time"))).ToArray();
        if (anchors.Length < 2 || anchors[0].Time != 0 ||
            !string.Equals(Text(anchors[0].Node["Sync"] as JsonObject, "Type"), "InCombat", StringComparison.OrdinalIgnoreCase) ||
            !Enabled(anchors[0].Node))
            throw new FormatException("第一個功能錨點須啟用並設為 0 秒／進入戰鬥。");
        if (!Flag(anchors[^1].Node, "IsEndAnchor"))
            throw new FormatException("最後一個功能錨點須標記為結束錨點。");
        for (var i = 1; i < anchors.Length; i++)
            if (anchors[i].Time <= anchors[i - 1].Time)
                throw new FormatException($"錨點「{Text(anchors[i].Node, "Name")}」的時間須依序遞增；可先按「依時間排序」。");
        foreach (var e in entries.OfType<JsonObject>())
        {
            if (!Enabled(e)) continue;
            var name = Text(e, "Name");
            var index = System.Array.FindIndex(anchors, a => SameGuid(Text(a.Node, "Guid"), Text(e, "StartAnchorGuid")));
            if (index < 0 || index == anchors.Length - 1)
                throw new FormatException($"行為組「{name}」必須連到一個非結束功能錨點。");
            var offset = XaiverTimelineRuler.ExactOffsetMs(Seconds(e, "Offset"));
            if (offset < 0 || offset >= anchors[index + 1].Time - anchors[index].Time)
                throw new FormatException($"行為組「{name}」的偏移須大於等於 0 且小於下一錨點間隔。");
        }
    }

    public static bool SameGuid(string a, string b) => a.Length != 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    public static string Text(JsonObject? obj, string key) =>
        obj?[key] is JsonValue value ? value.ToString() : "";
    public static bool Flag(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
    public static void SetEnabled(JsonObject obj, bool value)
    {
        obj["Enabled"] = value;
        if (obj.ContainsKey("IsEnabled")) obj["IsEnabled"] = value;
    }

    public static bool Enabled(JsonObject obj) => !ExplicitlyOff(obj, "Enabled") && !ExplicitlyOff(obj, "IsEnabled");
    private static bool ExplicitlyOff(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && !flag;

    public static double Seconds(JsonObject? obj, string key) =>
        double.TryParse(Text(obj, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            double.IsFinite(value) ? value : double.NaN;
    private static long Ms(JsonObject obj, string key)
    {
        var seconds = Seconds(obj, key);
        if (!double.IsFinite(seconds) || seconds is < -600 or > 3600)
            throw new FormatException($"「{Text(obj, "Name")}」的 {key} 時間無效。");
        return (long)Math.Round(seconds * 1000, MidpointRounding.AwayFromZero);
    }
}
