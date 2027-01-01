using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Authoring model for verified encounter-event profiles. Adding a
/// profile requires its own authoritative parser and executor; this editor
/// never grants execution authority or constructs a native event from a clock.</summary>
public static class XaiverObservedEventDraft
{
    public const string DrkMarker = "xaiverUcobDrkStMitigation";
    private const string DrkRows = "xaiverUcobDrkStAssignments";
    public const string ReferenceField = "ReferenceSeconds";
    public const int Limit = 40;
    public const string MitigationActionType = "ucobdrkmitigation";
    public const string MedicineActionType = "ucobdrkmedicine";
    public readonly record struct NodeRow(JsonObject Entry, JsonObject Group, JsonObject Action, bool Enabled, bool IsMitigation);
    public enum MedicineWindow { P1Opening, P3First, P3Backup, P5 }
    public readonly record struct MedicineNode(MedicineWindow Window, uint ItemId);
    private static bool IsTypedAction(JsonObject obj) =>
        XaiverTimelineDraft.Text(obj, "Type").ToLowerInvariant() is MitigationActionType or MedicineActionType;

    // Exactly one executable authority: direct Actions of a verified timeline node.
    // Reject nested/hidden copies rather than silently executing detached data.
    public static int CountDirectTypes(JsonNode? node) => node switch
    {
        JsonObject o => (IsTypedAction(o) ? 1 : 0) + o.Sum(p=>CountDirectTypes(p.Value)),
        JsonArray a => a.Sum(CountDirectTypes),
        _ => 0
    };

    private static bool ExactUInt(JsonNode? node,out uint value)
    {
        value=0;
        return node is JsonValue j && j.GetValueKind()==System.Text.Json.JsonValueKind.Number &&
            uint.TryParse(j.ToJsonString(),NumberStyles.None,CultureInfo.InvariantCulture,out value);
    }

    public static bool UsesNodeActions(XaiverTimelineDraft draft) =>
        XaiverTimelineDraft.Text(draft.Root, DrkMarker) == "3";

    public static IReadOnlyList<NodeRow> ReadNodeActions(JsonObject root)
    {
        if (root["Anchors"] is not JsonArray anchors || root["Entries"] is not JsonArray entries)
            throw new FormatException("V5 必須包含錨點及時間軸行為組。");
        var specs = XaiverUcobChartCalibration.ReadSpecs(anchors, true);
        var rows = new List<NodeRow>();
        foreach (var entry in entries.OfType<JsonObject>())
        {
            if (entry["EntryGroup"] is not JsonObject group || group["Actions"] is not JsonArray actions)
                continue;
            foreach (var action in actions.OfType<JsonObject>().Where(IsTypedAction))
            {
                if (!XaiverTimelineDraft.Text(group,"Type").Equals("action", StringComparison.OrdinalIgnoreCase) ||
                    group["Children"] is not null || group["Child"] is not null || group["Action"] is not null ||
                    action["Enabled"] is not JsonValue flag || !flag.TryGetValue<bool>(out bool active) ||
                    !ExactUInt(action["JobId"],out var jobId) || jobId != 32)
                    throw new FormatException("V5 原生動作必須為黑騎、明確啟用或停用，並位於直接行為組。");
                var a = anchors.OfType<JsonObject>().Where(a => XaiverTimelineDraft.SameGuid(
                    XaiverTimelineDraft.Text(a,"Guid"),XaiverTimelineDraft.Text(entry,"StartAnchorGuid"))).ToArray();
                if (a.Length != 1 || !XaiverTimelineDraft.Enabled(a[0]) ||
                    XaiverTimelineDraft.Flag(a[0],"IsTechnicalAnchor") || XaiverTimelineDraft.Flag(a[0],"IsCommentAnchor") ||
                    XaiverTimelineDraft.Flag(a[0],"IsEndAnchor"))
                    throw new FormatException("V5 原生動作必須位於有效、啟用的功能錨點。");
                var mitigation = XaiverTimelineDraft.Text(action,"Type").Equals(MitigationActionType,StringComparison.OrdinalIgnoreCase);
                if (mitigation)
                {
                    var spec = specs.SingleOrDefault(s=>XaiverTimelineDraft.SameGuid(s.Guid,XaiverTimelineDraft.Text(a[0],"Guid")));
                    if (spec.Guid is null || XaiverTimelineDraft.Seconds(entry,"Offset") != 0 ||
                        !ExactUInt(action["Phase"],out var phase) || phase != spec.Phase ||
                        !ExactUInt(action["Cast"],out var cast) || cast != spec.Cast ||
                        !ExactUInt(action["Ordinal"],out var ordinal) || ordinal != spec.Ordinal)
                        throw new FormatException("原生減傷動作必須對應已核對的王、階段及實際讀條輪次；參考偏移不觸發。");
                }
                else
                {
                    var window = XaiverTimelineDraft.Text(action,"Window");
                    var expected = window switch
                    {
                        "P1Opening" => "20261229-0000-4000-8000-000000000004",
                        "P3First" => "20261229-0000-4000-8000-00000000000d",
                        "P3Backup" => "20261229-0000-4000-8000-000000000015",
                        "P5" => "20261229-0000-4000-8000-00000000002b",
                        _ => ""
                    };
                    if (expected.Length==0 || !XaiverTimelineDraft.SameGuid(expected,XaiverTimelineDraft.Text(a[0],"Guid")))
                        throw new FormatException("爆發藥窗口須放在原始已核對的對應錨點。");
                }
                rows.Add(new(entry,group,action,active && XaiverTimelineDraft.Enabled(action) &&
                    XaiverTimelineDraft.Enabled(group) && XaiverTimelineDraft.Enabled(entry),mitigation));
            }
        }
        if (rows.Count != CountDirectTypes(root))
            throw new FormatException("V5 原生動作不可隱藏於其他欄位或巢狀群組。");
        return rows.AsReadOnly();
    }

