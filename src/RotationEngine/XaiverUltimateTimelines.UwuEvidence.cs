using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Provenance for a source row, not a new live anchor or action.</summary>
public readonly record struct XaiverUwuSourceRow(uint Aid, uint Oid, string Actor, long CastMs,
    string SourceKind, string SourceStatus, string Recipient, string Witness, int? SourceOrdinal,
    decimal SourceSeconds);

public static partial class XaiverUltimateTimelines
{
    private static readonly Lazy<IReadOnlyDictionary<int, XaiverUwuSourceRow>> UwuSourceRows = new(ReadUwuSourceRows);

    private static IReadOnlyDictionary<int, XaiverUwuSourceRow> ReadUwuSourceRows()
    {
        using var stream = typeof(XaiverUltimateTimelines).Assembly
            .GetManifestResourceStream("Xaiver.Ultimate.UwuSourceAidMap.json")
            ?? throw new InvalidOperationException("缺少絕神兵已核對來源資料。");
        var root = JsonNode.Parse(stream)!.AsObject();
        if (root["Sources"]!["cactbotCommit"]!.GetValue<string>() != SourceCommit)
            throw new InvalidOperationException("絕神兵來源版本不一致。");
        var result = new Dictionary<int, XaiverUwuSourceRow>();
        foreach (var row in root["Rows"]!.AsArray().OfType<JsonObject>())
            foreach (var occurrence in row["PtlOccurrences"]!.AsArray().OfType<JsonObject>())
                result.Add(occurrence["Line"]!.GetValue<int>(),
                    new(row["Aid"]!.GetValue<uint>(), row["NpcBaseId"]!.GetValue<uint>(),
                        row["Source"]!.GetValue<string>(), row["CastLengthMs"]?.GetValue<long>() ?? 0,
                        occurrence["Kind"]!.GetValue<string>(), row["Status"]!.GetValue<string>(),
                        row["UseOrRecipient"]!.GetValue<string>(),
                        string.Join("；",row["FFLogsWitness"]!.AsArray().Select(n => n?.GetValue<string>())),
                        occurrence["ReferenceOccurrenceWithinPhase"]?.GetValue<int>(),
                        occurrence["SourceReferenceSeconds"]!.GetValue<decimal>()));
        return result;
    }

    public static XaiverUwuSourceRow? UwuSourceEvidence(XaiverTimelineDraft draft, XaiverUltimateBossTrackRow row)
    {
        if (!draft.IsFullUltimateReference || draft.Root["xaiverUltimateSource"] is not JsonObject origin ||
            XaiverTimelineDraft.Text(origin,"path") != "04-sb/ultimate/ultima_weapon_ultimate.txt" ||
            XaiverTimelineDraft.Text(origin,"commit") != SourceCommit ||
            !UwuSourceRows.Value.TryGetValue(row.SourceLine, out var evidence) ||
            row.SourceSeconds != evidence.SourceSeconds)
            return null;
        return evidence;
    }

    // Only two reviewed source rows have exact native ordinal evidence. They are
    // historical effect rows: the journal provides actual READBAR onset, NOT impact.
    // Never infer the source clock shift or promote an earlier/later branch.
    public static XaiverTimelineJournalEntry? UwuObservedReadbar(XaiverTimelineDraft draft,
        XaiverUltimateBossTrackRow row, XaiverTimelinePlayback playback)
    {
        if (UwuSourceEvidence(draft,row) is not { Aid:11143 } ||
            !playback.InProgress || playback.Plan is not { Territory:777, HasNativeUwuEventIntents:true } ||
            row.SourceLine is not (172 or 234))
            return null;
        var ordinal = row.SourceLine == 172 ? 1 : 2;
        var key = $"tankpurge-reference:{ordinal}";
        foreach(var evidence in playback.Journal.Snapshot())
            if (evidence.Key == key && evidence.Row == 11143 && evidence.State == XaiverTimelineJournalState.Synced &&
                evidence.PlannedAt >= 0 && evidence.ObservedAt >= evidence.PlannedAt)
                return evidence;
        return null;
    }
}
