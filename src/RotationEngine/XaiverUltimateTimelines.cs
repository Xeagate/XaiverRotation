using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XaiverRotation.Engine;

public sealed record XaiverUltimateEncounter(uint Territory, string Name, string SourcePath,
    IReadOnlyList<XaiverUltimatePhase> Phases);
public sealed record XaiverUltimatePhase(int Line, string Name);
public sealed record XaiverUltimateEditablePhase(string Name, IReadOnlyList<int> SourcePhases);
public sealed record XaiverUltimateCue(int Line, decimal SourceSeconds, string Name);
public sealed record XaiverUltimateSegment(string Name, decimal SourceOrigin, IReadOnlyList<XaiverUltimateCue> Cues, string? SourceLabel = null);

/// <summary>Source-clock rehearsal notes, not a cactbot sync/jump playback interpreter.</summary>
public static partial class XaiverUltimateTimelines
{
    public const string FullReferenceKind = "full-reference";
    public const string SourceCommit = "82629dcfad4850e46f23bb352986f97c2aa1dd30";

    public static IReadOnlyList<XaiverUltimateEncounter> Encounters { get; } = Array.AsReadOnly<XaiverUltimateEncounter>(
    [
        new(733, "絕巴哈姆特", "04-sb/ultimate/unending_coil_ultimate",
            [new(9, "P1 雙塔尼亞"), new(58, "P2 奈爾"), new(286, "P3 巴哈姆特"), new(398, "P4 雙子階段"), new(535, "P5 黃金巴哈姆特")]),
        new(777, "絕神兵", "04-sb/ultimate/ultima_weapon_ultimate",
            [new(16, "迦樓羅"), new(57, "伊弗利特"), new(104, "泰坦"), new(157, "轉場"),
             new(169, "究極神兵：開場"), new(177, "究極神兵：追擊之究極幻想"), new(211, "究極神兵：爆擊之究極幻想"),
             new(252, "究極神兵：亂擊之究極幻想"), new(286, "蠻神終幕・迦樓羅（分支）"),
             new(297, "蠻神終幕・伊弗利特（分支）"), new(305, "蠻神終幕・泰坦（分支）"), new(315, "狂暴")]),
        new(887, "絕亞歷山大", "05-shb/ultimate/the_epic_of_alexander",
            [new(8, "P1"), new(48, "P1 → P2"), new(69, "P2"), new(101, "P2 → P3"), new(116, "P3 第一段"),
             new(137, "P3 第二段"), new(165, "P3 → P4"), new(175, "P4 第一段"), new(199, "P4 第二段"), new(226, "P4 第三段")]),
        new(968, "絕龍詩", "06-ew/ultimate/dragonsongs_reprise_ultimate",
            [new(14, "P1"), new(51, "P1.5"), new(69, "P2"), new(147, "P3"), new(183, "P4"),
             new(205, "P4.5（含回跳分支）"), new(227, "P5"), new(300, "P6"), new(369, "P6.5・眼睛（替代分支）"), new(379, "P7")]),
        new(1122, "絕歐米茄", "06-ew/ultimate/the_omega_protocol",
            [new(11, "P1"), new(47, "P2"), new(85, "P3"), new(140, "P4"), new(172, "P5"), new(281, "P6")]),
        new(1238, "絕伊甸", "07-dt/ultimate/futures_rewritten",
            [new(1, "P1"), new(62, "P2"), new(117, "P2 → P3・小怪階段"), new(137, "P3"), new(170, "P4"), new(225, "P5")]),
        new(1363, "絕妖星亂舞", "07-dt/ultimate/dancing_mad",
            [new(16, "P1"), new(80, "P2"), new(146, "P3"), new(313, "P4"), new(376, "P5"),
             new(472, "P5 狂暴"), new(485, "P1／P4 狂暴共通段"), new(489, "P2 狂暴"), new(493, "P3 狂暴"),
             new(498, "P3 狂暴・艾克斯迪司"), new(503, "P3 狂暴・卡奧斯"), new(508, "P4 狂暴")]),
    ]);

