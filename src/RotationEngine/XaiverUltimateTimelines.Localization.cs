using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

[Flags]
public enum XaiverUltimateMechanicTags { None = 0, Tankbuster = 1, Raidwide = 2, Area = 4, Enrage = 8 }

public static partial class XaiverUltimateTimelines
{
    private readonly record struct CueLocalization(string Name, XaiverUltimateMechanicTags Tags);
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<int, CueLocalization>> LocalizationCache = new();

    private static CueLocalization Localized(XaiverUltimateEncounter encounter, int line, string original)
    {
        var rows = LocalizationCache.GetOrAdd(encounter.SourcePath, _ =>
        {
            var file = encounter.SourcePath.Split('/')[^1];
            using var stream = typeof(XaiverUltimateTimelines).Assembly.GetManifestResourceStream(
                $"Xaiver.Ultimate.{file}.zh-TW.tsv") ?? throw new InvalidOperationException($"缺少內建機制翻譯：{file}");
            using var reader = new StreamReader(stream);
            var result = new Dictionary<int, CueLocalization>();
            while (reader.ReadLine() is { } row)
            {
                var columns = row.Split('\t');
                if (columns.Length != 3 || string.IsNullOrWhiteSpace(columns[1]) ||
                    !int.TryParse(columns[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                    throw new InvalidDataException($"機制翻譯格式錯誤：{file}");
                var tags = XaiverUltimateMechanicTags.None;
                foreach (var code in columns[2])
                    tags |= code switch
                    {
                        'T' => XaiverUltimateMechanicTags.Tankbuster,
                        'R' => XaiverUltimateMechanicTags.Raidwide,
                        'A' => XaiverUltimateMechanicTags.Area,
                        'E' => XaiverUltimateMechanicTags.Enrage,
                        '-' => XaiverUltimateMechanicTags.None,
                        _ => throw new InvalidDataException($"未知機制分類：{file}：{number}"),
                    };
                result.Add(number, new(columns[1], tags));
            }
            return result;
        });
        return rows.TryGetValue(line, out var entry) ? entry : new(original, XaiverUltimateMechanicTags.None);
    }

    private static XaiverUltimateEncounter? SourceEncounter(XaiverTimelineDraft draft)
    {
        if (!draft.IsFullUltimateReference) return null;
        var source = draft.Root["xaiverUltimateSource"] as JsonObject;
        var path = XaiverTimelineDraft.Text(source, "path");
        return XaiverTimelineDraft.Text(source, "commit") == SourceCommit
            ? Encounters.FirstOrDefault(e => e.SourcePath + ".txt" == path) : null;
    }

    /// <summary>Translate old stock titles visually without overwriting a saved custom title.</summary>
    public static string DisplayEntryName(XaiverTimelineDraft draft, JsonObject? entry)
    {
        var title = XaiverTimelineDraft.Text(entry, "Name");
        if (entry?["xaiverUltimateCue"] is not JsonObject cue || SourceEncounter(draft) is not { } encounter ||
            !int.TryParse(XaiverTimelineDraft.Text(cue, "line"), NumberStyles.None, CultureInfo.InvariantCulture, out var line))
            return title;
        var source = SourceCueCache.GetOrAdd(encounter.SourcePath + ".txt", _ => ParseBossCueSources(encounter));
        return source.TryGetValue(line, out var original) && title == original.Name
            ? Localized(encounter, line, title).Name : title;
    }
}
