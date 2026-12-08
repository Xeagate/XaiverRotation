using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XaiverRotation.Engine;

public sealed record XaiverUltimateEncounter(uint Territory, string Name, string SourcePath,
    IReadOnlyList<XaiverUltimatePhase> Phases);
public sealed record XaiverUltimatePhase(int Line, string Name);
public sealed record XaiverUltimateCue(int Line, decimal SourceSeconds, string Name);
public sealed record XaiverUltimateSegment(string Name, decimal SourceOrigin, IReadOnlyList<XaiverUltimateCue> Cues);

/// <summary>Source-clock rehearsal notes, not a cactbot sync/jump playback interpreter.</summary>
public static partial class XaiverUltimateTimelines
{
    public const string SourceCommit = "82629dcfad4850e46f23bb352986f97c2aa1dd30";

    public static IReadOnlyList<XaiverUltimateEncounter> Encounters { get; } = Array.AsReadOnly<XaiverUltimateEncounter>(
    [
        new(733, "絕巴哈姆特", "04-sb/ultimate/unending_coil_ultimate",
            [new(9, "雙塔尼亞"), new(58, "奈爾"), new(286, "巴哈姆特"), new(398, "雙子階段"), new(535, "黃金巴哈姆特")]),
        new(777, "絕神兵", "04-sb/ultimate/ultima_weapon_ultimate",
            [new(16, "迦樓羅"), new(57, "伊弗利特"), new(104, "泰坦"), new(157, "轉場"),
             new(169, "究極神兵：開場"), new(177, "究極神兵：第一組機制"), new(211, "究極神兵：第二組機制"),
             new(252, "究極神兵：第三組機制"), new(315, "狂暴")]),
        new(887, "絕亞歷山大", "05-shb/ultimate/the_epic_of_alexander",
            [new(8, "P1"), new(48, "P1 → P2"), new(69, "P2"), new(101, "P2 → P3"), new(116, "P3 第一段"),
             new(137, "P3 第二段"), new(165, "P3 → P4"), new(175, "P4 第一段"), new(199, "P4 第二段"), new(226, "P4 第三段")]),
        new(968, "絕龍詩", "06-ew/ultimate/dragonsongs_reprise_ultimate",
            [new(14, "P1"), new(51, "P1.5"), new(69, "P2"), new(147, "P3"), new(183, "P4"),
             new(205, "P4.5"), new(227, "P5"), new(300, "P6"), new(369, "P6.5"), new(379, "P7")]),
        new(1122, "絕歐米茄", "06-ew/ultimate/the_omega_protocol",
            [new(11, "P1"), new(47, "P2"), new(85, "P3"), new(140, "P4"), new(172, "P5"), new(281, "P6")]),
        new(1238, "絕伊甸", "07-dt/ultimate/futures_rewritten",
            [new(1, "P1"), new(62, "P2"), new(137, "P3"), new(170, "P4"), new(225, "P5")]),
        new(1363, "絕妖星亂舞", "07-dt/ultimate/dancing_mad",
            [new(16, "P1"), new(80, "P2"), new(146, "P3"), new(313, "P4"), new(376, "P5"),
             new(472, "P5 狂暴"), new(485, "P1／P4 狂暴共通段"), new(489, "P2 狂暴"), new(493, "P3 狂暴"),
             new(498, "P3 狂暴・艾克斯迪司"), new(503, "P3 狂暴・卡奧斯"), new(508, "P4 狂暴")]),
    ]);

    [GeneratedRegex("^([0-9]+(?:\\.[0-9]+)?)\\s+\"((?:[^\"\\\\]|\\\\.)+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex CueLine();
    [GeneratedRegex("^([0-9]+(?:\\.[0-9]+)?)\\s+label\\s+\"", RegexOptions.CultureInvariant)]
    private static partial Regex BranchMarker();

    public static string ReadSource(XaiverUltimateEncounter encounter)
    {
        var file = encounter.SourcePath.Split('/')[^1];
        using var resource = typeof(XaiverUltimateTimelines).Assembly.GetManifestResourceStream($"Xaiver.Ultimate.{file}.txt")
            ?? throw new InvalidOperationException($"缺少內建時間軸資料：{file}");
        using var reader = new StreamReader(resource);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<XaiverUltimateSegment> ReadPhase(XaiverUltimateEncounter encounter, int phase)
    {
        if (phase < 0 || phase >= encounter.Phases.Count) throw new ArgumentOutOfRangeException(nameof(phase));
        var lines = ReadSource(encounter).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var start = encounter.Phases[phase].Line;
        var end = phase + 1 < encounter.Phases.Count ? encounter.Phases[phase + 1].Line : lines.Length + 1;
        var results = new List<XaiverUltimateSegment>();
        var rows = new List<XaiverUltimateCue>();
        void Flush()
        {
            if (rows.Count == 0) return;
            results.Add(new($"{encounter.Phases[phase].Name}・片段 {results.Count + 1}",
                rows[0].SourceSeconds, rows.ToArray()));
            rows.Clear();
        }

        for (var line = start; line < end && line <= lines.Length; line++)
        {
            var input = lines[line - 1].TrimStart();
            // Independent variant clocks and source labels must not be concatenated into a live pull.
            if (BranchMarker().IsMatch(input)) { Flush(); continue; }
            var match = CueLine().Match(input);
            if (!match.Success || !decimal.TryParse(match.Groups[1].Value,
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var time)) continue;
            var name = match.Groups[2].Value.Replace("\\\"", "\"", StringComparison.Ordinal).Trim();
            if (name.StartsWith("--", StringComparison.Ordinal) || name.Length == 0) continue;
            if (rows.Count >= 120 || rows.Count > 0 && (time < rows[^1].SourceSeconds || time - rows[^1].SourceSeconds > 60))
                Flush();
            rows.Add(new(line, time, name));
        }
        Flush();
        return results.ToArray();
    }

    public static XaiverTimelineDraft CreateDraft(XaiverUltimateEncounter encounter, XaiverUltimateSegment segment)
    {
        if (segment.Cues.Count == 0) throw new ArgumentException("片段沒有可用提示。", nameof(segment));
        var draft = XaiverTimelineDraft.NewOpener();
        draft.Root["title"] = $"{encounter.Name}｜{segment.Name}（練習參考）";
        draft.Root["Meta"]!["TerritoryId"] = encounter.Territory;
        draft.Root["durationSeconds"] = segment.Cues[^1].SourceSeconds - segment.SourceOrigin + 2;
        var events = new JsonArray();
        foreach (var cue in segment.Cues)
            events.Add(new JsonObject
            {
                ["id"] = $"cactbot-{encounter.Territory}-{cue.Line}",
                ["name"] = cue.Name,
                ["category"] = "manual",
                ["startSeconds"] = cue.SourceSeconds - segment.SourceOrigin,
                ["durationSeconds"] = 1,
            });
        draft.Root["events"] = events;
        draft.Root["xaiverUltimateSource"] = new JsonObject
        {
            ["commit"] = SourceCommit,
            ["path"] = encounter.SourcePath + ".txt",
            ["firstLine"] = segment.Cues[0].Line,
            ["originSeconds"] = segment.SourceOrigin,
            ["runtimeSync"] = false,
        };
        _ = draft.Validate();
        return draft;
    }
}
