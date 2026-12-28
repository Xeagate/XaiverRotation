using System.Text.Json;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Offline conversion of bounded FF Logs event data to advisory PTL rows.</summary>
public static class XaiverFfLogsTimelineImport
{
    internal const string DraftSourceKind = "fflogs-full-fight";

    public readonly record struct Fight(int Id, long StartMs, long EndMs, string Name, IReadOnlyList<PhaseTransition>? Phases = null);
    public readonly record struct PhaseTransition(int Id, long ReportTimeMs);
    public readonly record struct Actor(int Id, string Name, string JobCode = "");
    public readonly record struct Cast(long ReportTimeMs, int SourceId, uint ActionId, string Name);
    public readonly record struct Row(long OffsetMs, uint ActionId, string Name);
    public readonly record struct SkillChoice(uint ActionId, string Name, int Count);
    public readonly record struct Mechanic(long ReportTimeMs, uint ActionId, string Name);
    public enum BossEventKind { CastStart, CastCompletion, ActionEffect, MappedCastStart, MappedJudgement }
    // Report actor IDs/instances are local to the report, never game NPC name IDs.
    public readonly record struct BossEvent(long ReportTimeMs, uint ActionId, string Name, BossEventKind Kind,
        int SourceId, int SourceInstance = 0, int TargetId = 0);
    public sealed record Report(IReadOnlyList<Fight> Fights, IReadOnlyList<Actor> Actors, IReadOnlyList<Cast> Casts, int Skipped, bool IsMappedExport = false, IReadOnlyList<Mechanic>? Mechanics = null,
        IReadOnlyList<BossEvent>? BossEvents = null);
    public sealed record Preview(XaiverTimelineDraft Draft, IReadOnlyList<Row> Rows, int AnchorCount = 0, int PhaseCount = 0);

