using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Kind = XaiverRotation.Engine.XaiverEncounterLists.Category;

namespace XaiverRotation.Engine;

/// <summary>Read-only descriptions. Classification never authorizes an action.</summary>
public sealed class XaiverStatusRegistry
{
    public readonly record struct Row(uint Id, string Name, bool Dispellable = false,
        bool Permanent = false, bool Company = false, uint Icon = 0, bool Locks = false);

    public readonly record struct Seen(ulong Actor, string Subject, uint Id, uint Source, ushort Param, float Remaining);
    public enum View { Current, Catalog, Watch, Dmu, Reference, Hints, Dispel }
    public enum Capability { Observe, Hint, ExistingDispelCheck }

    // Cross-reference only; no role, phase, target, or advice is inferred from membership.
    // BossmodReborn DMUEnums.cs, 30dea8fa, SID. See THIRD-PARTY-NOTICES.txt.
    private static readonly HashSet<uint> DmuIds =
    [
        454, 774, 1052, 1268, 1283, 1382, 1482, 1484, 1485, 1600, 1601,
        1602, 1603, 1604, 2056, 2273, 2518, 2536, 2902, 2903, 2911, 2941,
        2998, 3004, 3005, 3006, 3372, 4192, 4193, 4194, 4195, 4876, 4877,
        4878, 4879, 4887, 4888, 4894, 5078, 5079, 5080, 5081, 5082, 5083,
        5084, 5085, 5086, 5350, 5351, 5452, 5453, 5454, 5464, 5541, 5542,
        5543, 5544, 5545, 5546, 5547, 5548,
    ];

    // This is an optional reference import, not a vendor source bundle. Verify the exact
    // category order and contents from the pinned public table before applying labels.
    public const string Source = "https://raw.githubusercontent.com/FFXIV-CombatReborn/RotationSolverReborn/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Data/Resources/StatusLists.cs";
    private const string Fingerprint = "E61BBDC263AE89CA4622ED17A6DF60F12C816F16A2B99805D355F9B56895D377";
    private static readonly string[] ReferenceTags = ["高風險候選", "優先", "無敵", "禁詠唱"];
    private static readonly string[] WatchTags = ["無敵", "優先", "驅散", "禁詠唱"];
    private readonly Dictionary<uint, Row> catalog = [];
    private readonly Dictionary<uint, string> watch = [];
    private readonly Dictionary<uint, string> reference = [];
    public int ReferenceCount => reference.Count;
    public int Count => catalog.Count;
    public IEnumerable<Row> Catalog => catalog.Values;
    public Row Lookup(uint id) => catalog.GetValueOrDefault(id);

    public XaiverStatusRegistry(IEnumerable<Row> data, IReadOnlyDictionary<string, uint[]>? saved, uint[]? imported)
    {
        foreach (var entry in data)
            if (entry.Id != 0) catalog.TryAdd(entry.Id, entry);
        for (var i = 0; i < WatchTags.Length; ++i)
        {
            var kind = (Kind)i;
            var stored = saved?.GetValueOrDefault(kind.ToString());
            var source = stored == null ? "Xaiver 範例" : "自訂";
            foreach (var id in (stored ?? XaiverEncounterLists.Defaults(kind)).Take(XaiverEncounterLists.Limit).Distinct())
                if (id != 0)
                    watch[id] = watch.GetValueOrDefault(id, "") + $"　{source}：{WatchTags[i]}";
        }
        if (Verified(imported))
            for (var i = 0; i < imported!.Length; ++i)
                reference[imported[i]] = ReferenceTags[i < 29 ? 0 : i < 32 ? 1 : i < 65 ? 2 : 3];
    }

    // Clipboard only. No evaluator, network, code compilation, or storage of raw text.
    public static uint[]? TryReference(string? raw)
    {
        if (raw is not { Length: > 0 and <= 4096 }) return null;
        var data = raw.Trim().TrimStart('\uFEFF').Replace("\r\n", "\n");
        if (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("\uFEFF" + data + "\n"))) !=
            "9096B88E71F7D4C481C5ED3249C4580D62DEB368EB1030754596185D9591476A") return null;
        var numbers = new List<uint>();
        uint n = 0;
        foreach (var ch in data)
        {
            if (char.IsAsciiDigit(ch)) n = n * 10 + (uint)(ch - '0');
            else if (n != 0) { numbers.Add(n); n = 0; }
        }
        var ids = numbers.ToArray();
        return Verified(ids) ? ids : null;
    }

    private static bool Verified(uint[]? ids) => ids is { Length: 96 } &&
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(string.Join(",",
            ids.Select(i => i.ToString(CultureInfo.InvariantCulture)))))) == Fingerprint;

    public static Capability Classify(Row row)
    {
        if (row.Id == 0) return Capability.Observe;
        if (row.Id is XaiverActSelfStatus.O4sBomb or XaiverActSelfStatus.DmuBomb or 2056)
            return Capability.Hint;
        return row.Dispellable && !row.Company && !row.Permanent && !string.IsNullOrWhiteSpace(row.Name)
            ? Capability.ExistingDispelCheck : Capability.Observe;
    }

    public bool Includes(View view, Row row) => view switch
    {
        View.Catalog => true,
        View.Watch => watch.ContainsKey(row.Id),
        View.Dmu => DmuIds.Contains(row.Id),
        View.Reference => reference.ContainsKey(row.Id),
        View.Hints => Classify(row) == Capability.Hint,
        View.Dispel => Classify(row) == Capability.ExistingDispelCheck,
        _ => false
    };

    public string Describe(uint id, Seen? active = null, int copies = 1)
    {
        var row = Lookup(id);
        var label = row.Id == 0 ? "未收錄" : string.IsNullOrWhiteSpace(row.Name) ? "無名稱" : row.Name;
        var state = Classify(row) switch
        {
            Capability.Hint when id == 2056 => "提示規則：絕妖星 Neo 大十字標記（非個人指派）",
            Capability.Hint when id == XaiverActSelfStatus.O4sBomb => "提示規則：O4S 本人炸彈倒數",
            Capability.Hint => "提示規則：絕妖星本人炸彈倒數",
            Capability.ExistingDispelCheck => "既有驅散候選（須另啟用並檢查）",
            _ => "僅觀察"
        };
        var tags = watch.GetValueOrDefault(id, "");
        if (DmuIds.Contains(id)) tags += "　BMR：絕妖星";
        if (reference.TryGetValue(id, out var kind)) tags += $"　RSR：{kind}";
        if (row.Id != 0)
        {
            if (row.Dispellable) tags += "　遊戲：可驅散";
            if (row.Locks) tags += "　遊戲：限制行動";
            if (row.Icon == 15024) tags += "　RSR：無敵圖示比對";
        }
        string prefix = "";
        if (active is { } seen)
        {
            var source = seen.Source is 0 or 0xE0000000 ? "未知" : seen.Source.ToString("X8");
            var duration = copies > 1 ? $"同來源 {copies} 筆，未合併判定"
                : XaiverStatusDuration.Format(seen.Remaining, row.Company, row.Permanent) + $"　參數 {seen.Param}";
            prefix = $"〔{seen.Subject}〕來源 {source}　{duration}\n";
        }
        return $"{prefix}{id}　{label}｜{state}{tags}";
    }
}