    [GeneratedRegex("^([0-9]+(?:\\.[0-9]+)?)\\s+\"((?:[^\"\\\\]|\\\\.)+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex CueLine();
    [GeneratedRegex("^([0-9]+(?:\\.[0-9]+)?)\\s+label\\s+\"([^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex BranchMarker();

    public static byte DutyLevel(uint territory) => territory switch
    {
        733 or 777 => 70, 887 => 80, 968 or 1122 => 90, 1238 or 1363 => 100,
        _ => 0,
    };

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
        string? sourceLabel = null;
        void Flush()
        {
            if (rows.Count == 0) return;
            results.Add(new($"{encounter.Phases[phase].Name}・片段 {results.Count + 1}",
                rows[0].SourceSeconds, rows.ToArray(), sourceLabel));
            rows.Clear();
        }

        for (var line = start; line < end && line <= lines.Length; line++)
        {
            var input = lines[line - 1].TrimStart();
            // Independent variant clocks and source labels must not be concatenated into a live pull.
            var marker = BranchMarker().Match(input);
            if (marker.Success) { Flush(); sourceLabel = marker.Groups[1].Value; continue; }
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

    // Keep source blocks for timing/provenance, but expose only actual fight phases.
    public static IReadOnlyList<XaiverUltimateEditablePhase> EditablePhases(XaiverUltimateEncounter encounter) =>
        encounter.Territory switch
        {
            777 => [new("P1 迦樓羅", [0]), new("P2 伊弗利特", [1]), new("P3 泰坦", [2]),
                new("P4 究極神兵", [3, 4, 5, 6, 7, 8, 9, 10, 11])],
            887 => [new("P1", [0, 1]), new("P2", [2, 3]), new("P3", [4, 5, 6]), new("P4", [7, 8, 9])],
            968 => [new("P1", [0, 1]), new("P2", [2]), new("P3", [3]), new("P4", [4, 5]),
                new("P5", [6]), new("P6", [7, 8]), new("P7", [9])],
            1238 => [new("P1", [0]), new("P2（含小怪階段）", [1, 2]), new("P3", [3]), new("P4", [4]), new("P5", [5])],
            1363 => [new("P1", [0, 6]), new("P2", [1, 7]), new("P3", [2, 8, 9, 10]),
                new("P4", [3, 11]), new("P5", [4, 5])],
            _ => encounter.Phases.Select((phase, index) => new XaiverUltimateEditablePhase(phase.Name, [index])).ToArray(),
        };

    public static int? EditablePhaseAnchorIndex(XaiverTimelineDraft draft, XaiverUltimateEncounter encounter, int phase)
    {
        var phases = EditablePhases(encounter);
        if (phase < 0 || phase >= phases.Count || !draft.IsFullUltimateReference ||
            XaiverTimelineDraft.Text(draft.Root["xaiverUltimateSource"] as JsonObject, "path") != encounter.SourcePath + ".txt" ||
            draft.Root["Anchors"] is not JsonArray anchors) return null;
        // The first source line remains stable across saved layouts and renamed/reordered anchors.
        var line = encounter.Phases[phases[phase].SourcePhases[0]].Line;
        for (var i = 0; i < anchors.Count; i++)
            if (anchors[i] is JsonObject candidate && XaiverTimelineDraft.Flag(candidate, "IsPhaseAnchor") &&
                XaiverTimelineDraft.Seconds(candidate, "xaiverSourceLine") == line) return i;
        return null;
    }

    // Exact original PTL source rows, not runtime timestamps. These rows only
    // locate the existing editor action group; the native event observer owns execution.
    public static IReadOnlyList<int> BuiltInPartyCueLines(uint territory) => territory switch
    {
        733 => [321,336,355,371],
        777 => [172,234], // third original cue at 275 remains reference-only
        1122 => [106],
        968 => [19], // first P1 only; other 34/40/42/47 reference-only
        887 => [12], // second 32 and enrage 46 remain reference-only
        1238 => [41], // first P1 Burnished Glory; second line51 and enrage remain reference-only
        _ => [],
    };

    public static string BuiltInPartyGuidance() => string.Join("；",Encounters.Select(e=>(Encounter:e,Spec:XaiverPartyRaidwideSpec.For(e.Territory)))
        .Where(x=>x.Spec.HasValue).Select(x=>
        {
            var s=x.Spec!.Value;
            return $"{x.Encounter.Name} P{s.Phase} {s.Label} {s.Action}（{s.CastMs/1000}秒、{s.SyncLevel}級、"+
                (s.MaxOrdinal==1?"第1次":$"第1–{s.MaxOrdinal}次")+"）";
        }));

    /// <summary>One editable PTL per duty. The ruler is a reference layout, never a live pull clock.</summary>
    public static XaiverTimelineDraft CreateFullDraft(XaiverUltimateEncounter encounter) => CreateFullDraftCore(encounter,true,true);

    // Used for source integrity comparisons and legacy reference reconstruction.
    // No validation recursion and no typed rows inserted here.
    internal static XaiverTimelineDraft CreateFullDraftReferenceLayout(XaiverUltimateEncounter encounter) => CreateFullDraftCore(encounter,false,false);

    private static XaiverTimelineDraft CreateFullDraftCore(XaiverUltimateEncounter encounter,bool includeTyped,bool validate)
    {
        var draft = XaiverTimelineDraft.NewPtl();
        var meta = draft.Root["Meta"]!.AsObject();
        meta["Name"] = $"{encounter.Name}｜完整時間軸";
        meta["TerritoryId"] = encounter.Territory;
        var anchors = new JsonArray();
        var entries = new JsonArray();
        draft.Root["Anchors"] = anchors;
        draft.Root["Entries"] = entries;
        draft.Root["xaiverUltimateSource"] = new JsonObject
        {
            ["kind"] = FullReferenceKind,
            ["commit"] = SourceCommit,
            ["path"] = encounter.SourcePath + ".txt",
            ["runtimeSync"] = false,
        };

        // Detach jumps, loops and variants from the combat clock. Compact gaps
        // only between independent segments; never alter intervals within one.
        decimal cursor = 0;
        decimal? preceding = null;
        var editable = EditablePhases(encounter);
        for (var phase = 0; phase < editable.Count; phase++)
        {
            var definition = editable[phase];
            var pieces = definition.SourcePhases.SelectMany(source => ReadPhase(encounter, source)
                .Select(piece => (SourcePhase: encounter.Phases[source], Piece: piece))).ToArray();
            var firstCue = pieces.FirstOrDefault().Piece?.SourceOrigin;
            var at = phase == 0 ? 0 : cursor + BoundaryGap(preceding, firstCue);
            var title = $"Phase｜{definition.Name}";
            var anchor = XaiverTimelineDraft.NewAnchor(title, (double)at, phase == 0 ? "InCombat" : "None");
            anchor["IsPhaseAnchor"] = true;
            anchor["xaiverUltimatePhase"] = phase + 1;
            anchor["xaiverSourceLine"] = encounter.Phases[definition.SourcePhases[0]].Line;
            anchors.Add(anchor);
            var anchorId = XaiverTimelineDraft.Text(anchor, "Guid");
            cursor = at;
            for (var i = 0; i < pieces.Length; i++)
            {
                var (sourcePhase, piece) = pieces[i];
                var pieceStart = i == 0 ? at : cursor + BoundaryGap(preceding, piece.SourceOrigin);
                if (phase == 0 && i == 0 && piece.SourceOrigin is > 0 and <= 30)
                    pieceStart += piece.SourceOrigin;
                foreach (var cue in piece.Cues)
                {
                    var localizedName = Localized(encounter, cue.Line, cue.Name).Name;
                    var entry = new JsonObject
                    {
                        ["Guid"] = Guid.NewGuid().ToString(),
                        ["Name"] = localizedName,
                        ["StartAnchorGuid"] = anchorId,
                        ["Offset"] = pieceStart - at + cue.SourceSeconds - piece.SourceOrigin,
                        ["Enabled"] = true,
                        ["EntryGroup"] = new JsonObject
                        {
                            ["Type"] = "action", ["Name"] = "顯示提示", ["Enabled"] = true,
                            ["Actions"] = new JsonArray(new JsonObject
                            {
                                ["Type"] = "showhint", ["Message"] = localizedName,
                            }),
                        },
                        ["xaiverUltimateCue"] = new JsonObject
                        {
                            ["line"] = cue.Line, ["sourceSeconds"] = cue.SourceSeconds,
                            ["segment"] = i + 1, ["sourceLabel"] = piece.SourceLabel,
                            ["sourcePhase"] = sourcePhase.Name,
                        },
                    };
                    if(includeTyped)
                    {
                        var lines=BuiltInPartyCueLines(encounter.Territory);
                        var ordinal=Enumerable.Range(0,lines.Count).FirstOrDefault(index=>lines[index]==cue.Line,-1)+1;
                        if(ordinal!=0)
                        {
                            var action=new JsonObject();
                            XaiverTimelineDraft.ConfigurePartyMitigation(action,ordinal,encounter.Territory);
                            ((JsonArray)entry["EntryGroup"]!["Actions"]!).Add(action);
                        }
                    }
                    entries.Add(entry);
                }
                preceding = piece.Cues[^1].SourceSeconds;
                cursor = pieceStart + preceding.Value - piece.SourceOrigin;
            }
            if (pieces.Length == 0) preceding = null;
        }
        var finish = XaiverTimelineDraft.NewAnchor("結束", (double)(cursor + 2), "None");
        finish["IsEndAnchor"] = true;
        anchors.Add(finish);
        if(validate)_ = draft.Validate();
        return draft;
    }

    /// <summary>Copy only explicitly scheduled player skill cues for one Phase into a
    /// separately scoped, read-only sync test. Never treat compressed boss-reference offsets
    /// or jump/branch rules as an executable full encounter.</summary>
    public static XaiverTimelineDraft CreatePhaseSyncTest(XaiverTimelineDraft source, int anchorIndex, uint job)
    {
        if (source.IsHighEndReference || !source.IsFullUltimateReference || XaiverRoleLab.Find(job).Row == 0 ||
            source.Root["Anchors"] is not JsonArray anchors || anchorIndex < 0 || anchorIndex + 1 >= anchors.Count ||
            anchors[anchorIndex] is not JsonObject phase || !XaiverTimelineDraft.Flag(phase, "IsPhaseAnchor") ||
            !XaiverTimelineDraft.Enabled(phase) || source.Root["Entries"] is not JsonArray oldEntries)
            throw new FormatException("請選擇有效的完整絕本 Phase 與戰鬥職業。");
        var meta = source.Root["Meta"] as JsonObject;
        if (!uint.TryParse(XaiverTimelineDraft.Text(meta, "TerritoryId"), out var territory) ||
            !Encounters.Any(e => e.Territory == territory))
            throw new FormatException("找不到這個 Phase 的絕本區域。");
        var sync = phase["Sync"] as JsonObject;
        var type = XaiverTimelineDraft.Text(sync, "Type");
        var start = XaiverTimelineDraft.Seconds(phase, "Time");
        // Require positive evidence for later phases rather than using the reference clock.
        bool inCombat = anchorIndex == 0 && start == 0 && type.Equals("InCombat", StringComparison.OrdinalIgnoreCase);
        bool castStart = type.Equals("CastStart", StringComparison.OrdinalIgnoreCase);
        if (!inCombat && !castStart)
            throw new FormatException("非開場 Phase 請先在錨點屬性設定開始讀條與正確技能 ID。");

        var test = XaiverTimelineDraft.NewPtl();
        test.Root["Meta"]!["Name"] = $"{XaiverTimelineDraft.Text(meta, "Name")}｜{XaiverTimelineDraft.Text(phase, "Name")} 實戰提示測試";
        test.Root["Meta"]!["JobId"] = job;
        test.Root["Meta"]!["TerritoryId"] = territory;
        var first = XaiverTimelineDraft.NewAnchor("進入戰鬥", 0, "InCombat");
        var testAnchor = first;
        var testAnchors = new JsonArray(first);
        if (castStart)
        {
            testAnchor = XaiverTimelineDraft.NewAnchor(XaiverTimelineDraft.Text(phase, "Name"), 1, "CastStart");
            var rule = new JsonObject { ["Type"] = "CastStart" };
            // Carry only explicitly selected identity, not a source jump or bounded
            // window based on the synthetic reference clock.
            foreach (var key in new[] { "ActionId", "Regex", "NpcNameId" })
                if (sync?[key] is { } value) rule[key] = value.DeepClone();
            if (!rule.ContainsKey("ActionId") && !rule.ContainsKey("Regex") && sync?["Params"] is JsonObject parameters)
                foreach (var key in new[] { "ActionId", "Regex", "NpcNameId" })
                    if (parameters[key] is { } value) rule[key] = value.DeepClone();
            testAnchor["Sync"] = rule;
            testAnchors.Add(testAnchor);
        }
        var entries = new JsonArray();
        var max = 0d;
        foreach (var entry in oldEntries.OfType<JsonObject>())
        {
            if (!XaiverTimelineDraft.Enabled(entry) ||
                !XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(entry, "StartAnchorGuid"), XaiverTimelineDraft.Text(phase, "Guid")) ||
                (entry["EntryGroup"] ?? entry["EntryGroupDef"]) is not JsonObject group ||
                !XaiverTimelineDraft.Enabled(group) ||
                group["Actions"] is not JsonArray actions) continue;
            // Only typed direct user skills for this job. Do not include a boss's
            // action, legacy settings or other job actions as a player schedule.
            var selected = new JsonArray();
            foreach (var action in actions.OfType<JsonObject>())
            {
                if (!XaiverTimelineDraft.Enabled(action) ||
                    XaiverTimelineDraft.Text(action, "Type").ToLowerInvariant() is not ("forceskill" or "queueskill" or "enqueueskill") ||
                    !uint.TryParse(XaiverTimelineDraft.Text(action, "JobId"), out var owner) || owner != job ||
                    !uint.TryParse(XaiverTimelineDraft.Text(action, "ActionId"), out var id) || id == 0) continue;
                selected.Add(action.DeepClone());
            }
            if (selected.Count == 0) continue;
            var offset = XaiverTimelineDraft.Seconds(entry, "Offset");
            if (!double.IsFinite(offset) || offset < 0 || offset >= 3597)
                throw new FormatException("技能偏移時間無效，請先修正。");
            max = Math.Max(max, offset);
            entries.Add(new JsonObject
            {
                ["Guid"] = Guid.NewGuid().ToString(), ["Name"] = XaiverTimelineDraft.Text(entry, "Name"),
                ["StartAnchorGuid"] = XaiverTimelineDraft.Text(testAnchor, "Guid"), ["Offset"] = offset,
                ["EntryGroup"] = new JsonObject { ["Type"] = "action", ["Actions"] = selected },
            });
        }
        if (entries.Count == 0) throw new FormatException("所選 Phase 尚無目前職業的直接技能項目。請先新增技能並確認時間偏移。");
        var end = XaiverTimelineDraft.NewAnchor("結束", (castStart ? 1 : 0) + max + 2, "None");
        end["IsEndAnchor"] = true;
        testAnchors.Add(end);
        test.Root["Anchors"] = testAnchors;
        test.Root["Entries"] = entries;
        var plan = test.Validate();
        if (!plan.CanArm || plan.ExecutesOpener || plan.Preview.Any(cue => cue.ActionId == 0))
            throw new FormatException("測試副本驗證失敗，原時間軸未更動。");
        return test;
    }

    public static bool CanSaveUcobDummyCopy(XaiverTimelineDraft source) =>
        source.IsFullUltimateReference && source.Root["Meta"] is JsonObject meta &&
        XaiverTimelineDraft.Text(meta, "TerritoryId") == "733" &&
        XaiverTimelineDraft.Text(source.Root["xaiverUltimateSource"] as JsonObject, "path") ==
            Encounters[0].SourcePath + ".txt";

    /// <summary>Re-use the nominal editor clock as a practice clock, never as verified boss sync.
    /// A new document contains no map restrictions, native actions, imported commands or settings.</summary>
    public static XaiverTimelineDraft CreateUcobDummyCopy(XaiverTimelineDraft source)
    {
        if (!CanSaveUcobDummyCopy(source) || source.Root["Anchors"] is not JsonArray originalAnchors ||
            source.Root["Entries"] is not JsonArray originalEntries)
            throw new FormatException("請先開啟完整的絕巴哈姆特參考時間軸。");
        _ = source.Validate();

        var copy = XaiverTimelineDraft.NewPtl();
        copy.Root["Meta"]!["Name"] = "絕巴哈姆特｜木人測試・相對時間";
        var first = XaiverTimelineDraft.NewAnchor("木人進戰（相對時間起點）", 0, "InCombat");
        var firstKey = XaiverTimelineDraft.Text(first, "Guid");
        var map = originalAnchors.OfType<JsonObject>().Where(a => XaiverTimelineDraft.Enabled(a) &&
            !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor") && !XaiverTimelineDraft.Flag(a, "IsCommentAnchor") &&
            !XaiverTimelineDraft.Flag(a, "IsEndAnchor")).ToArray();
        var entries = new JsonArray();
        double last = 0;
        foreach (var entry in originalEntries.OfType<JsonObject>())
        {
            if (!XaiverTimelineDraft.Enabled(entry)) continue;
            var anchor = map.FirstOrDefault(a => XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(a, "Guid"),
                XaiverTimelineDraft.Text(entry, "StartAnchorGuid")));
            if (anchor is null) continue;
            var at = XaiverTimelineDraft.Seconds(anchor, "Time") + XaiverTimelineDraft.Seconds(entry, "Offset");
            if (!double.IsFinite(at) || at < 0 || at >= 3598) throw new FormatException("木人提示超出可用時間。");
            var name = XaiverTimelineDraft.Text(entry, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            var group = (entry["EntryGroup"] ?? entry["EntryGroupDef"]) as JsonObject;
            if (group is null || !XaiverTimelineDraft.Enabled(group)) continue;
            var actions = new JsonArray(new JsonObject { ["Type"] = "showhint", ["Message"] = name });
            if (group["Actions"] is JsonArray originalActions)
                foreach (var action in originalActions.OfType<JsonObject>())
                {
                    if (!XaiverTimelineDraft.Enabled(action)) continue;
                    var kind = XaiverTimelineDraft.Text(action, "Type").ToLowerInvariant();
                    if (kind == "hudvisible")
                    {
                        var value = action["Visible"];
                        if (value is null || value is JsonValue flag && flag.TryGetValue<bool>(out _))
                            actions.Add(new JsonObject { ["Type"] = "hudvisible", ["Visible"] = value?.DeepClone() ?? JsonValue.Create(true) });
                        continue;
                    }
                    if (kind is not ("skillhint" or "queueskill" or "enqueueskill" or "forceskill") ||
                        !uint.TryParse(XaiverTimelineDraft.Text(action, "JobId"), out uint job) ||
                        XaiverRoleLab.Find(job).Row == 0 ||
                        !uint.TryParse(XaiverTimelineDraft.Text(action, "ActionId"), out uint row) ||
                        row is 0 or >= 1_000_000) continue;
                    var skillName = XaiverTimelineDraft.Text(action, "Name");
                    actions.Add(XaiverTimelineDraft.NewSkillHint(job, row, string.IsNullOrWhiteSpace(skillName) ? $"技能 #{row}" : skillName));
                }
            entries.Add(new JsonObject
            {
                ["Guid"] = Guid.NewGuid().ToString(), ["Name"] = name, ["StartAnchorGuid"] = firstKey,
                ["Offset"] = Math.Round(at, 3, MidpointRounding.AwayFromZero), ["Enabled"] = true,
                ["EntryGroup"] = new JsonObject { ["Type"] = "action", ["Actions"] = actions },
            });
            last = Math.Max(last, at);
        }
        if (entries.Count == 0) throw new FormatException("參考軸沒有可複製的提示。");
        var finish = XaiverTimelineDraft.NewAnchor("木人測試結束", Math.Round(last, 3) + 2, "None");
        finish["IsEndAnchor"] = true;
        copy.Root["Anchors"] = new JsonArray(first, finish);
        copy.Root["Entries"] = entries;
        var plan = copy.Validate();
        if (!plan.CanArm || plan.ReferenceOnly || plan.ExecutesOpener || plan.Territory != 0)
            throw new FormatException("木人版驗證失敗，原始檔未變。");
        return copy;
    }

    private static decimal BoundaryGap(decimal? before, decimal? after)
    {
        var difference = after - before;
        return difference is > 0 and <= 30 ? difference.Value : 2;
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
                ["name"] = Localized(encounter, cue.Line, cue.Name).Name,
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
