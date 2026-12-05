using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XaiverRotation.Engine;

/// <summary>Imports only inert, absolute-time text rows. No patterns or extensions are executed.</summary>
public static class XaiverStaticTimelineImport
{
    private static readonly Regex Line = new(
        "^\\s*(?<seconds>[0-9]+(?:\\.[0-9]+)?)\\s+\"(?<label>[^\"\\r\\n]{1,140})\"\\s*(?:#.*)?$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static (XaiverTimelineDraft Draft, int Imported, int Skipped) Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > XaiverTimelinePlan.MaxJsonChars)
            throw new FormatException("請貼上不超過 100 萬字元的時間軸文字。");
        var rows = new List<(int AtMs, string Label)>();
        var skipped = 0;
        using var input = new StringReader(text.TrimStart('\uFEFF'));
        while (input.ReadLine() is { } row)
        {
            var line = row.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var m = line.Length <= 512 ? Line.Match(line) : Match.Empty;
            if (!m.Success || !double.TryParse(m.Groups["seconds"].Value, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var at) || at < 0 || at > 3599 ||
                m.Groups["label"].Value.Trim() is not { Length: > 0 } name || name.Equals("--sync--", StringComparison.OrdinalIgnoreCase))
            { skipped++; continue; }
            if (rows.Count == 300)
                throw new FormatException("一次最多匯入 300 筆固定時間提示，請先分割文字。");
            rows.Add((XaiverTimelineRuler.ExactOffsetMs(at), name));
        }
        if (rows.Count == 0) throw new FormatException("沒有可匯入的固定時間提示；需使用「秒數 \"名稱\"」格式。");

        var draft = XaiverTimelineDraft.NewPtl();
        var anchors = (JsonArray)draft.Root["Anchors"]!;
        var entries = (JsonArray)draft.Root["Entries"]!;
        entries.Clear();
        ((JsonObject)draft.Root["Meta"]!)["Name"] = "匯入的固定時間提示";
        ((JsonObject)anchors[^1]!)["Time"] = Math.Max(1, rows.Max(x => x.AtMs) / 1000d + 1);
        var start = XaiverTimelineDraft.Text((JsonObject)anchors[0]!, "Guid");
        foreach (var (atMs, label) in rows.OrderBy(x => x.AtMs))
        {
            var action = XaiverTimelineDraft.NewNode("action");
            ((JsonObject)((JsonArray)action["Actions"]!)[0]!)["Message"] = label;
            draft.AddEntry(start, label, action);
            ((JsonObject)entries[^1]!)["Offset"] = atMs / 1000d;
        }
        draft.Validate();
        return (draft, rows.Count, skipped);
    }
}
