using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

public enum XaiverUltimateBossCueKind { Mechanic, CastStart, ActionEffect, Dialogue }
public readonly record struct XaiverUltimateBossTrackRow(int EntryIndex, int SourceLine, string Name,
    XaiverUltimateBossCueKind Kind, double PhaseSeconds, double TimelineSeconds, decimal SourceSeconds,
    string SourceLabel, bool Enabled, string OriginalName, XaiverUltimateMechanicTags Tags);

public static partial class XaiverUltimateTimelines
{
    private readonly record struct SourceCue(string Name, decimal Seconds, XaiverUltimateBossCueKind Kind);
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<int, SourceCue>> SourceCueCache = new();

    /// <summary>Expose boss cues independently from player-scheduled skill nodes, including in existing saved drafts.</summary>
    public static IReadOnlyList<XaiverUltimateBossTrackRow> BossTrack(XaiverTimelineDraft draft, JsonObject phase)
    {
        if (draft.IsHighEndReference) return XaiverHighEndTimelines.BossTrack(draft,phase);
        if (!draft.IsFullUltimateReference || !XaiverTimelineDraft.Flag(phase, "IsPhaseAnchor") ||
            draft.Root["Entries"] is not JsonArray entries) return [];
        if (SourceEncounter(draft) is not { } encounter) return [];
        var path = encounter.SourcePath + ".txt";
        var key = XaiverTimelineDraft.Text(phase, "Guid");
        var start = XaiverTimelineDraft.Seconds(phase, "Time");
        if (key.Length == 0 || !double.IsFinite(start)) return [];

        var source = SourceCueCache.GetOrAdd(path, _ => ParseBossCueSources(encounter));
        var track = new List<XaiverUltimateBossTrackRow>();
        for (var index = 0; index < entries.Count; index++)
        {
            if (entries[index] is not JsonObject entry || entry["xaiverUltimateCue"] is not JsonObject cue ||
                !XaiverTimelineDraft.SameGuid(key, XaiverTimelineDraft.Text(entry, "StartAnchorGuid")) ||
                !int.TryParse(XaiverTimelineDraft.Text(cue, "line"), NumberStyles.None, CultureInfo.InvariantCulture, out var line) ||
                !source.TryGetValue(line, out var original)) continue;
            var offset = XaiverTimelineDraft.Seconds(entry, "Offset");
            var localized = Localized(encounter, line, original.Name);
            track.Add(new(index, line, localized.Name, original.Kind, offset, start + offset, original.Seconds,
                XaiverTimelineDraft.Text(cue, "sourceLabel"), XaiverTimelineDraft.Enabled(entry), original.Name, localized.Tags));
        }
        return track.OrderBy(row => double.IsFinite(row.PhaseSeconds) ? row.PhaseSeconds : double.MaxValue)
            .ThenBy(row => row.SourceLine).ToArray();
    }

    private static IReadOnlyDictionary<int, SourceCue> ParseBossCueSources(XaiverUltimateEncounter encounter)
    {
        var lines = ReadSource(encounter).Split('\n');
        var source = new Dictionary<int, SourceCue>();
        for (var i = 0; i < lines.Length; i++)
        {
            var text = lines[i].TrimStart();
            var match = CueLine().Match(text);
            if (!match.Success || !decimal.TryParse(match.Groups[1].Value,
                    NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds)) continue;
            var name = match.Groups[2].Value.Replace("\\\"", "\"", StringComparison.Ordinal).Trim();
            if (name.Length == 0 || name.StartsWith("--", StringComparison.Ordinal)) continue;
            var tail = text[match.Length..].TrimStart();
            var kind = tail.Split(' ', 2)[0] switch
            {
                "StartsUsing" or "StartsUsingExtra" => XaiverUltimateBossCueKind.CastStart,
                "Ability" or "AbilityExtra" => XaiverUltimateBossCueKind.ActionEffect,
                "NpcYell" => XaiverUltimateBossCueKind.Dialogue,
                _ => XaiverUltimateBossCueKind.Mechanic,
            };
            source[i + 1] = new(name, seconds, kind);
        }
        return source;
    }
}
