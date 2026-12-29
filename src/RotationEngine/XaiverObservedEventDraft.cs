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

    public readonly record struct Mechanic(int Phase, uint Cast, string Boss, string Name,
        XaiverRaidMitigationRecipient Recipient, long LengthMs, bool TeamPlan = false);
    public readonly record struct Row(XaiverRaidMitigationAssignment Assignment, double? ReferenceSeconds)
    {
        public string ReferenceLabel => ReferenceSeconds is { } seconds
            ? $"{seconds.ToString("0.###", CultureInfo.InvariantCulture)} 秒（參考）" : "—";
    }

    public static bool Handles(XaiverTimelineDraft draft) =>
        XaiverTimelineDraft.Text(draft.Root, DrkMarker) is "1" or "2" || draft.Root[DrkRows] is not null;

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
        if (!plan.IsUcobDrkStMitigation || draft.Root[DrkRows] is not JsonArray nodes)
            throw new FormatException("請載入支援的原生王技能事件時間軸。");
        var list = new List<Row>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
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
        var array = copy.Root[DrkRows]!.AsArray();
        if (remove) array.RemoveAt(index);
        else if (index < 0) array.Add(WriteRow(row));
        else WriteRow(row, array[index]!.AsObject());
        Read(copy);
        return copy;
    }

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