    public static IReadOnlyList<MedicineNode> ReadMedicineNodes(IReadOnlyList<NodeRow> rows)
    {
        var seen = new HashSet<MedicineWindow>();
        var result = new List<MedicineNode>();
        foreach (var r in rows.Where(r=>!r.IsMitigation))
        {
            var a = r.Action;
            if (!Enum.TryParse<MedicineWindow>(XaiverTimelineDraft.Text(a,"Window"),out var window) ||
                !Enum.IsDefined(window) || window.ToString()!=XaiverTimelineDraft.Text(a,"Window") || !seen.Add(window) ||
                !ExactUInt(a["ItemId"],out var row) || row is 0 or >= 1_000_000 ||
                XaiverTimelineDraft.Text(a,"Recipient") != "Self")
                throw new FormatException("爆發藥必須指定唯一的已核對窗口、本人及有效物品 ID。");
            if (r.Enabled) result.Add(new(window,row));
        }
        return result.AsReadOnly();
    }

    public static void RemoveNodeActionsFromReference(JsonObject layout)
    {
        var entries = (JsonArray)layout["Entries"]!;
        foreach (var entry in entries.OfType<JsonObject>().ToArray())
        {
            if (entry["EntryGroup"] is not JsonObject group || group["Actions"] is not JsonArray actions) continue;
            var removed = false;
            foreach (var action in actions.OfType<JsonObject>().Where(IsTypedAction).ToArray())
            { actions.Remove(action); removed=true; }
            if (removed && actions.Count==0) entries.Remove(entry);
        }
    }

    public readonly record struct Mechanic(int Phase, uint Cast, string Boss, string Name,
        XaiverRaidMitigationRecipient Recipient, long LengthMs, bool TeamPlan = false);
    public readonly record struct Row(XaiverRaidMitigationAssignment Assignment, double? ReferenceSeconds)
    {
        public string ReferenceLabel => ReferenceSeconds is { } seconds
            ? $"{seconds.ToString("0.###", CultureInfo.InvariantCulture)} 秒（參考）" : "—";
    }

    public static bool Handles(XaiverTimelineDraft draft) =>
        XaiverTimelineDraft.Text(draft.Root, DrkMarker) is "1" or "2" or "3" || draft.Root[DrkRows] is not null;

    // One actual editor document: original PTL views plus independent native assignment authority.
    public static bool HasReferenceLayout(XaiverTimelineDraft draft) =>
        Handles(draft) && draft.Format == XaiverTimelineDraftFormat.Ptl;

