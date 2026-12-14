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

    public enum Subject { Self, Party, Target }
    public readonly record struct Seen(Subject Recipient, string Label, uint Id, uint Source,
        ushort Param, float Remaining, uint Territory, uint Duty);
    public enum View { Current, Catalog, Watch, Ultimate, Reference, Hints, Dispel, Sources }
    public enum Capability { Observe, Hint, ExistingDispelCheck }

    // Cross-reference only; no role, phase, target, or advice is inferred from membership.
    // BossmodReborn Ultimate SID metadata, 30dea8fa. See THIRD-PARTY-NOTICES.txt.
    private static readonly Dictionary<uint, string> Ultimates = BuildIndex();

    private static Dictionary<uint, string> BuildIndex()
    {
        var result = new Dictionary<uint, string>();
        void Add(string duty, params uint[] ids)
        {
            foreach (var id in ids)
                result[id] = result.TryGetValue(id, out var other) ? other + "／" + duty : duty;
        }
        Add("絕妖星",
            454, 774, 1052, 1268, 1283, 1382, 1482, 1484, 1485, 1600, 1601,
            1602, 1603, 1604, 2056, 2273, 2518, 2536, 2902, 2903, 2911, 2941,
            2998, 3004, 3005, 3006, 3372, 4192, 4193, 4194, 4195, 4876, 4877,
            4878, 4879, 4887, 4888, 4894, 5078, 5079, 5080, 5081, 5082, 5083,
            5084, 5085, 5086, 5350, 5351, 5452, 5453, 5454, 5464, 5541, 5542,
            5543, 5544, 5545, 5546, 5547, 5548);
        Add("絕伊甸",
            775, 911, 1051, 1621, 2257, 2304, 2452, 2454, 2455, 2456, 2460,
            2461, 2462, 2463, 2464, 2970, 3263, 3264, 3323, 4157, 4158, 4159,
            4163, 4164, 4165, 4166, 4174, 4372);
        Add("絕龍詩",
            562, 960, 2056, 2661, 2733, 2755, 2756, 2757, 2758, 2759, 2775,
            2776, 2896, 2897, 2898, 2899, 2976, 3004, 3005, 3006, 3131);
        Add("絕歐米茄",
            671, 1675, 3004, 3005, 3006, 3425, 3426, 3427, 3428, 3429, 3430,
            3431, 3432, 3433, 3434, 3435, 3436, 3437, 3438, 3439, 3441, 3442,
            3443, 3444, 3451, 3452, 3453, 3454, 3499, 3500, 3503, 3524, 3525,
            3526, 3527, 3528, 3529, 3530);
        Add("絕亞歷山大",
            695, 700, 775, 1119, 1121, 1122, 1123, 1124, 1125, 2137, 2138,
            2139, 2140, 2142, 2143, 2147, 2152, 2153, 2154, 2155, 2165, 2195,
            2222, 2223, 2224, 2225, 3055, 3056, 3057, 3058);
        Add("絕巴哈",
            210, 216, 290, 344, 464, 465, 466, 783, 1272, 1434);
        Add("絕神兵",
            292, 377, 380, 1525, 1529, 1530, 1532, 1578);
        return result;
    }

    // This is an optional reference import, not a vendor source bundle. Verify the exact
    // category order and contents from the pinned public table before applying labels.
    public const string Source = "https://raw.githubusercontent.com/FFXIV-CombatReborn/RotationSolverReborn/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Data/Resources/StatusLists.cs";
    private const string Fingerprint = "E61BBDC263AE89CA4622ED17A6DF60F12C816F16A2B99805D355F9B56895D377";
    private static readonly string[] ReferenceTags = ["高風險候選", "優先", "無敵", "禁詠唱"];
    private static readonly string[] WatchTags = ["無敵", "優先", "驅散", "禁詠唱"];
    private readonly Dictionary<uint, Row> catalog = [];
    private readonly Dictionary<uint, string> watch = [];
    private readonly Dictionary<uint, string> reference = [];
    private readonly Dictionary<uint, string> aeReference = [];
    private static readonly uint[] O4sReferenceIds = [1380, 1381, 1382, 454, 587, 452, 1385, 1023];
    public int AeCount => aeReference.Count;
    public IEnumerable<uint> SourceIds => watch.Keys.Concat(reference.Keys).Concat(Ultimates.Keys)
        .Concat(aeReference.Keys).Concat(O4sReferenceIds).Distinct();
    public int ReferenceCount => reference.Count;
    public int Count => catalog.Count;
    public IEnumerable<Row> Catalog => catalog.Values;
    public Row Lookup(uint id) => catalog.GetValueOrDefault(id);

    public XaiverStatusRegistry(IEnumerable<Row> data, IReadOnlyDictionary<string, uint[]>? saved, uint[]? imported,
        uint[]? aeInvulnerable = null, uint[]? aeNoCasting = null)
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
                AddTag(reference, imported[i], ReferenceTags[i < 29 ? 0 : i < 32 ? 1 : i < 65 ? 2 : 3]);
        foreach (var id in (aeInvulnerable ?? []).Take(XaiverEncounterLists.Limit).Distinct())
            AddTag(aeReference, id, "無敵");
        foreach (var id in (aeNoCasting ?? []).Take(XaiverEncounterLists.Limit).Distinct())
            AddTag(aeReference, id, "禁詠唱");
    }

    private static void AddTag(Dictionary<uint, string> items, uint id, string tag)
    {
        if (id == 0) return;
        items[id] = items.TryGetValue(id, out var previous) ? previous + "／" + tag : tag;
    }

    public string SourceTags(uint id, bool includeO4s = true)
    {
        var tags = watch.GetValueOrDefault(id, "");
        if (includeO4s && O4sReference(id) is { Length: > 0 } scope) tags += $"　cactbot O4S 對照：{scope}";
        if (Ultimates.TryGetValue(id, out var appearances)) tags += $"　BMR：{appearances}";
        if (reference.TryGetValue(id, out var kind)) tags += $"　RSR：{kind}";
        if (aeReference.TryGetValue(id, out var ae)) tags += $"　AE：{ae}";
        return tags;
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
        View.Ultimate => Ultimates.ContainsKey(row.Id),
        View.Reference => reference.ContainsKey(row.Id),
        View.Hints => Classify(row) == Capability.Hint,
        View.Dispel => Classify(row) == Capability.ExistingDispelCheck,
        _ => false
    };

    // Reference to trigger scope, never a live phase/assignment or an ACT removal.
    // cactbot o4s.ts 8d12b650; see docs/XAIVER_STATUS_REGISTRY.md.
    private static string O4sReference(uint id) => id switch
    {
        1380 or 1381 or 1382 or 454 => "本人取得／解除",
        587 => "本人取得",
        452 or 1385 => "本人取得（Omega）",
        1023 => "目標記錄；本人提示分 Delta／Omega",
        _ => ""
    };

    public string Describe(uint id, Seen? active = null, int copies = 1, bool ambiguousSelf = false)
    {
        var row = Lookup(id);
        var label = row.Id == 0 ? "未收錄" : string.IsNullOrWhiteSpace(row.Name) ? "無名稱" : row.Name;
        var level = Classify(row);
        if (active is { } sample)
        {
            // Never attribute a reference to another player, another duty, or an ambiguous timer.
            // 2056 is also used outside DMU. Only the separate cast observer can identify Neo.
            if (copies != 1 || sample.Id != id || !float.IsFinite(sample.Remaining) || sample.Remaining <= 0)
                level = Capability.Observe;
            var personalTimer = !ambiguousSelf && sample.Recipient == Subject.Self &&
                (sample.Territory, sample.Duty, id) is (698, 259, XaiverActSelfStatus.O4sBomb)
                    or (1363, 1094, XaiverActSelfStatus.DmuBomb);
            if (level == Capability.Hint && !personalTimer)
                level = Capability.Observe;
            if (level == Capability.ExistingDispelCheck && (sample.Recipient is not (Subject.Party or Subject.Self)
                || !XaiverDispelPolicy.Removable(row.Dispellable, sample.Remaining)))
                level = Capability.Observe;
        }
        var state = level switch
        {
            Capability.Hint when id == 2056 => "提示規則：絕妖星 Neo 大十字標記（非個人指派）",
            Capability.Hint when id == XaiverActSelfStatus.O4sBomb => "提示規則：O4S 本人炸彈倒數",
            Capability.Hint => "提示規則：絕妖星本人炸彈倒數",
            Capability.ExistingDispelCheck => "既有驅散候選（須另啟用並檢查）",
            _ => "僅觀察"
        };
        var tags = SourceTags(id, active is null ||
            (row.Id != 0 && active is { Territory: 698, Duty: 259, Recipient: Subject.Self } local && local.Id == id));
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
            prefix = $"〔{seen.Label}〕來源 {source}　{duration}\n";
        }
        return $"{prefix}{id}　{label}｜{state}{tags}";
    }
}