    public static Report Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > XaiverTimelinePlan.MaxJsonChars)
            throw new FormatException("請貼上不超過 100 萬字元的 FF Logs 事件 JSON。");
        try
        {
            using var doc = JsonDocument.Parse(text.TrimStart('\uFEFF'), new JsonDocumentOptions { MaxDepth = 40 });
            var root = doc.RootElement;
            if (Label(Field(root, "$type"), "") == "LogsTimeline") return ReadMappedExport(root);
            var data = Field(root, "data");
            var report = Field(Field(data, "reportData"), "report");
            var wrappedV2 = report.ValueKind == JsonValueKind.Object;
            if (!wrappedV2) report = root;
            if (Field(root, "errors").ValueKind == JsonValueKind.Array && Field(root, "errors").GetArrayLength() > 0)
                throw new FormatException("FF Logs 回應含錯誤，請先重新取得完整事件。");

            var fightList = Field(report, "fights");
            var eventPage = Field(report, "events");
            var eventList = eventPage.ValueKind == JsonValueKind.Array ? eventPage : Field(eventPage, "data");
            var next = Field(eventPage.ValueKind == JsonValueKind.Array ? report : eventPage, "nextPageTimestamp");
            if (wrappedV2 && next.ValueKind == JsonValueKind.Undefined)
                throw new FormatException("FF Logs v2 請在查詢中一併取得 nextPageTimestamp，以確認事件已讀完。");
            if (next.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                throw new FormatException("事件仍有後續分頁；請先彙整分頁，或縮小查詢範圍後再匯入。");
            if (fightList.ValueKind != JsonValueKind.Array || eventList.ValueKind != JsonValueKind.Array)
                throw new FormatException("需要同一份 FF Logs 回應的 fights 與 events 資料，不能只貼戰報網址。");

            var fights = new List<Fight>();
            var fightIds = new HashSet<int>();
            foreach (var f in fightList.EnumerateArray())
            {
                if (!PositiveId(Field(f, "id"), out var id) || !Milliseconds(Field(f, "startTime"), out var start) ||
                    !Milliseconds(Field(f, "endTime"), out var end) || end <= start || end - start >= 3_600_000)
                    continue;
                if (!fightIds.Add(id)) throw new FormatException("戰鬥 ID 重複，無法判定正確的起點。");
                fights.Add(new(id, start, end, Label(Field(f, "name"), $"戰鬥 #{id}"), ReadPhases(Field(f, "phaseTransitions"), start, end)));
            }
            if (fights.Count == 0) throw new FormatException("找不到有效的戰鬥 ID、開始與結束毫秒。");

            var master = Field(report, "masterData");
            var actors = Names(Field(master, "actors"), "id", "name");
            var actorJobs = ActorJobs(Field(master, "actors"));
            foreach (var (id, job) in ActorJobs(Field(report, "friendlies"))) actorJobs.TryAdd(id, job);
            foreach (var type in new string[] { "friendlies", "enemies" })
                foreach (var (id, label) in Names(Field(report, type), "id", "name"))
                    actors.TryAdd(id, label);
            var names = Names(Field(master, "abilities"), "gameID", "name");
            var casts = new List<Cast>();
            var mechanics = new List<Mechanic>();
            var bossEvents = new List<BossEvent>();
            var enemies = Names(Field(report, "enemies"), "id", "name");
            var skipped = 0;
            foreach (var e in eventList.EnumerateArray())
            {
                var ability = Field(e, "ability");
                var idField = Field(e, "abilityGameID");
                if (idField.ValueKind == JsonValueKind.Undefined) idField = Field(ability, "guid");
                var type = Label(Field(e, "type"), "");
                if (type is not ("cast" or "begincast" or "actioneffect") || Field(e, "isFake").ValueKind is not
                        (JsonValueKind.False or JsonValueKind.Undefined) ||
                    !Milliseconds(Field(e, "timestamp"), out var at) ||
                    !PositiveId(Field(e, "sourceID"), out var actor) ||
                    idField.ValueKind != JsonValueKind.Number || !idField.TryGetUInt32(out var id) || id == 0)
                {
                    skipped++;
                    continue;
                }
                var label = Label(Field(ability, "name"),
                    id <= int.MaxValue && names.TryGetValue((int)id, out var a) ? a : $"技能 #{id}");
                var enemy = Field(e, "xaiverEnemy").ValueKind == JsonValueKind.True || enemies.ContainsKey(actor);
                if (enemy)
                {
                    PositiveId(Field(e, "sourceInstance"), out var sourceInstance);
                    PositiveId(Field(e, "targetID"), out var target);
                    bossEvents.Add(new(at, id, label, type == "begincast" ? BossEventKind.CastStart :
                        type == "cast" ? BossEventKind.CastCompletion : BossEventKind.ActionEffect, actor, sourceInstance, target));
                }
                // Only explicitly labelled effect records can be effect evidence. A completed
                // cast, damage tick, or timing guess is not an ActionEffect packet.
                if (type == "actioneffect") { skipped++; continue; }
                if (type == "begincast")
                {
                    if (enemy) mechanics.Add(new(at, id, label));
                    else skipped++;
                    continue;
                }
                casts.Add(new(at, actor, id, label));
                actors.TryAdd(actor, $"來源 #{actor}");
            }
            if (casts.Count == 0) throw new FormatException("找不到可匯入的完成施放事件（cast）。");
            return new(fights, actors.OrderBy(x => x.Key).Select(x => new Actor(x.Key, x.Value, actorJobs.GetValueOrDefault(x.Key, ""))).ToArray(),
                casts.OrderBy(x => x.ReportTimeMs).ToArray(), skipped, Mechanics: mechanics, BossEvents: bossEvents.Distinct().OrderBy(e => e.ReportTimeMs).ToArray());
        }
        catch (JsonException ex) { throw new FormatException("FF Logs JSON 格式不正確，或資料巢狀太深。", ex); }
    }

    private static Report ReadMappedExport(JsonElement root)
    {
        var gcds = Field(root, "gcds");
        var columns = Field(root, "columns");
        var usesByColumn = Field(root, "skillUses");
        if (!PositiveId(Field(root, "version"), out var version) || version != 1 ||
            !Milliseconds(Field(root, "lengthMs"), out var end) || end is <= 0 or >= 3_600_000 ||
            gcds.ValueKind != JsonValueKind.Array || columns.ValueKind != JsonValueKind.Array ||
            usesByColumn.ValueKind != JsonValueKind.Object)
            throw new FormatException("無法讀取這份 PR 參考編輯器的戰鬥紀錄，請以 LogsTimeline v1 格式儲存。");

        var casts = new List<Cast>();
        var unique = new HashSet<(long Time, uint Action)>();
        var usedColumns = new HashSet<string>(StringComparer.Ordinal);
        var skipped = 0;
        foreach (var gcd in gcds.EnumerateArray())
            Add(gcd, Field(gcd, "skillId"), Field(gcd, "skill"));
        foreach (var col in columns.EnumerateArray())
        {
            if (Label(Field(col, "kind"), "") != "ability") continue;
            var key = Label(Field(col, "id"), "");
            if (key.Length == 0) continue;
            if (!usedColumns.Add(key)) throw new FormatException("匯出檔的技能欄 ID 重複，無法判定對應技能。");
            var castsForColumn = Field(usesByColumn, key);
            if (castsForColumn.ValueKind == JsonValueKind.Array)
                foreach (var use in castsForColumn.EnumerateArray())
                    Add(use, Field(col, "skillId"), Field(col, "name"));
        }
        if (casts.Count == 0) throw new FormatException("匯出檔沒有帶有效技能 ID 的玩家時間軸事件。");
        // A mapped PR export has no reliable game actor/target identity. Preserve its
        // boss rows only as advisory alignment candidates: duration gives an estimated
        // cast start, while its end timestamp is a mapped judgement, not an effect packet.
        var bossEvents = new List<BossEvent>();
        if (Field(root, "events") is { ValueKind: JsonValueKind.Array } events)
            foreach (var e in events.EnumerateArray())
            {
                if (!Milliseconds(Field(e, "timeMs"), out var at) || at >= end ||
                    Field(e, "skillId") is not { ValueKind: JsonValueKind.Number } idField ||
                    !idField.TryGetUInt32(out var id) || id == 0) continue;
                var label = Label(Field(e, "skillName"), Label(Field(e, "text"), $"技能 #{id}"));
                bossEvents.Add(new(at, id, label, BossEventKind.MappedJudgement, 0));
                if (Milliseconds(Field(e, "durationMs"), out var duration) && duration > 0 && duration <= at)
                    bossEvents.Add(new(at - duration, id, label, BossEventKind.MappedCastStart, 0));
            }
        // The reference editor already maps casts to chosen player lanes before export;
        // neither boss events nor its global display offset represent those cast timestamps.
        return new([new(1, 0, end, Label(Field(root, "name"), "PR 戰鬥紀錄"))],
            [new(1, "匯出時已對應的玩家技能")], casts.OrderBy(c => c.ReportTimeMs).ToArray(), skipped, true, BossEvents: bossEvents.Distinct().OrderBy(e => e.ReportTimeMs).ToArray());

        void Add(JsonElement row, JsonElement skill, JsonElement label)
        {
            if (!Milliseconds(Field(row, "timeMs"), out var at) || at >= end ||
                skill.ValueKind != JsonValueKind.Number || !skill.TryGetUInt32(out var id) || id == 0 ||
                !unique.Add((at, id)))
            {
                skipped++;
                return;
            }
            casts.Add(new(at, 1, id, Label(label, $"技能 #{id}")));
        }
    }

    public static IReadOnlyList<Actor> ActorsFor(Report report, Fight fight)
    {
        var seen = report.Casts.Where(x => InFight(x, fight)).Select(x => x.SourceId).ToHashSet();
        return report.Actors.Where(x => seen.Contains(x.Id)).ToArray();
    }

    public static IReadOnlyList<SkillChoice> SkillsFor(Report report, int fightId, int sourceId)
    {
        var fight = report.Fights.FirstOrDefault(x => x.Id == fightId);
        if (fight.Id <= 0 || sourceId <= 0) return [];
        return report.Casts.Where(c => c.SourceId == sourceId && InFight(c, fight))
            .GroupBy(c => c.ActionId).Select(g => new SkillChoice(g.Key, g.First().Name, g.Count()))
            .OrderByDescending(s => s.Count).ThenBy(s => s.ActionId).ToArray();
    }

    public static Preview CreatePreview(Report report, int fightId, int sourceId, IReadOnlySet<uint>? actionFilter = null, Func<uint, string, string>? localName = null)
    {
        var fight = report.Fights.FirstOrDefault(x => x.Id == fightId);
        if (fight.Id <= 0 || sourceId <= 0) throw new FormatException("請選擇一場戰鬥與一個施放來源。");
        var rows = report.Casts.Where(c => c.SourceId == sourceId && InFight(c, fight) && (actionFilter is null || actionFilter.Contains(c.ActionId)))
            .OrderBy(c => c.ReportTimeMs)
            .Select(c => new Row(c.ReportTimeMs - fight.StartMs, c.ActionId, localName?.Invoke(c.ActionId, c.Name) ?? c.Name)).ToArray();
        if (rows.Length == 0) throw new FormatException("此來源在所選戰鬥期間沒有完成的施放事件。");

        var draft = XaiverTimelineDraft.NewPtl();
        draft.Root["xaiverFfLogsSource"] = new JsonObject { ["kind"] = DraftSourceKind, ["fightId"] = fight.Id, ["sourceId"] = sourceId };
        var anchors = (JsonArray)draft.Root["Anchors"]!;
        var entries = (JsonArray)draft.Root["Entries"]!;
        entries.Clear();
        ((JsonObject)draft.Root["Meta"]!)["Name"] = $"FF Logs 戰鬥 #{fight.Id} · 來源 #{sourceId}";
        ((JsonObject)anchors[^1]!)["Time"] = Math.Max(.001, (fight.EndMs - fight.StartMs) / 1000d);
        var indexed = new List<(long Ms, string Guid)> { (0, XaiverTimelineDraft.Text((JsonObject)anchors[0]!, "Guid")) };
        var mechanics = (report.Mechanics ?? []).Where(m => m.ReportTimeMs > fight.StartMs && m.ReportTimeMs < fight.EndMs)
            .GroupBy(m => m.ReportTimeMs).OrderBy(group => group.Key).Take(299).ToArray();
        var phases = fight.Phases ?? [];
        var phaseByTime = phases.ToDictionary(x => x.ReportTimeMs, x => x.Id);
        var mechanicsByTime = mechanics.ToDictionary(x => x.Key);
        var boundaries = mechanicsByTime.Keys.Concat(phaseByTime.Keys.Where(t => t > fight.StartMs))
            .Distinct().OrderBy(t => t).ToArray();
        if (boundaries.Length > 298) throw new FormatException("讀條與階段錨點超過 298 筆，未匯入不完整時間軸。");
        if (phaseByTime.TryGetValue(fight.StartMs, out var firstPhase))
        {
            var opening = (JsonObject)anchors[0]!;
            opening["Name"] = $"P{firstPhase}｜開戰";
            opening["xaiverFfLogsPhaseId"] = firstPhase;
        }
        foreach (var time in boundaries)
        {
            var at = time - fight.StartMs;
            var label = mechanicsByTime.TryGetValue(time, out var group)
                ? string.Join("／", group.Select(m => localName?.Invoke(m.ActionId, m.Name) ?? m.Name).Distinct(StringComparer.Ordinal)) : "";
            var isPhase = phaseByTime.TryGetValue(time, out var phaseId);
            if (isPhase) label = label.Length == 0 ? $"P{phaseId}｜階段開始" : $"P{phaseId}｜{label}";
            var anchor = XaiverTimelineDraft.NewAnchor(label[..Math.Min(label.Length, 100)], at / 1000d, "None");
            // Report timestamps are advisory. Do not turn them into live phase triggers.
            if (isPhase) anchor["xaiverFfLogsPhaseId"] = phaseId;
            if (group is not null)
                anchor["xaiverFfLogsMechanicActionIds"] = new JsonArray(group.Select(m=>m.ActionId).Distinct()
                    .Select(id=>(JsonNode?)JsonValue.Create(id)).ToArray());
            anchors.Insert(anchors.Count - 1, anchor);
            indexed.Add((at, XaiverTimelineDraft.Text(anchor, "Guid")));
        }
        foreach (var row in rows)
        {
            // Resolve each cast independently against its actual report timestamp.
            var index = indexed.FindLastIndex(a => a.Ms <= row.OffsetMs);
            if (index < 0) throw new FormatException("技能時間早於戰鬥開始。");
            var node = XaiverTimelineDraft.NewNode("action");
            node["Name"] = row.Name;
            node["Actions"] = new JsonArray(new JsonObject { ["Type"] = "enqueueskill", ["ActionId"] = row.ActionId });
            // New import: every entry contains just this one node, so IDs can be allocated
            // in order without rescanning all previous entries for each cast.
            node["Id"] = entries.Count + 1;
            entries.Add(new JsonObject
            {
                ["Guid"] = Guid.NewGuid().ToString(), ["Name"] = row.Name, ["StartAnchorGuid"] = indexed[index].Guid,
                ["Enabled"] = true, ["EntryGroup"] = node,
                ["Offset"] = (row.OffsetMs - indexed[index].Ms) / 1000d
            });
        }
        var validated = draft.Validate();
        if (validated.ExecutesOpener || validated.CueCount != rows.Length)
            throw new FormatException("匯入草稿未能保留所有技能提示；目前草稿未變更。");
        return new(draft, rows, mechanics.Length, phases.Count);
    }

    /// <summary>Explicitly convert selected own-player casts; previews are always advisory.</summary>
    public static (XaiverTimelineDraft Draft, int Count) CreateExecutableDraft(Preview preview, uint job, uint territory, Func<uint, bool> allowed)
    {
        if (XaiverRoleLab.Find(job).Row == 0 || territory == 0) throw new FormatException("需要明確的職業和副本。");
        var draft = XaiverTimelineDraft.Open(preview.Draft.Root.ToJsonString());
        var meta = (JsonObject)draft.Root["Meta"]!;
        meta["JobId"] = job;
        meta["TerritoryId"] = territory;
        var count = 0;
        foreach (var entry in ((JsonArray)draft.Root["Entries"]!).OfType<JsonObject>())
        {
            if (entry["EntryGroup"]?["Actions"] is not JsonArray actions || actions.Count != 1 ||
                actions[0] is not JsonObject action || XaiverTimelineDraft.Text(action, "Type") != "enqueueskill" ||
                action["ActionId"] is not JsonValue value || !value.TryGetValue<uint>(out var id) || !allowed(id)) continue;
            action["Type"] = "queueaction";
            action["JobId"] = job;
            count++;
        }
        var validated = draft.Validate();
        if (validated.CueCount != preview.Rows.Count || validated.Preview.Count(c => c.LiveSkill) != count || validated.ExecutesOpener)
            throw new FormatException("可執行時間軸未完整保留原紀錄，未變更草稿。");
        return (draft, count);
    }

    private static bool InFight(Cast cast, Fight fight) => cast.ReportTimeMs >= fight.StartMs && cast.ReportTimeMs < fight.EndMs;
    private static JsonElement Field(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) ? value : default;
    private static bool PositiveId(JsonElement value, out int id)
    {
        id = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out id) && id > 0;
    }
    private static bool Milliseconds(JsonElement value, out long at)
    {
        at = 0;
        if (value.ValueKind != JsonValueKind.Number) return false;
        if (value.TryGetInt64(out at)) return at >= 0;
        // GraphQL Float timestamps can serialize integral milliseconds with a decimal point.
        if (!value.TryGetDecimal(out var time) || time < 0 || time > long.MaxValue || time != decimal.Truncate(time))
            return false;
        at = (long)time;
        return true;
    }
    private static string Label(JsonElement value, string fallback) =>
        value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text &&
        !text.Any(char.IsControl) ? text[..Math.Min(text.Length, 100)] : fallback;
    private static IReadOnlyList<PhaseTransition> ReadPhases(JsonElement values, long start, long end)
    {
        if (values.ValueKind != JsonValueKind.Array) return [];
        var phases = new List<PhaseTransition>();
        var times = new HashSet<long>();
        foreach (var row in values.EnumerateArray())
        {
            if (!PositiveId(Field(row, "id"), out var id) ||
                !Milliseconds(Field(row, "startTime"), out var at) || at < start || at >= end ||
                !times.Add(at)) continue;
            phases.Add(new(id, at));
        }
        if (phases.Count > 299) throw new FormatException("階段資料過多，未匯入不完整時間軸。");
        return phases.OrderBy(p => p.ReportTimeMs).ToArray();
    }

    private static Dictionary<int, string> ActorJobs(JsonElement values)
    {
        var jobs = new Dictionary<int, string>();
        if (values.ValueKind == JsonValueKind.Array)
            foreach (var row in values.EnumerateArray())
            {
                if (!PositiveId(Field(row, "id"), out var id)) continue;
                var type = Label(Field(row, "type"), "");
                if (type.Equals("NPC", StringComparison.OrdinalIgnoreCase) ||
                    type.Equals("Pet", StringComparison.OrdinalIgnoreCase)) continue;
                var key = Label(Field(row, "subType"), type);
                var normalized = new string(key.Where(char.IsLetter).ToArray()).ToUpperInvariant();
                var code = normalized switch
                {
                    "PALADIN" or "PLD" => "PLD", "WARRIOR" or "WAR" => "WAR",
                    "DARKKNIGHT" or "DRK" => "DRK", "GUNBREAKER" or "GNB" => "GNB",
                    "WHITEMAGE" or "WHM" => "WHM", "SCHOLAR" or "SCH" => "SCH",
                    "ASTROLOGIAN" or "AST" => "AST", "SAGE" or "SGE" => "SGE",
                    "MONK" or "MNK" => "MNK", "DRAGOON" or "DRG" => "DRG",
                    "NINJA" or "NIN" => "NIN", "SAMURAI" or "SAM" => "SAM",
                    "REAPER" or "RPR" => "RPR", "VIPER" or "VPR" => "VPR",
                    "BARD" or "BRD" => "BRD", "MACHINIST" or "MCH" => "MCH",
                    "DANCER" or "DNC" => "DNC", "BLACKMAGE" or "BLM" => "BLM",
                    "SUMMONER" or "SMN" => "SMN", "REDMAGE" or "RDM" => "RDM",
                    "PICTOMANCER" or "PCT" => "PCT", "BLUEMAGE" or "BLU" => "BLU",
                    "BEASTMASTER" or "BST" => "BST", _ => ""
                };
                if (code.Length != 0) jobs.TryAdd(id, code);
            }
        return jobs;
    }

    private static Dictionary<int, string> Names(JsonElement values, string idKey, string nameKey)
    {
        var names = new Dictionary<int, string>();
        if (values.ValueKind == JsonValueKind.Array)
            foreach (var row in values.EnumerateArray())
                if (PositiveId(Field(row, idKey), out var id) &&
                    Label(Field(row, nameKey), "") is { Length: > 0 } name) names.TryAdd(id, name);
        return names;
    }
}