    public static IReadOnlyList<Mechanic> Mechanics { get; } = BuildMechanics(false);
    private static IReadOnlyList<Mechanic> TeamMechanics { get; } = BuildMechanics(true);
    public static IReadOnlyList<Mechanic> ForProfile(bool teamPlan) => teamPlan ? TeamMechanics : Mechanics;
    private static IReadOnlyList<Mechanic> BuildMechanics(bool teamPlan) => Array.AsReadOnly(
        (from phase in Enumerable.Range(1, 5)
         from cast in new uint[] { 9897, 9910, 9941, 9942, 9962, 9964 }
         let oid = XaiverUcobDrkMitigation.BossOid(phase, cast)
         where oid != 0
         from recipient in Enum.GetValues<XaiverRaidMitigationRecipient>()
         let m = new Mechanic(phase, cast, BossName(oid), CastName(cast), recipient,
             XaiverUcobDrkMitigation.ExpectedLength(phase, cast), teamPlan)
         where Ordinals(m).Length > 0
         select m).ToArray());

    public static string BossName(uint oid) => oid switch
    {
        XaiverUcobRaidPreview.Twintania => "雙塔尼亞",
        XaiverUcobRaidPreview.Nael => "奈爾",
        XaiverUcobRaidPreview.Bahamut => "巴哈姆特",
        _ => "未知王"
    };
    public static string CastName(uint cast) => cast switch
    {
        9897 => "死刑", 9910 => "凶鳥尖喙", 9941 => "夷為平地", 9942 => "十億火光",
        9962 => "死亡輪迴", 9964 => "Morn Afah", _ => "未知技能"
    };
    public static string ActionName(uint action) => action switch
    {
        XaiverUcobDrkMitigation.Tbn => "至黑之夜", XaiverUcobDrkMitigation.Rampart => "鐵壁",
        XaiverUcobDrkMitigation.DarkMind => "暗黑心念", XaiverUcobDrkMitigation.ShadowWall => "暗影牆", XaiverUcobDrkMitigation.LivingDead => "行屍走肉",
        XaiverUcobDrkMitigation.Reprisal => "雪仇", XaiverUcobDrkMitigation.DarkMissionary => "暗黑布道",
        _ => "未知技能"
    };
    public static string RecipientName(XaiverRaidMitigationRecipient recipient) => recipient switch
    {
        XaiverRaidMitigationRecipient.Self => "本人",
        XaiverRaidMitigationRecipient.Party => "團傷／分攤",
        XaiverRaidMitigationRecipient.SharedTank => "共享雙坦（本人減傷）",
        XaiverRaidMitigationRecipient.CoTank => "實際受擊另一坦（盟友黑夜）",
        _ => "未知"
    };

    public static string WindowLabel(XaiverRaidMitigationRecipient recipient) =>
        recipient == XaiverRaidMitigationRecipient.Party ? "施放窗：讀條剩 5～0.6 秒" : "施放窗：讀條剩 3.2～0.6 秒";

    public static string WindowLabel(XaiverRaidMitigationAssignment a, bool layeredP4 = false) => a.TeamPlan && a.Phase==5 && a.Cast==9964 && a.Action==XaiverUcobDrkMitigation.Reprisal ? "王5y內、讀條剩2.8～0.6秒" : XaiverUcobDrkMitigation.IsEarlyM2(a) ? "死亡輪迴2 起算 +8.8～11.5秒" : a.TeamPlan && a.Phase==5 && a.Cast==9964 && a.Ordinal==4 ? "讀條剩1.6～0.6秒" : a.TeamPlan && XaiverUcobDrkMitigation.IsGoldenShared(a) || layeredP4 && XaiverUcobDrkMitigation.IsTeamP4Big(a) ? "讀條剩4.0～0.6秒" : WindowLabel(a.Recipient);

    public static uint[] Actions(Mechanic mechanic, int ordinal) =>
        new uint[] { XaiverUcobDrkMitigation.Tbn, XaiverUcobDrkMitigation.Rampart, XaiverUcobDrkMitigation.DarkMind, XaiverUcobDrkMitigation.ShadowWall,
            XaiverUcobDrkMitigation.LivingDead, XaiverUcobDrkMitigation.Reprisal, XaiverUcobDrkMitigation.DarkMissionary }
            .Where(action => XaiverUcobDrkMitigation.Allowed(new(mechanic.Phase, mechanic.Cast, ordinal, action, mechanic.Recipient, mechanic.TeamPlan)))
            .ToArray();

    public static int[] Ordinals(Mechanic mechanic) => Enumerable.Range(1, 12)
        .Where(n => Actions(mechanic, n).Length > 0).ToArray();

    public static bool ValidReference(double? seconds) => seconds is null ||
        double.IsFinite(seconds.Value) && seconds.Value is >= 0 and <= 3600;

    public static IReadOnlyList<Row> Read(XaiverTimelineDraft draft)
    {
        var plan = draft.Validate();
        if (!plan.IsUcobDrkStMitigation)
            throw new FormatException("請載入支援的原生王技能事件時間軸。");
        var nodes = UsesNodeActions(draft)
            ? ReadNodeActions(draft.Root).Where(r=>r.IsMitigation&&r.Enabled).Select(r=>r.Action).ToArray()
            : (draft.Root[DrkRows] as JsonArray ?? throw new FormatException("缺少事件列。")).OfType<JsonObject>().ToArray();
        var list = new List<Row>(nodes.Length);
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i]!.AsObject();
            double? reference = null;
            if (node[ReferenceField] is not null)
            {
                if (node[ReferenceField] is not JsonValue value ||
                    !double.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ||
                    !ValidReference(number))
                    throw new FormatException("參考秒數須為 0～3600 的有限數值，只供顯示。");
                reference = number;
            }
            list.Add(new Row(plan.UcobDrkStAssignments[i], reference));
        }
        return list.AsReadOnly();
    }

    public static XaiverTimelineDraft NewDrk()
    {
        var source = new JsonObject
        {
            ["Meta"] = new JsonObject
            { ["Name"] = "絕巴哈｜暗黑騎士 ST 原生事件草稿", ["JobId"] = 32, ["TerritoryId"] = 733 },
            ["xaiverRaidPreview"] = XaiverUcobRaidPreview.Kind,
            [DrkMarker] = 1,
            [DrkRows] = new JsonArray(WriteRow(new Row(new(1, 9897, 1, XaiverUcobDrkMitigation.Tbn,
                XaiverRaidMitigationRecipient.Self), null)))
        };
        var result = XaiverTimelineDraft.Open(source.ToJsonString());
        Read(result);
        return result;
    }

    private static JsonObject WriteRow(Row row, JsonObject? keep = null)
    {
        if (!XaiverUcobDrkMitigation.Allowed(row.Assignment) || !ValidReference(row.ReferenceSeconds))
            throw new FormatException("此王技能、受擊類型、輪次、減傷或參考秒數不合法。");
        var node = keep ?? new JsonObject();
        var a = row.Assignment;
        node["Phase"] = a.Phase; node["Cast"] = a.Cast;
        node["Ordinal"] = a.Ordinal; node["ActionId"] = a.Action;
        node["Recipient"] = a.Recipient.ToString();
        if (row.ReferenceSeconds is { } reference) node[ReferenceField] = reference;
        else node.Remove(ReferenceField);
        return node;
    }

    public static XaiverTimelineDraft Replace(XaiverTimelineDraft draft, int index, Row row)
    {
        if (index < 0) throw new FormatException("無法找到選取的原生事件。");
        return Edit(draft, index, row, false);
    }

    public static XaiverTimelineDraft Add(XaiverTimelineDraft draft, Row row) =>
        Edit(draft, -1, row, false);

    public static XaiverTimelineDraft Remove(XaiverTimelineDraft draft, int index) =>
        Edit(draft, index, default, true);

    private static XaiverTimelineDraft Edit(XaiverTimelineDraft draft, int index, Row row, bool remove)
    {
        // The authoritative production parser and the display-only metadata checks
        // validate the original and the deep copy. Never mutate the live plan.
        var rows = Read(draft);
        if (remove && rows.Count <= 1) throw new FormatException("原生時間軸至少保留一列。");
        if (index >= rows.Count || index < -1 || remove && index < 0)
            throw new FormatException("無法找到選取的原生事件。");
        if (index < 0 && rows.Count >= Limit) throw new FormatException("原生時間軸最多 40 列。");
        if (!remove && rows.Where((_, i) => i != index).Any(r =>
            r.Assignment.Phase == row.Assignment.Phase && r.Assignment.Cast == row.Assignment.Cast &&
            r.Assignment.Ordinal == row.Assignment.Ordinal && (!XaiverUcobDrkMitigation.AllowsSeparateLayers(row.Assignment)||r.Assignment.Action==row.Assignment.Action)))
            throw new FormatException("此階段同一王技能的這次輪次已有安排。");
        if (!remove && row.Assignment.Action == XaiverUcobDrkMitigation.LivingDead &&
            rows.Where((_,i)=>i!=index).Any(r=>r.Assignment.Action==XaiverUcobDrkMitigation.LivingDead))
            throw new FormatException("同份時間軸只能預排一次行屍走肉，P4 與 P5 請擇一。");
        var copy = XaiverTimelineDraft.Open(draft.ToJson());
        if (UsesNodeActions(copy))
        {
            var nodes=ReadNodeActions(copy.Root).Where(r=>r.IsMitigation&&r.Enabled).ToArray();
            if (remove)
            {
                var n=nodes[index];
                var actions=n.Group["Actions"]!.AsArray();
                actions.Remove(n.Action);
                if(actions.Count==0) copy.Root["Entries"]!.AsArray().Remove(n.Entry);
            }
            else
            {
                var a=row.Assignment;
                var spec=XaiverUcobChartCalibration.ReadSpecs(copy.Root["Anchors"]!.AsArray(),true)
                    .SingleOrDefault(x=>x.Phase==a.Phase&&x.Cast==a.Cast&&x.Ordinal==a.Ordinal);
                if(spec.Guid is null) throw new FormatException("此輪次沒有已核對的王讀條錨點。");
                var action=WriteRow(row);
                action["Type"]=MitigationActionType; action["Name"]=ActionName(a.Action);
                action["JobId"]=32; action["Enabled"]=true;
                if(index<0)
                    copy.AddEntry(spec.Guid, DescribeNode(a), new JsonObject {["Type"]="action",["Name"]=DescribeNode(a),["Actions"]=new JsonArray(action)});
                else
                {
                    var n=nodes[index];
                    if(n.Group["Actions"]!.AsArray().Count!=1 && !XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(n.Entry,"StartAnchorGuid"),spec.Guid))
                        throw new FormatException("混合行為組不可移動其他動作；請另建原生減傷行為組。");
                    n.Entry["StartAnchorGuid"]=spec.Guid; n.Entry["Offset"]=0;
                    if(n.Group["Actions"]!.AsArray().Count==1)
                    { n.Entry["Name"]=DescribeNode(a); n.Group["Name"]=DescribeNode(a); }
                    var actions=n.Group["Actions"]!.AsArray(); actions[actions.IndexOf(n.Action)]=action;
                }
            }
        }
        else
        {
            var array = copy.Root[DrkRows]!.AsArray();
            if (remove) array.RemoveAt(index);
            else if (index < 0) array.Add(WriteRow(row));
            else WriteRow(row, array[index]!.AsObject());
        }
        Read(copy);
        return copy;
    }

    private static string DescribeNode(XaiverRaidMitigationAssignment a) =>
        $"P{a.Phase}｜{CastName(a.Cast)} #{a.Ordinal}｜{ActionName(a.Action)}（自動）";

    /// <summary>Find a valid free event without modifying a document or arming it.</summary>
    public static Row? NextFree(IReadOnlyList<Row> rows)
    {
        if (rows.Count >= Limit) return null;
        bool teamPlan = rows.Any(r=>r.Assignment.TeamPlan);
        foreach (var m in ForProfile(teamPlan))
            for (int i = 1; i <= 12; i++)
                foreach(var action in Actions(m,i))
                    if (!(action == XaiverUcobDrkMitigation.LivingDead &&
                        rows.Any(r => r.Assignment.Action == XaiverUcobDrkMitigation.LivingDead)) &&
                        !rows.Any(r => r.Assignment.Phase == m.Phase && r.Assignment.Cast == m.Cast &&
                            r.Assignment.Ordinal == i && (!XaiverUcobDrkMitigation.AllowsSeparateLayers(new(m.Phase,m.Cast,i,action,m.Recipient,teamPlan)) || r.Assignment.Action==action)))
                        return new Row(new(m.Phase, m.Cast, i, action, m.Recipient, teamPlan), null);
        return null;
    }
}
