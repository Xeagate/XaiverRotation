using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

public enum XaiverTimelineSkillMode { Hint, Queue, Force }
public readonly record struct XaiverTimelineJobOption(string Key, bool Enabled);
public readonly record struct XaiverTimelineCue(string Key, string Label, long At, uint ActionId,
    XaiverBardSongDurations? SongDurations, XaiverTimelineSkillMode SkillMode = XaiverTimelineSkillMode.Hint,
    uint Job = 0, bool? HudVisible = null, bool LiveSkill = false, IReadOnlyList<XaiverTimelineJobOption>? JobOptions = null)
{
    // Observed cast origin in elapsed fight time. Not part of import/export.
    internal long? CastOnset { get; init; }
    // Internal provenance; independent root/raid bindings never belong to PTL phases.
    internal int SegmentIndex { get; init; } = -1;
    public XaiverUcobSheltronTicket? SheltronTicket { get; init; }
    public long? ScopedMornCastAt { get; init; }
    public long? ScopedUwuPurgeCastAt { get; init; }
    public XaiverRaidMitigationTicket? DrkMitigationTicket { get; init; }
    public XaiverObservedRaidExecutionTicket? ObservedBossTicket { get; init; }
    // Separately authored live Provoke destination, never inherited from a cast sync source.
    public uint ProvokeTargetNpcNameId { get; init; }
    public XaiverTimelineBurstAction? BurstControl { get; init; }
}
public readonly record struct XaiverObservedRaidBinding(uint TriggerAction, XaiverTimelineCue Cue, bool RequireObservedBoss = false);
public readonly record struct XaiverCountdownNote(long RemainingMs, string Label);
public enum XaiverOpenerActionKind { Gcd, Ability, Item }
public readonly record struct XaiverOpenerAction(
    long At, long ExpiresAt, uint Row, string Label, XaiverOpenerActionKind Kind, bool Self, bool HighQuality = false, int Slot = 0, bool BeforeFirstGcd = false);
public readonly record struct XaiverTimelineCast(uint ActionId, long At, ulong Source = 0,
    uint NpcNameId = 0, bool Selected = true);

/// <summary>Compiles timeline data without calling the game client. Legacy skill modes remain hints;
/// explicit live skill nodes require separate per-pull consent and host validation.</summary>
public sealed class XaiverTimelinePlan
{
    public const int MaxJsonChars = 1_000_000;
    private const long MaxTime = 3_600_000;
    private const int MaxNodes = 1400;
    // Input only: decoded legacy caption, never used as the program's default display or output.
    private const string LegacyWebTitleZhHans = "WebTimeline \u5BFC出";
    private readonly Node? root;
    private readonly Segment[] segments;
    private readonly IReadOnlySet<uint> watchedSelectedCasts;

    private XaiverTimelinePlan(string title, string format, uint job, uint territory, Node? root,
        Segment[] segments, List<string> warnings, List<XaiverCountdownNote> countdown,
        List<XaiverOpenerAction> actions, bool referenceOnly, bool ucobRaidPreview = false,
        IReadOnlyList<XaiverTimelineCue>? referencePreview = null, bool uwuRaidPreview = false, bool teaRaidPreview = false, bool dsrRaidPreview = false, bool fruRaidPreview = false, bool topRaidPreview = false)
    {
        Title = title; Format = format; Job = job; Territory = territory; ReferenceOnly = referenceOnly;
        IsUcobRaidPreview = ucobRaidPreview;
        IsUwuRaidPreview = uwuRaidPreview;
        IsTeaRaidPreview = teaRaidPreview;
        IsDsrRaidPreview = dsrRaidPreview;
        IsFruRaidPreview = fruRaidPreview;
        IsTopRaidPreview = topRaidPreview;
        this.root = root; this.segments = segments;
        Warnings = warnings.AsReadOnly();
        Countdown = System.Array.AsReadOnly(countdown.OrderByDescending(x => x.RemainingMs).ToArray());
        OpenerActions = System.Array.AsReadOnly(actions.OrderBy(x => x.At).ToArray());

        // Only index compiled, potentially reachable content. Parsing alone must
        // not advertise a cue or watch CastStart in a discarded group.
        var preview = new List<XaiverTimelineCue>();
        var selected = new HashSet<uint>();
        var scoped = new HashSet<(uint NpcNameId, uint ActionId)>();
        void Watch(Trigger? trigger)
        {
            if (trigger is not { InCombat: false } cast) return;
            foreach (var id in cast.Actions)
                if (cast.NpcNameId == 0) selected.Add(id);
                else scoped.Add((cast.NpcNameId, id));
        }
        bool Inspect(Node node)
        {
            if (node.Kind == "blocked") return false;
            Watch(node.Trigger);
            preview.AddRange(node.Cues);
            var canFinish = true;
            foreach (var child in node.Children)
                if (!Inspect(child))
                {
                    canFinish = false;
                    if (node.Kind != "parallel") break;
                }
            return canFinish;
        }
        if (root is not null) Inspect(root);
        foreach (var section in segments)
        {
            Watch(section.Anchor);
            foreach (var entry in section.Entries) Inspect(entry.Tree);
        }
        Preview = referencePreview ?? preview.AsReadOnly();
        watchedSelectedCasts = selected.ToFrozenSet();
        WatchedNpcCasts = scoped.ToFrozenSet();
        WatchedActions = selected.Concat(scoped.Select(x => x.ActionId)).ToFrozenSet();
    }

    public string Title { get; }
    public string Format { get; }
    public uint Job { get; }
    public uint Territory { get; }
    public IReadOnlyList<XaiverTimelineCue> Preview { get; }
    public IReadOnlyList<XaiverCountdownNote> Countdown { get; }
    public IReadOnlyList<XaiverOpenerAction> OpenerActions { get; }
    public bool ExecutesOpener => OpenerActions.Count > 0;
    public int CueCount => Preview.Count;
    public bool ReferenceOnly { get; }
    public bool IsBuiltInPartyMitigation { get; private set; }
    public bool IsUcobRaidPreview { get; }
    public bool IsUwuRaidPreview { get; }
    public bool IsTeaRaidPreview { get; }
    public bool IsDsrRaidPreview { get; }
    public bool IsFruRaidPreview { get; }
    public bool IsTopRaidPreview { get; }
    public bool IsObservedRaidPreview => IsUcobRaidPreview || IsUwuRaidPreview || IsTeaRaidPreview || IsDsrRaidPreview || IsFruRaidPreview || IsTopRaidPreview;
    public IReadOnlyList<XaiverObservedRaidBinding> RaidBindings { get; private set; } = [];
    public IReadOnlyList<XaiverUcobGigaflareIntent> PartyRaidwideIntents { get; private set; } = [];
    public IReadOnlyList<XaiverUcobGigaflareIntent> GigaflareIntents => Territory==733 ? PartyRaidwideIntents : [];
    public bool HasNativeUcobEventIntents => Territory==733 && PartyRaidwideIntents.Count!=0;
    public bool HasNativeUwuEventIntents => Territory==777 && PartyRaidwideIntents.Count!=0;
    public bool HasNativeTopEventIntents => Territory==1122 && PartyRaidwideIntents.Count!=0;
    public bool HasNativeFruEventIntents => Territory==1238 && PartyRaidwideIntents.Count!=0;
    public bool HasNativeTeaEventIntents => Territory==887 && PartyRaidwideIntents.Count!=0;
    public bool HasNativeDsrEventIntents => Territory==968 && PartyRaidwideIntents.Count!=0;
    public bool HasNativePartyRaidwideIntents => HasNativeUcobEventIntents || HasNativeUwuEventIntents || HasNativeTopEventIntents || HasNativeFruEventIntents || HasNativeTeaEventIntents || HasNativeDsrEventIntents;
    public bool HasLiveSkillNodes => HasNativePartyRaidwideIntents || IsUcobDrkStMitigation || Preview.Any(c => c.LiveSkill) || RaidBindings.Any(b => b.Cue.LiveSkill);
    public bool HasJobOptionNodes => Preview.Any(c => c.JobOptions is { Count: > 0 } || c.BurstControl.HasValue) ||
        RaidBindings.Any(b => b.Cue.JobOptions is { Count: > 0 } || b.Cue.BurstControl.HasValue);
    public bool CanArm => !ReferenceOnly && (CueCount > 0 || ExecutesOpener || HasNativePartyRaidwideIntents);
    // No wildcard scope and no execution/direct configuration authority from automatic follow.
    public bool IsUcobDrkStMitigation => UcobDrkStAssignments.Count != 0;
    public IReadOnlyList<XaiverRaidMitigationAssignment> UcobDrkStAssignments { get; private set; } = [];
    public bool HasExplicitDrkNodeActions { get; private set; }
    public IReadOnlyList<XaiverObservedEventDraft.MedicineNode> DrkMedicineNodes { get; private set; } = [];
    // PTL reference layout is presentation/authoring only. It must never supply playback segments.
    public int UcobDrkReferenceCueCount { get; private set; }
    public XaiverUcobOpeningNodes DrkOpeningNodes { get; private set; }
    public IReadOnlyList<XaiverUcobChartCalibration.Spec> UcobDrkChartAnchors { get; private set; } = [];
    public bool IsUcobPldStMitigation => UcobPldStMitigationVersion != 0;
    public int UcobPldStMitigationVersion { get; private set; }
    public IReadOnlyList<XaiverUcobDefenseAssignment> UcobPldStDefenses { get; private set; } = [];
    public IReadOnlyList<int> UcobPldStMornOrdinals { get; private set; } = System.Array.AsReadOnly(new[] { 1 });
    internal const uint UcobPldStMornAfah = 9964, UcobPldStDivineVeil = 3540, PaladinJob = 19;

    public bool CanAutoFollowHints => CanArm && Job != 0 && Territory != 0 && !ExecutesOpener &&
        !HasLiveSkillNodes && !HasJobOptionNodes &&
        Preview.Concat(RaidBindings.Select(b => b.Cue)).All(c =>
            c.SkillMode == XaiverTimelineSkillMode.Hint && !c.SongDurations.HasValue && !c.HudVisible.HasValue);
    public IReadOnlyList<string> Warnings { get; }
    public IReadOnlySet<uint> WatchedActions { get; }
    public IReadOnlySet<(uint NpcNameId, uint ActionId)> WatchedNpcCasts { get; }
    public bool WatchesCast(uint npcNameId, uint actionId, bool selected) =>
        (selected && watchedSelectedCasts.Contains(actionId)) || WatchedNpcCasts.Contains((npcNameId, actionId));
    public bool Matches(uint job, uint territory) => (Job == 0 || Job == job) && (Territory == 0 || Territory == territory);

    public static string UcobRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverUcobRaidPreview.Territory },
        xaiverRaidPreview = XaiverUcobRaidPreview.Kind,
    });

    public static string UwuRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverUwuRaidPreview.Territory },
        xaiverRaidPreview = XaiverUwuRaidPreview.Kind,
    });

    public static string TeaRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverTeaRaidPreview.Territory },
        xaiverRaidPreview = XaiverTeaRaidPreview.Kind,
    });

    public static string DsrRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverDsrRaidPreview.Territory },
        xaiverRaidPreview = XaiverDsrRaidPreview.Kind,
    });

    public static string FruRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverFruRaidObserver.Territory },
        xaiverRaidPreview = XaiverFruRaidObserver.Kind,
    });

    public static string TopRaidPreviewSource() => JsonSerializer.Serialize(new
    {
        Meta = new { TerritoryId = XaiverTopRaidPreview.Territory },
        xaiverRaidPreview = XaiverTopRaidPreview.Kind,
    });

    private static XaiverTimelinePlan AttachObservedBindings(JsonElement top, XaiverTimelinePlan plan)
    {
        var field = Field(top, "xaiverRaidBindings");
        if (field.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return plan;
        if (field.ValueKind != JsonValueKind.Array || field.GetArrayLength() > 64)
            throw new FormatException("實戰應用節點限 64 筆。");
        var reader = new Reader();
        var items = new List<XaiverObservedRaidBinding>();
        foreach (var binding in field.EnumerateArray())
        {
            var trigger = UInt(Field(binding, "TriggerActionId"));
            var action = Field(binding, "Action");
            var kind = Text(Field(action, "Type"));
            if (trigger == 0 || kind is not ("queueaction" or "forceaction" or "joboptions") ||
                reader.ReadObservedBinding(action) is not { } cue)
                throw new FormatException("每筆應用節點都須有明確的讀條 ID、職業及技能或戰技選項。");
            var gate = Field(binding, "RequireObservedBoss");
            if (gate.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.False or JsonValueKind.True))
                throw new FormatException("RequireObservedBoss 必須是布林值。");
            bool requireObservedBoss = gate.ValueKind == JsonValueKind.True;
            bool hasNativeAnchor = plan.IsUcobRaidPreview && XaiverUcobRaidPreview.IsGolden(trigger) ||
                plan.IsTopRaidPreview && XaiverTopLiveObservation.ExecutablePhaseForCast(trigger) != 0 ||
                plan.IsFruRaidPreview && XaiverFruRaidObserver.ExecutablePhaseForCast(trigger) != 0 ||
                plan.IsUwuRaidPreview && XaiverUwuRaidPreview.ExecutablePhaseForCast(trigger) != 0 ||
                plan.IsTeaRaidPreview && XaiverTeaRaidPreview.ExecutablePhaseForCast(trigger) != 0 ||
                plan.IsDsrRaidPreview && XaiverDsrRaidPreview.ExecutablePhaseForCast(trigger) != 0;
            if (requireObservedBoss && (!cue.LiveSkill || !hasNativeAnchor))
                throw new FormatException("王可攻擊判定只支援指定副本階段已核對讀條的原生技能動作。");
            items.Add(new(trigger, cue, requireObservedBoss));
        }
        plan.RaidBindings = items.AsReadOnly();
        return plan;
    }

    public static XaiverTimelinePlan Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxJsonChars)
            throw new FormatException("請貼上有效的時間軸 JSON（上限 100 萬個字元）。");
        try
        {
            using var json = JsonDocument.Parse(text.TrimStart('\uFEFF'), new JsonDocumentOptions { MaxDepth = 48 });
            var top = json.RootElement;
            if (top.ValueKind != JsonValueKind.Object) throw new FormatException("時間軸根節點必須是 JSON 物件。");
            bool legacyWeb;
            try
            {
                legacyWeb = IsLegacyWebExport(top);
                EnsureUniqueFields(top, allowLegacyMetaPair: legacyWeb);
            }
            catch (InvalidOperationException ex)
            {
                throw new FormatException("時間軸 JSON 含無效的 Unicode 字元。", ex);
            }
            var meta = Field(top, "Meta");
            if (meta.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.Object))
                throw new FormatException("Meta 必須是 JSON 物件。");
            var title = Label(Text(Field(meta, "Name")) ?? Text(Field(top, "title")), "未命名時間軸");
            var job = ReadScope(meta, "JobId");
            var legacyJob = ReadScope(meta, "Job");
            if (job != 0 && legacyJob != 0 && job != legacyJob)
                throw new FormatException("職業 ID 的 JobId 與舊版 Job 欄位互相矛盾。");
            var territory = ReadScope(meta, "TerritoryId");
            if (job == 0) job = legacyJob;
            int typedCount = CountTypedActions(top);
            bool fullReference=Text(Field(Field(top,"xaiverUltimateSource"),"kind"))==XaiverUltimateTimelines.FullReferenceKind;
            bool highEnd=Text(Field(Field(top,"xaiverUltimateSource"),"library"))==XaiverHighEndTimelines.Library;
            if(highEnd && (!fullReference || XaiverHighEndTimelines.Source(XaiverTimelineDraft.Open(text)) is null || typedCount!=0 || legacyWeb || HasPotentiallyExecutableAction(top) ||
                Field(top,"Anchors").ValueKind!=JsonValueKind.Array || Field(top,"Entries").ValueKind!=JsonValueKind.Array ||
                Field(top,"Root").ValueKind!=JsonValueKind.Undefined || Field(top,"events").ValueKind!=JsonValueKind.Undefined ||
                Field(top,"schemaVersion").ValueKind!=JsonValueKind.Undefined ||
                Field(top,"xaiverRaidPreview").ValueKind!=JsonValueKind.Undefined ||
                Field(top,"xaiverRaidBindings").ValueKind!=JsonValueKind.Undefined ||
                Field(top,"xaiverUcobDrkStMitigation").ValueKind!=JsonValueKind.Undefined ||
                Field(top,"xaiverUcobPldStMitigation").ValueKind!=JsonValueKind.Undefined ||
                Field(Field(top,"xaiverUltimateSource"),"runtimeSync").ValueKind!=JsonValueKind.False))
                throw new FormatException("高難來源圖僅供參考，不得混用原生、實戰或其他可執行節點。");
            bool builtInParty=typedCount!=0&&fullReference&&ValidateBuiltInPartyProvenance(top,territory,typedCount);
            if (typedCount != 0 && (XaiverPartyRaidwideSpec.For(territory) is null || legacyWeb ||
                Field(top, "Anchors").ValueKind != JsonValueKind.Array || Field(top, "Entries").ValueKind != JsonValueKind.Array ||
                Field(top, "Root").ValueKind != JsonValueKind.Undefined ||
                Field(top, "xaiverRaidPreview").ValueKind != JsonValueKind.Undefined ||
                Field(top, "xaiverRaidBindings").ValueKind != JsonValueKind.Undefined ||
                (Field(top, "xaiverUltimateSource").ValueKind != JsonValueKind.Undefined && !builtInParty) ||
                Field(top, "xaiverUcobDrkStMitigation").ValueKind != JsonValueKind.Undefined ||
                Field(top, "xaiverUcobPldStMitigation").ValueKind != JsonValueKind.Undefined ||
                Field(top, "schemaVersion").ValueKind != JsonValueKind.Undefined ||
                HasPotentiallyExecutableAction(top)))
                throw new FormatException("依職業團減只可在已核對的絕本原時間軸／PTL 共用草稿，且不得混用其他可執行動作或專用軸。");
            var drkMarker = Field(top, "xaiverUcobDrkStMitigation");
            var drkRows = Field(top, "xaiverUcobDrkStAssignments");
            var nodeActions = CountDrkNodeActions(top);
            bool nodeProfile = drkMarker.ValueKind == JsonValueKind.Number && drkMarker.TryGetInt32(out var marker) && marker == 3;
            IReadOnlyList<XaiverObservedEventDraft.MedicineNode> medicineNodes = [];
            if (nodeProfile)
            {
                var nodeDraft = XaiverTimelineDraft.Open(text);
                if (drkRows.ValueKind != JsonValueKind.Undefined)
                    throw new FormatException("V5 原生事件只能來自時間軸動作，不可混用舊版獨立技能表。");
                if (nodeDraft.Format != XaiverTimelineDraftFormat.Ptl)
                    throw new FormatException("V5 原生事件必須使用錨點／行為組格式。");
                var extracted = XaiverObservedEventDraft.ReadNodeActions(nodeDraft.Root);
                drkRows = JsonSerializer.SerializeToElement(extracted.Where(x => x.Enabled && x.IsMitigation).Select(x => x.Action));
                medicineNodes = XaiverObservedEventDraft.ReadMedicineNodes(extracted);
            }
            else if (nodeActions != 0)
                throw new FormatException("原生時間軸動作必須使用 V5 黑騎 ST 格式。");
            if (drkMarker.ValueKind != JsonValueKind.Undefined || drkRows.ValueKind != JsonValueKind.Undefined)
            {
                if (drkMarker.ValueKind != JsonValueKind.Number || !drkMarker.TryGetInt32(out int drkVersion) ||
                    drkVersion is not (1 or 2 or 3) || Text(Field(top, "xaiverRaidPreview")) != XaiverUcobRaidPreview.Kind ||
                    job != XaiverUcobDrkMitigation.Job || territory != XaiverUcobDrkMitigation.Territory ||
                    drkRows.ValueKind != JsonValueKind.Array || drkRows.GetArrayLength() is < 1 or > 40 ||
                    Field(top, "xaiverRaidBindings").ValueKind != JsonValueKind.Undefined ||
                    Field(top, "xaiverUcobPldStMitigation").ValueKind != JsonValueKind.Undefined)
                    throw new FormatException("黑騎 ST 原生減傷僅限絕巴哈觀察軸 v1／v2／V5，不混用其他技能綁定。");
                var rows = new List<XaiverRaidMitigationAssignment>();
                var keys = new HashSet<(int, uint, int, uint)>();
                foreach (var row in drkRows.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Object ||
                        Field(row, "Phase").ValueKind != JsonValueKind.Number || Field(row, "Ordinal").ValueKind != JsonValueKind.Number ||
                        !Field(row, "Phase").TryGetInt32(out int phase) || !Field(row, "Ordinal").TryGetInt32(out int ordinal))
                        throw new FormatException("須指定階段、王技能及正整數輪次。");
                    var recipient = Text(Field(row, "Recipient")) switch
                    {
                        "Self" => XaiverRaidMitigationRecipient.Self,
                        "Party" => XaiverRaidMitigationRecipient.Party,
                        "SharedTank" => XaiverRaidMitigationRecipient.SharedTank,
                        "CoTank" => XaiverRaidMitigationRecipient.CoTank,
                        _ => throw new FormatException("受擊類型只接受 Self、Party、SharedTank 或 CoTank。")
                    };
                    var reference = Field(row, XaiverObservedEventDraft.ReferenceField);
                    if (reference.ValueKind != JsonValueKind.Undefined && reference.ValueKind != JsonValueKind.Null &&
                        (reference.ValueKind != JsonValueKind.Number || !reference.TryGetDouble(out var seconds) ||
                         !XaiverObservedEventDraft.ValidReference(seconds)))
                        throw new FormatException("參考秒數須為 0～3600 的有限數值，只供顯示。");
                    var a = new XaiverRaidMitigationAssignment(phase, UInt(Field(row, "Cast")),
                        ordinal, UInt(Field(row, "ActionId")), recipient, drkVersion>=2);
                    if (!XaiverUcobDrkMitigation.Allowed(a) || !keys.Add((a.Phase, a.Cast, a.Ordinal, XaiverUcobDrkMitigation.AllowsSeparateLayers(a) ? a.Action : 0)))
                        throw new FormatException("不支援的王技能、受擊類型、減傷或重複輪次。");
                    rows.Add(a);
                }
                if (drkVersion>=2 && rows.Where(a=>a.Phase!=5).GroupBy(a=>(a.Phase,a.Cast,a.Ordinal)).Any(g=>g.Count()>1 &&
                    !(g.Count()==2 && g.All(XaiverUcobDrkMitigation.IsTeamP4Pair) && g.Any(XaiverUcobDrkMitigation.IsTeamP4Big) && g.Any(a=>a.Action==XaiverUcobDrkMitigation.Tbn))))
                    throw new FormatException("只有已確認 P4 雙王輪次的指定大減與本人黑夜可以同列讀條分層。");
                if (drkVersion>=2 && rows.Any(a=>XaiverUcobDrkMitigation.HasP4LayeredRound(rows,a)&&
                    a.Action!=XaiverUcobDrkMitigation.Tbn&&!XaiverUcobDrkMitigation.IsTeamP4Big(a)))
                    throw new FormatException("P4 大減分層版第一輪僅鐵壁、第二輪僅暗影牆，避免雙王重複大減。");
                if (drkVersion>=2 && rows.Any(a=>a.Phase==5 && a.Cast==9962 && a.Ordinal==4 && a.Action!=XaiverUcobDrkMitigation.LivingDead))
                    throw new FormatException("團隊 V4 第四次死亡輪迴僅可安排本人無敵。");
                if (rows.Count(a => a.Action == XaiverUcobDrkMitigation.LivingDead) > 1)
                    throw new FormatException("P4 與 P5 的預排行屍走肉互斥；請在同一份時間軸只選其中一次。");
                int referenceCount = 0;
                var openingNodes = new XaiverUcobOpeningNodes(false,drkVersion>=2,
                    drkVersion>=2 ? XaiverTimelineBurstLane.Sixty|XaiverTimelineBurstLane.OneTwenty : 0);
                IReadOnlyList<XaiverUcobChartCalibration.Spec> chartAnchors = [];
                var layoutAnchors = Field(top, "Anchors");
                var layoutEntries = Field(top, "Entries");
                if (layoutAnchors.ValueKind != JsonValueKind.Undefined || layoutEntries.ValueKind != JsonValueKind.Undefined)
                {
                    if (layoutAnchors.ValueKind != JsonValueKind.Array || layoutEntries.ValueKind != JsonValueKind.Array ||
                        Field(top, "Root").ValueKind != JsonValueKind.Undefined ||
                        Field(top, "schemaVersion").ValueKind != JsonValueKind.Undefined ||
                        HasPotentiallyExecutableAction(layoutAnchors))
                        throw new FormatException("黑騎完整參考圖表必須是純提示錨點／行為組；不可混入可執行節點。");
                    // Reuse the original draft validator, including all interval/offset checks.
                    // The nested document has NO observed-event marker; only its cue count is retained.
                    var layout = new JsonObject
                    {
                        ["Version"] = 1, ["Meta"] = JsonNode.Parse(meta.GetRawText()),
                        ["Anchors"] = JsonNode.Parse(layoutAnchors.GetRawText()),
                        ["Entries"] = JsonNode.Parse(layoutEntries.GetRawText()),
                    };
                    // Validate direct, scoped burst controls then remove them from the inert layout.
                    // No generic executable action is permitted in this V4 profile.
                    var controlMarker=Field(top,"xaiverUcobDrkBurstControls");
                    // V5 has no hidden default burst control: the file's actual
                    // hold/release action nodes confer the scoped, temporary intent.
                    var explicitControl=nodeProfile || controlMarker.ValueKind!=JsonValueKind.Undefined;
                    if(controlMarker.ValueKind!=JsonValueKind.Undefined && (drkVersion<2 || controlMarker.ValueKind!=JsonValueKind.Number ||
                        !controlMarker.TryGetInt32(out var markerVersion) || markerVersion!=1))
                        throw new FormatException("不支援的 V4 爆發控制格式。");
                    openingNodes=XaiverTimelineBurstControls.ExtractUcobNodes(layout,drkVersion>=2,explicitControl);
                    if (nodeProfile)
                        XaiverObservedEventDraft.RemoveNodeActionsFromReference(layout);
                    using(var inert=JsonDocument.Parse(layout["Entries"]!.ToJsonString()))
                        if(HasPotentiallyExecutableAction(inert.RootElement))
                            throw new FormatException("黑騎完整參考圖表不可混入未核對的可執行節點。");
                    var referencePlan = XaiverTimelineDraft.Open(layout.ToJsonString()).Validate();
                    if (referencePlan.HasLiveSkillNodes || referencePlan.ExecutesOpener || referencePlan.HasJobOptionNodes ||
                        referencePlan.Preview.Any(c => c.HudVisible.HasValue || c.SongDurations.HasValue))
                        throw new FormatException("黑騎參考圖表不可包含技能送出或戰技選項。");
                    referenceCount = referencePlan.CueCount;
                    chartAnchors = XaiverUcobChartCalibration.ReadSpecs(layout["Anchors"]!.AsArray(),drkVersion>=2);
                }
                var preview = rows.Select((r, i) => new XaiverTimelineCue($"drk-plan:{i}", XaiverUcobDrkMitigation.Describe(r),
                    0, r.Action, null, XaiverTimelineSkillMode.Hint, job)).ToArray();
                return new XaiverTimelinePlan(title, "真實讀條｜原生減傷候選", job, territory, null, [],
                    ["以實際王技能、輪次、受擊對象確認。固定時間只作參考；未勾選技能時只提示。",
                     drkVersion>=2 ? "團隊 V4：P5 第四次本人單吃無敵、第一／三次共享減傷；布道2 由死亡輪迴2實際讀條校準提前，布道4 壓讀條。" : "行屍走肉只限 P4 第二次凶鳥尖喙或 P5 指定第二或第三次死亡輪迴打本人（兩者互斥）；P5 另驗證單吃站位。P1→P2 及其他無敵仍手動。",
                     drkVersion>=2 ? "共享死亡輪迴第一／三次，按合法插技窗口逐項送出；雪仇須在王5y內。" : "共享死亡輪迴僅第一／四次、實際受擊圓心與完整雙坦站位；盟友黑夜僅原生讀條實際指向另一坦且合法，不切目標。"], [], [], false,
                    ucobRaidPreview: true, referencePreview: preview)
                    { UcobDrkStAssignments = rows.AsReadOnly(), UcobDrkReferenceCueCount = referenceCount, UcobDrkChartAnchors = chartAnchors, DrkOpeningNodes = openingNodes, HasExplicitDrkNodeActions = nodeProfile, DrkMedicineNodes = medicineNodes };
            }
            var mitigationMarker = Field(top, "xaiverUcobPldStMitigation");
            var mitigation = mitigationMarker.ValueKind != JsonValueKind.Undefined;
            var raidKind = Text(Field(top, "xaiverRaidPreview"));
            int version = 0;
            if (mitigation && (mitigationMarker.ValueKind != JsonValueKind.Number ||
                !mitigationMarker.TryGetInt32(out version) || version is not (1 or 2 or 3 or 4) || raidKind != XaiverUcobRaidPreview.Kind ||
                job != PaladinJob || territory != XaiverUcobRaidPreview.Territory))
                throw new FormatException("騎士 ST 減傷候選只支援絕巴哈、騎士及指定觀察格式。");
            var mornOrdinals = Field(top, "xaiverUcobPldStMornOrdinals");
            if (mornOrdinals.ValueKind != JsonValueKind.Undefined && (!mitigation || version is not (3 or 4)))
                throw new FormatException("分攤輪次分工只可用於騎士 ST v3 候選。");
            var defenses = Field(top, "xaiverUcobPldStDefenses");
            if (defenses.ValueKind != JsonValueKind.Undefined && (!mitigation || version != 4))
                throw new FormatException("自訂 P1–P4 減傷只可用於騎士 ST v4。");
            if (raidKind == XaiverUcobRaidPreview.Kind)
            {
                // The marker enables only the built-in observer. No imported hints, actions,
                // opener, HUD change or nominal reference time reaches the live evaluator.
                if (territory != XaiverUcobRaidPreview.Territory || (!mitigation && job != 0))
                    throw new FormatException("絕巴哈實戰觀察僅限區域 733，不指定職業。");
                var reference = XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters[0]).Validate();
                var ucob = AttachObservedBindings(top, new XaiverTimelinePlan(mitigation ? "絕巴哈姆特｜騎士 ST 單次幕簾" : "絕巴哈姆特｜P1–P5 實戰觀察測試",
                    mitigation ? "限縮原生減傷" : "實戰唯讀觀察", job, territory, null, [],
                    ["完整清單供參考；實戰只提示已支援的王讀條、可選取及轉場觀察。",
                     "台詞分支、豐富的命中與狀態事件（含億萬火光／轉生火焰效果）仍待實戰驗證。",
                     "僅限絕巴哈區域，無倒數、玩家技能或懸浮窗動作。"], [], [], false,
                    ucobRaidPreview: true, referencePreview: reference.Preview.Select(c => c with
                    { Label = $"參考｜{c.Label}" }).ToArray()));
                if (mitigation)
                {
                    if (ucob.RaidBindings.Count != 1 ||
                        ucob.RaidBindings[0] is not { TriggerAction: UcobPldStMornAfah, RequireObservedBoss: true,
                            Cue: { Job: PaladinJob, ActionId: UcobPldStDivineVeil, LiveSkill: true,
                                SkillMode: XaiverTimelineSkillMode.Queue, SongDurations: null, HudVisible: null, JobOptions: null } })
                        throw new FormatException("騎士 ST 減傷候選只接受確認黃金巴哈分攤讀條 9964 後排入自身神聖幕簾。");
                    ucob.UcobPldStMitigationVersion = version;
                    if (defenses.ValueKind != JsonValueKind.Undefined)
                    {
                        if (defenses.ValueKind != JsonValueKind.Array || defenses.GetArrayLength() > 18)
                            throw new FormatException("自訂減傷最多 18 筆。");
                        var nodes = new List<XaiverUcobDefenseAssignment>();
                        var keys = new HashSet<(uint, uint, int)>();
                        foreach (var row in defenses.EnumerateArray())
                        {
                            if (row.ValueKind != JsonValueKind.Object) throw new FormatException("自訂減傷須為物件。");
                            var order = Field(row, "Ordinal");
                            if (order.ValueKind != JsonValueKind.Number || !order.TryGetInt32(out int ordinal))
                                throw new FormatException("請指定正整數讀條輪次。");
                            var a = new XaiverUcobDefenseAssignment(UInt(Field(row, "Phase")), UInt(Field(row, "Cast")),
                                ordinal, UInt(Field(row, "ActionId")));
                            if (!XaiverUcobSheltron.AllowedAssignment(a) || !keys.Add((a.Phase, a.Cast, a.Ordinal)))
                                throw new FormatException("不支援的王讀條、減傷或重複輪次。雪仇目前限 P3 確認自身死刑。");
                            nodes.Add(a);
                        }
                        ucob.UcobPldStDefenses = nodes.AsReadOnly();
                    }
                    if (mornOrdinals.ValueKind != JsonValueKind.Undefined)
                    {
                        if (mornOrdinals.ValueKind != JsonValueKind.Array || mornOrdinals.GetArrayLength() is < 1 or > 5)
                            throw new FormatException("請指定一到五個 Morn Afah 分攤輪次。");
                        var chosen = new SortedSet<int>();
                        foreach (var ordinal in mornOrdinals.EnumerateArray())
                            if (ordinal.ValueKind != JsonValueKind.Number || !ordinal.TryGetInt32(out var order) ||
                                order is < 1 or > 5 || !chosen.Add(order))
                                throw new FormatException("分攤輪次只可為不重複的 1–5 整數。");
                        ucob.UcobPldStMornOrdinals = System.Array.AsReadOnly(chosen.ToArray());
                    }
                }
                return ucob;
            }
            if (Text(Field(top, "xaiverRaidPreview")) == XaiverUwuRaidPreview.Kind)
            {
                if (territory != XaiverUwuRaidPreview.Territory || job != 0)
                    throw new FormatException("絕神兵實戰觀察僅限區域 777，不指定職業。");
                var reference = XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(
                    x => x.Territory == XaiverUwuRaidPreview.Territory)).Validate();
                return AttachObservedBindings(top, new XaiverTimelinePlan("絕 究極神兵破壞作戰｜實戰觀察測試", "實戰唯讀觀察",
                    0, territory, null, [],
                    ["繁中服公開通關戰報比對已支援的讀條；完整清單供參考。",
                     "過場瞬發效果、分支站位、鎖頭與狂暴命中不從參考秒數推算。",
                     "不執行玩家技能，不改懸浮窗。"], [], [], false,
                    referencePreview: reference.Preview.Select(c => c with { Label = $"參考｜{c.Label}" }).ToArray(),
                    uwuRaidPreview: true));
            }
            if (Text(Field(top, "xaiverRaidPreview")) == XaiverTeaRaidPreview.Kind)
            {
                if (territory != XaiverTeaRaidPreview.Territory || job != 0)
                    throw new FormatException("絕亞歷山大實戰觀察僅限區域 887，不指定職業。");
                var source = XaiverUltimateTimelines.Encounters.Single(e => e.Territory == XaiverTeaRaidPreview.Territory);
                var reference = XaiverUltimateTimelines.CreateFullDraft(source).Validate();
                return AttachObservedBindings(top, new XaiverTimelinePlan("絕亞歷山大｜P1–P4 實戰觀察測試", "實戰唯讀觀察", 0, territory,
                    null, [], ["完整清單是參考；實戰只接受已核對的讀條及遊戲中直接觀察的階段條件。",
                        "未接瞬發、台詞及效果；本觀察不會送出技能。"], [], [], false,
                    referencePreview: reference.Preview.Select(c => c with { Label = $"參考｜{c.Label}" }).ToArray(),
                    teaRaidPreview: true));
            }
            if (Text(Field(top, "xaiverRaidPreview")) == XaiverDsrRaidPreview.Kind)
            {
                if (territory != XaiverDsrRaidPreview.Territory || job != 0)
                    throw new FormatException("絕龍詩實戰觀察僅限區域 968，不指定職業。");
                var source = XaiverUltimateTimelines.Encounters.Single(e => e.Territory == XaiverDsrRaidPreview.Territory);
                var reference = XaiverUltimateTimelines.CreateFullDraft(source).Validate();
                return AttachObservedBindings(top, new XaiverTimelinePlan("絕 龍詩戰爭｜P1–P7 讀條觀察測試", "實戰唯讀觀察", 0, territory,
                    null, [], ["以繁中服門神場及檢查點通關場比對部分讀條，時間戳不作為實戰觸發。",
                        "不驗可選取、救援分支、瞬發效果及狂暴結算。僅提示，不執行技能或切換設定。"],
                    [], [], false, referencePreview: reference.Preview.Select(c => c with
                    { Label = $"參考｜{c.Label}" }).ToArray(), dsrRaidPreview: true));
            }
            if (Text(Field(top, "xaiverRaidPreview")) == XaiverFruRaidObserver.Kind)
            {
                if (territory != XaiverFruRaidObserver.Territory || job != 0)
                    throw new FormatException("絕伊甸實戰觀察僅限區域 1238，不指定職業。");
                var source = XaiverUltimateTimelines.Encounters.Single(e => e.Territory == XaiverFruRaidObserver.Territory);
                var reference = XaiverUltimateTimelines.CreateFullDraft(source).Validate();
                return AttachObservedBindings(top, new XaiverTimelinePlan("絕伊甸｜P1–P5 實戰觀察測試", "實戰唯讀觀察", 0, territory,
                    null, [], ["完整清單是參考；實戰只接受已核對的讀條和直接觀察的階段訊號。",
                        "未接融合等瞬發效果、玩家時間結晶結算；冰幕未觀察到死亡時不推進 P3。"],
                    [], [], false, referencePreview: reference.Preview.Select(c => c with { Label = $"參考｜{c.Label}" }).ToArray(),
                    fruRaidPreview: true));
            }
            if (Text(Field(top, "xaiverRaidPreview")) == XaiverTopRaidPreview.Kind)
            {
                if (territory != XaiverTopRaidPreview.Territory || job != 0)
                    throw new FormatException("絕歐米茄實戰觀察僅限區域 1122，不指定職業。");
                var source = XaiverUltimateTimelines.Encounters.Single(e => e.Territory == XaiverTopRaidPreview.Territory);
                var reference = XaiverUltimateTimelines.CreateFullDraft(source).Validate();
                return AttachObservedBindings(top, new XaiverTimelinePlan("絕歐米茄｜P3、P5 → P6 實戰觀察測試", "實戰唯讀觀察", 0, territory,
                    null, [], ["完整清單供參考；實戰只提示已核對的讀條與遊戲中直接觀察的可選取。",
                        "未接瞬發效果、個人分派及其餘階段；不施放技能、不寫戰技選項。"], [], [], false,
                    referencePreview: reference.Preview.Select(c => c with { Label = $"參考｜{c.Label}" }).ToArray(),
                    topRaidPreview: true));
            }
            var fullFight = Text(Field(Field(top, "xaiverFfLogsSource"), "kind")) == XaiverFfLogsTimelineImport.DraftSourceKind;
            var p = new Reader();
            var anchors = Field(top, "Anchors");
            var entries = Field(top, "Entries");
            var root = Field(top, "Root");
            var hasPtl = anchors.ValueKind == JsonValueKind.Array && entries.ValueKind == JsonValueKind.Array;
            var hasNative = UInt(Field(top, "schemaVersion")) == 1 &&
                (Field(top, "events").ValueKind != JsonValueKind.Undefined ||
                 Field(top, "countdown").ValueKind != JsonValueKind.Undefined ||
                 Field(top, "opener").ValueKind != JsonValueKind.Undefined);
            if (hasNative && !legacyWeb && (hasPtl || root.ValueKind == JsonValueKind.Object))
                throw new FormatException("時間軸同時含有多種播放格式，請只保留一種。");
            Node? tree = null;
            Segment[] segments = [];
            string format;
            if (hasPtl)
            {
                format = "相容 PTL";
                segments = p.ReadSegments(anchors, entries, fullFight, territory);
            }
            else if (legacyWeb)
            {
                // Legacy exports can contain a synthetic Root with no delays at all. For that
                // specific form the authoritative seconds live in the manual track export.
                var manual = Field(top, "manual");
                if (manual.ValueKind != JsonValueKind.Array)
                    throw new FormatException("相容網頁匯出缺少 manual 時間資料，請重新匯出 JSON。");
                format = "相容網頁匯出";
                tree = p.ReadWebExport(manual);
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                format = "相容觸發軸";
                tree = p.ReadNode(root);
            }
            else if (hasNative)
            {
                format = "Xaiver 編輯器";
                tree = p.ReadOwnEvents(top, Milliseconds(Field(top, "durationSeconds"), 1000));
            }
            else throw new FormatException("不支援的 JSON：找不到 Root 觸發樹、PTL 的 Anchors／Entries 或 Xaiver 事件。");
            var plan = new XaiverTimelinePlan(title, format, job, territory, tree, segments,
                p.Warnings, p.Countdown, p.OpenerActions,
                fullReference && (!builtInParty || !p.ReadGigaflareIntents.Any(x=>x.Enabled)));
            if (typedCount != 0)
            {
                if (p.ReadGigaflareIntents.Count != typedCount || plan.ReferenceOnly&&!builtInParty || plan.HasLiveSkillNodes ||
                    plan.HasJobOptionNodes || plan.ExecutesOpener || plan.Preview.Any(c => c.HudVisible.HasValue || c.SongDurations.HasValue))
                    throw new FormatException("依職業團減必須直接放在有效 PTL 行為組，不可與其他可執行動作並存。");
                plan.PartyRaidwideIntents = System.Array.AsReadOnly(p.ReadGigaflareIntents.Where(x => x.Enabled).Select(x => x.Intent).ToArray());
                plan.IsBuiltInPartyMitigation=builtInParty;
            }
            if (plan.CueCount == 0 && plan.Countdown.Count == 0 && typedCount == 0)
                throw new FormatException("找不到可用的提示或支援的職業節點。");
            return plan;
        }
        catch (JsonException ex) { throw new FormatException("JSON 格式不正確或節點巢狀太深。", ex); }
    }

    // Validate a source-backed typed row against the original embedded PTL,
    // including phase anchor and source-line provenance. No source clock is
    // used to authorize runtime execution. A saved old reference without typed
    // rows remains a normal reference rehearsal.
    private static bool ValidateBuiltInPartyProvenance(JsonElement top,uint territory,int count)
    {
        var encounter=XaiverUltimateTimelines.Encounters.SingleOrDefault(e=>e.Territory==territory);
        var expectedLines=XaiverUltimateTimelines.BuiltInPartyCueLines(territory);
        var marker=Field(top,"xaiverUltimateSource");
        void Fail()=>throw new FormatException("內建團減只接受原始絕本中已核對的固定事件行、輪次與 Phase 錨點；原自訂檔不變。");
        if(encounter is null||expectedLines.Count==0||count!=expectedLines.Count ||
            Text(Field(marker,"commit"))!=XaiverUltimateTimelines.SourceCommit ||
            Text(Field(marker,"path"))!=encounter.SourcePath+".txt" ||
            Field(marker,"runtimeSync").ValueKind!=JsonValueKind.False) { Fail();return false; }
        var original=XaiverUltimateTimelines.CreateFullDraftReferenceLayout(encounter);
        var originalAnchors=(JsonArray)original.Root["Anchors"]!;
        var originalEntries=(JsonArray)original.Root["Entries"]!;
        var anchors=Field(top,"Anchors");var entries=Field(top,"Entries");
        if(anchors.ValueKind!=JsonValueKind.Array||entries.ValueKind!=JsonValueKind.Array||
            anchors.GetArrayLength()!=originalAnchors.Count) { Fail();return false; }
        var typedSeen=new HashSet<int>();
        var allSourceLines=new HashSet<int>();
        foreach(var entry in entries.EnumerateArray())
        {
            var rowSource=Field(entry,"xaiverUltimateCue");
            if(Field(rowSource,"line").ValueKind==JsonValueKind.Number&&Field(rowSource,"line").TryGetInt32(out int rowLine)&&!allSourceLines.Add(rowLine)) { Fail();return false; }
            if(CountTypedActions(entry)==0)continue;
            var src=Field(entry,"xaiverUltimateCue");var group=Field(entry,"EntryGroup");var actions=Field(group,"Actions");
            if(CountTypedActions(entry)!=1||src.ValueKind!=JsonValueKind.Object||actions.ValueKind!=JsonValueKind.Array||
                Field(src,"line").ValueKind!=JsonValueKind.Number||!Field(src,"line").TryGetInt32(out int line)||
                !expectedLines.Contains(line)||!typedSeen.Add(line)) { Fail();return false; }
            var originalEntry=originalEntries.OfType<JsonObject>().SingleOrDefault(e=>
                XaiverTimelineDraft.Seconds(e["xaiverUltimateCue"] as JsonObject,"line")==line);
            if(originalEntry is null || !JsonNode.DeepEquals(JsonNode.Parse(src.GetRawText()),originalEntry["xaiverUltimateCue"]))
            { Fail();return false; }
            var originalAnchor=originalAnchors.OfType<JsonObject>().SingleOrDefault(a=>XaiverTimelineDraft.SameGuid(
                XaiverTimelineDraft.Text(a,"Guid"),XaiverTimelineDraft.Text(originalEntry,"StartAnchorGuid")));
            var entryAnchor=Text(Field(entry,"StartAnchorGuid"));
            var currentAnchor=anchors.EnumerateArray().Where(a=>XaiverTimelineDraft.SameGuid(Text(Field(a,"Guid"))??"",entryAnchor??"")).ToArray();
            if(originalAnchor is null||currentAnchor.Length!=1||Field(currentAnchor[0],"IsPhaseAnchor").ValueKind!=JsonValueKind.True||
                Text(Field(currentAnchor[0],"xaiverUltimatePhase"))!=XaiverTimelineDraft.Text(originalAnchor,"xaiverUltimatePhase")||
                Text(Field(currentAnchor[0],"xaiverSourceLine"))!=XaiverTimelineDraft.Text(originalAnchor,"xaiverSourceLine"))
            { Fail();return false; }
            var action=actions.EnumerateArray().Where(a=>Text(Field(a,"Type"))?.Equals("partyMitigationByJob",StringComparison.OrdinalIgnoreCase)==true).ToArray();
            int ordinal=Enumerable.Range(0,expectedLines.Count).Single(i=>expectedLines[i]==line)+1;
            if(action.Length!=1||Field(Field(action[0],"Event"),"Ordinal").ValueKind!=JsonValueKind.Number||
                !Field(Field(action[0],"Event"),"Ordinal").TryGetInt32(out int n)||n!=ordinal)
            { Fail();return false; }
        }
        if(typedSeen.Count!=count) { Fail();return false; }
        return true;
    }

    private static int CountDrkNodeActions(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Array) return value.EnumerateArray().Sum(CountDrkNodeActions);
        if(value.ValueKind!=JsonValueKind.Object)return 0;
        var typed=Text(Field(value,"Type"))?.ToLowerInvariant() is
            XaiverObservedEventDraft.MitigationActionType or XaiverObservedEventDraft.MedicineActionType;
        return (typed?1:0)+value.EnumerateObject().Sum(p=>CountDrkNodeActions(p.Value));
    }

    private static int CountTypedActions(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array) return value.EnumerateArray().Sum(CountTypedActions);
        if (value.ValueKind != JsonValueKind.Object) return 0;
        return (Text(Field(value,"Type"))?.Equals("partyMitigationByJob",StringComparison.OrdinalIgnoreCase)==true ? 1 : 0)
            + value.EnumerateObject().Sum(p => CountTypedActions(p.Value));
    }

    private static bool HasPotentiallyExecutableAction(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array) return value.EnumerateArray().Any(HasPotentiallyExecutableAction);
        if (value.ValueKind != JsonValueKind.Object) return false;
        var type = Text(Field(value,"Type"))?.ToLowerInvariant();
        // No ambiguous or side-effecting action type may share this initial profile,
        // including dormant actions. PTL anchor/node types and established hints only.
        if (type is not (null or "" or "none" or "incombat" or "caststart" or "serial" or "parallel" or
            "folder" or "action" or "condition" or "delay" or "showhint" or "hint" or "skillhint" or
            "enqueueskill" or "enqueueskillgroup" or "queueskill" or "forceskill" or "partymitigationbyjob"))
            return true;
        return value.EnumerateObject().Any(p => HasPotentiallyExecutableAction(p.Value));
    }

    private static uint ReadScope(JsonElement meta, string key)
    {
        var scope = Field(meta, key);
        if (scope.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return 0;
        if (!uint.TryParse(Text(scope), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            throw new FormatException($"職業 ID 與區域 ID 須為非負整數：{key}。");
        return id;
    }

    private static bool IsLegacyWebExport(JsonElement top) =>
        top.TryGetProperty("meta", out var marker) && Text(Field(marker, "source")) == "WebTimeline" &&
        Text(Field(Field(top, "Root"), "Name")) is (LegacyWebTitleZhHans or "WebTimeline 導出" or "WebTimeline 匯出");

    private static void EnsureUniqueFields(JsonElement value, bool allowLegacyMetaPair = false)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            var sawLegacyMarker = false;
            var exactLegacyPair = allowLegacyMetaPair && value.TryGetProperty("Meta", out _);
            foreach (var property in value.EnumerateObject())
            {
                // The old flat export deliberately uses lower-case "meta" for its
                // source marker and upper-case "Meta" for the plan title/scope.
                var unique = exactLegacyPair && property.Name == "meta"
                    ? !sawLegacyMarker : names.Add(property.Name);
                if (property.Name == "meta") sawLegacyMarker = true;
                if (!unique || (exactLegacyPair && property.Name is not ("Meta" or "meta") &&
                    property.Name.Equals("Meta", StringComparison.OrdinalIgnoreCase)))
                    throw new FormatException("時間軸 JSON 含有重複欄位（包含只差大小寫的欄位）。");
                EnsureUniqueFields(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray()) EnsureUniqueFields(item);
        else if (value.ValueKind == JsonValueKind.String)
            _ = value.GetString();
    }

    // Evaluate against observed start events. No prediction or synthetic event can satisfy a CastStart.
    public IReadOnlyList<XaiverTimelineCue> Evaluate(long elapsed, IReadOnlyList<XaiverTimelineCast> casts,
        Action<XaiverTimelineJournalEntry>? observe = null) => Evaluate(elapsed, casts, observe, null);

    internal IReadOnlyList<XaiverTimelineCue> Evaluate(long elapsed, IReadOnlyList<XaiverTimelineCast> casts,
        Action<XaiverTimelineJournalEntry>? observe, IDictionary<int, XaiverTimelineCast?>? resolvedAnchors,
        Action<int>? confirmedPhase = null)
    {
        var output = new List<XaiverTimelineCue>();
        if (IsBuiltInPartyMitigation && !ReferenceOnly || elapsed < 0 || elapsed > MaxTime) return output;
        if (root is not null) Walk(root, 0, elapsed, casts, output, observe);
        long correction = 0;
        long previous = -1;
        bool previousConfirmed = false;
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            var anchor = Math.Max(0, segment.Nominal + correction);
            XaiverTimelineCast? observed = null;
            if (segment.Anchor is { } condition)
            {
                if (resolvedAnchors is not null && resolvedAnchors.TryGetValue(index, out observed))
                {
                    if (!observed.HasValue) { previousConfirmed = false; continue; }
                }
                else
                {
                    if (segment.FollowActualCast && !previousConfirmed)
                    {
                        observe?.Invoke(new($"anchor:{index}", segment.Label, segment.Nominal, null,
                            XaiverTimelineJournalState.WaitingForAnchor, "前一個實際錨點尚未確認；不猜測後續輪次。"));
                        break;
                    }
                    var lower = previous + 1;
                    var upper = elapsed;
                    if (segment.Window is { } window)
                    {
                        lower = Math.Max(lower, anchor - window.Before);
                        upper = Math.Min(upper, anchor + window.After);
                    }
                    observed = segment.FollowActualCast
                        ? ObservedStrict(condition, lower, upper, casts, segment.Occurrence)
                        : Observed(condition, lower, upper, casts);
                }
                if (!observed.HasValue)
                {
                    // A bounded editor rule can expire. Never play the missed section using
                    // a guess; later independent anchors can still use the nominal clock.
                    var waiting = segment.Window is not { } missed || elapsed <= anchor + missed.After;
                    observe?.Invoke(new($"anchor:{index}", segment.Label, segment.Nominal, null,
                        waiting ? XaiverTimelineJournalState.WaitingForAnchor : XaiverTimelineJournalState.AnchorMissed,
                        (waiting ? "尚未觀察到符合條件的同步事件；" : "同步窗結束，略過此段；") + SourceDetail(condition, null)));
                    if (waiting) break;
                    if (resolvedAnchors is not null) resolvedAnchors[index] = null;
                    previousConfirmed = false;
                    continue;
                }
                if (resolvedAnchors is not null) resolvedAnchors[index] = observed;
                anchor = observed.Value.At;
                correction = anchor - segment.Nominal;
            }
            if (anchor > elapsed) break;
            observe?.Invoke(new($"anchor:{index}", segment.Label, segment.Nominal, anchor,
                segment.Anchor is null ? XaiverTimelineJournalState.Nominal : XaiverTimelineJournalState.Synced,
                segment.Anchor is { } triggered ? SourceDetail(triggered, observed) : "", observed?.ActionId ?? 0));
            // Explicit phase boundaries take effect only after a real observed
            // cast from a known source matched the existing sync rule. Nominal
            // anchors, missed windows and independent root cues do not retire a phase.
            if ((segment.Phase || segment.FollowActualCast) && observed is { ActionId: not 0, Source: not 0 })
            {
                output.RemoveAll(cue => cue.SegmentIndex >= 0 && cue.SegmentIndex < index);
                confirmedPhase?.Invoke(index);
            }
            var firstCue = output.Count;
            foreach (var entry in segment.Entries)
                Walk(entry.Tree, anchor + entry.Offset, elapsed, casts, output, observe,
                    entry.Offset == 0 && observed is { ActionId: not 0 } cast ? cast.At : null);
            for (var i = firstCue; i < output.Count; i++)
                output[i] = output[i] with { SegmentIndex = index };
            previous = anchor;
            previousConfirmed = segment.Anchor is { InCombat: true } && observed.HasValue ||
                observed is { ActionId: not 0, Source: not 0 };
        }
        return output.Where(x => x.At >= 0).OrderBy(x => x.At).ThenByDescending(x => x.SkillMode).ThenBy(x => int.Parse(x.Key, CultureInfo.InvariantCulture)).ToArray();
    }

    /// <summary>Nominal rehearsal only; no game observation or action dispatch.</summary>
    public IReadOnlyList<XaiverTimelineCue> ReferenceRehearsal()
    {
        if (!ReferenceOnly) return [];
        var output = new List<XaiverTimelineCue>();
        foreach (var section in segments)
            foreach (var entry in section.Entries)
                Walk(entry.Tree, section.Nominal + entry.Offset, MaxTime, [], output, null);
        return output.OrderBy(x => x.At).ThenByDescending(x => x.SkillMode).ToArray();
    }

    private readonly record struct WalkPosition(long Time, long? CastOnset);

    private static WalkPosition? Walk(Node node, long from, long elapsed, IReadOnlyList<XaiverTimelineCast> casts,
        List<XaiverTimelineCue> output, Action<XaiverTimelineJournalEntry>? observe, long? castOnset = null)
    {
        if (from > elapsed || node.Kind == "blocked") return null;
        switch (node.Kind)
        {
            case "delay":
                return from + node.Delay <= elapsed ? new WalkPosition(from + node.Delay, castOnset) : null;
            case "condition":
                if (node.Trigger is not { } trigger) return null;
                var cast = Observed(trigger, from, elapsed, casts);
                if (!trigger.InCombat && node.JournalKey is { } key)
                    observe?.Invoke(new(key, node.Label, from, cast?.At,
                        cast.HasValue ? XaiverTimelineJournalState.Synced : XaiverTimelineJournalState.WaitingForAnchor,
                        SourceDetail(trigger, cast), cast?.ActionId ?? 0));
                return cast is { } seen ? new WalkPosition(seen.At, trigger.InCombat ? castOnset : seen.At) : null;
            case "parallel":
                var end = new WalkPosition(from, castOnset);
                var allDone = true;
                foreach (var child in node.Children)
                {
                    var done = Walk(child, from, elapsed, casts, output, observe, castOnset);
                    if (done is not { } branch) allDone = false;
                    else if (branch.Time > end.Time || branch.Time == end.Time && branch.CastOnset.HasValue)
                        end = branch;
                }
                return allDone ? end : null;
            default:
                foreach (var cue in node.Cues) output.Add(cue with { At = from, CastOnset = castOnset });
                var cursor = new WalkPosition(from, castOnset);
                foreach (var child in node.Children)
                {
                    if (Walk(child, cursor.Time, elapsed, casts, output, observe, cursor.CastOnset) is not { } next)
                        return null;
                    cursor = next;
                }
                return cursor;
        }
    }

    private static XaiverTimelineCast? Observed(Trigger trigger, long from, long elapsed, IReadOnlyList<XaiverTimelineCast> casts)
    {
        if (trigger.InCombat) return from <= elapsed ? new XaiverTimelineCast(0, from) : null;
        XaiverTimelineCast? match = null;
        foreach (var cast in casts)
            if (cast.At >= from && cast.At <= elapsed && trigger.Actions.Contains(cast.ActionId) &&
                (trigger.NpcNameId == 0 ? cast.Selected : cast.NpcNameId == trigger.NpcNameId) &&
                (!match.HasValue || cast.At < match.Value.At))
                match = cast;
        return match;
    }

    // Opt-in real-event ordering: a name-ID alone is not a source identity.
    // Repeated matches must be observed from the same real actor within the current
    // interval; never infer a skipped cast from elapsed FF Logs reference seconds.
    private static XaiverTimelineCast? ObservedStrict(Trigger trigger, long from, long elapsed,
        IReadOnlyList<XaiverTimelineCast> casts, int occurrence)
    {
        if (trigger.InCombat || trigger.NpcNameId == 0 || occurrence is < 1 or > 12) return null;
        var matches = casts.Where(c => c.Source != 0 && c.NpcNameId == trigger.NpcNameId &&
            c.At >= from && c.At <= elapsed && trigger.Actions.Contains(c.ActionId))
            .OrderBy(c => c.At).ToArray();
        if (matches.Length < occurrence || matches.Select(c => c.Source).Distinct().Count() != 1)
            return null;
        var unique = matches.DistinctBy(c => (c.Source, c.ActionId, c.At)).ToArray();
        return unique.Length >= occurrence ? unique[occurrence - 1] : null;
    }

    private static string SourceDetail(Trigger trigger, XaiverTimelineCast? observed)
    {
        if (trigger.InCombat) return "";
        var expected = trigger.NpcNameId == 0 ? "目前選取的敵對目標" : $"NPC 名稱 ID {trigger.NpcNameId}";
        var detail = $"預期來源：{expected}；技能 ID：{string.Join("|", trigger.Actions)}";
        if (observed is not { } cast) return detail;
        var actual = cast.NpcNameId != 0 ? $"NPC 名稱 ID {cast.NpcNameId}" : "NPC 名稱 ID 未知";
        return $"{detail}；實際來源：{actual}（{(cast.Selected ? "已選取" : "未選取")}）；技能 ID：{cast.ActionId}";
    }

    private sealed record Trigger(bool InCombat, uint[] Actions, uint NpcNameId = 0);
    private sealed record Node(string Kind, long Delay, Trigger? Trigger, Node[] Children, XaiverTimelineCue[] Cues,
        string? JournalKey = null, string Label = "");
    private sealed record SyncWindow(long Before, long After);
    private sealed record Segment(long Nominal, Trigger? Anchor, Entry[] Entries, SyncWindow? Window, string Label, bool Phase, bool FollowActualCast = false, int Occurrence = 1);
    private sealed record Entry(long Offset, Node Tree);
    private static Node Empty(string kind = "serial") => new(kind, 0, null, [], []);

    private sealed class Reader(int maxNodes = MaxNodes)
    {
        private int nodes, identity;
        private bool flatHintScope;
        public List<string> Warnings { get; } = [];
        public List<(XaiverUcobGigaflareIntent Intent, bool Enabled)> ReadGigaflareIntents { get; } = [];
        private void ReadTypedPartyMitigation(JsonElement action,uint territory)
        {
            var e = Field(action,"Event");
            bool ExactInt(string key, int wanted) => Field(e,key).ValueKind==JsonValueKind.Number &&
                Field(e,key).TryGetInt32(out int i) && i==wanted;
            var ordinal = Field(e,"Ordinal");
            if (XaiverPartyRaidwideSpec.For(territory) is not { } spec ||
                e.ValueKind!=JsonValueKind.Object || !ExactInt("Version",1) || !ExactInt("TerritoryId",(int)territory) ||
                !ExactInt("Phase",(int)spec.Phase) || !ExactInt("BossBaseId",(int)spec.BossOid) || !ExactInt("ActionId",(int)spec.Action) ||
                !ExactInt("ExpectedCastMs",spec.CastMs) || Text(Field(e,"Recipient"))!="Party" ||
                ordinal.ValueKind!=JsonValueKind.Number || !ordinal.TryGetInt32(out int order) || order < 1 || order > spec.MaxOrdinal ||
                Text(Field(action,"Policy"))!="ExistingJobMitigation" ||
                Field(action,"Enabled").ValueKind is not (JsonValueKind.Undefined or JsonValueKind.False or JsonValueKind.True) ||
                Field(action,"IsEnabled").ValueKind!=JsonValueKind.Undefined ||
                ReadGigaflareIntents.Any(x=>x.Intent.Ordinal==order) ||
                e.EnumerateObject().Count()!=8 ||
                action.EnumerateObject().Any(p=>p.Name.ToLowerInvariant() is not ("type" or "enabled" or "event" or "policy")))
                throw new FormatException("依職業團減只接受已核對的 P3 十億火光 9942 第1–4輪，、P4 魔導火光 11143 第1–2輪、或 P3 Hello, World 31573 單輪；原生王、領域及讀條長度須精確符合。");
            ReadGigaflareIntents.Add((new(order,territory),Field(action,"Enabled").ValueKind==JsonValueKind.True));
        }


        private void Count()
        {
            if (++nodes > maxNodes && !flatHintScope) throw new FormatException("時間軸節點太多，請拆成較小檔案。");
        }

        private void Warn(string message)
        {
            if (Warnings.Count < 30 && !Warnings.Contains(message)) Warnings.Add(message);
        }

        private static bool Enabled(JsonElement obj) =>
            !DisabledFlag(obj, "Enabled") & !DisabledFlag(obj, "IsEnabled");

        private static bool DisabledFlag(JsonElement obj, string key)
        {
            var value = Field(obj, key);
            if (value.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True or JsonValueKind.False))
                throw new FormatException($"{key} 必須是布林值。");
            return value.ValueKind == JsonValueKind.False;
        }

        public Node ReadNode(JsonElement obj)
        {
            Count();
            if (obj.ValueKind != JsonValueKind.Object)
                throw new FormatException("時間軸節點必須是 JSON 物件。");
            if (!Enabled(obj)) return Empty();
            var type = Text(Field(obj, "Type"))?.ToLowerInvariant() ?? "";
            var name = Label(Text(Field(obj, "Name")), "未命名節點");
            if (type == "delay")
            {
                var delay = Number(Field(obj, "DelayMs"));
                if (!double.IsFinite(delay) || delay is < 0 or > MaxTime)
                    throw new FormatException($"{name}：延遲毫秒必須是 0–3600000 之間的有效數字。");
                return new("delay", (long)Math.Round(delay, MidpointRounding.AwayFromZero), null, [], []);
            }
            if (type == "condition")
            {
                var conditions = Items(obj, "Conditions", "Condition").ToArray();
                var mode = Text(Field(obj, "Mode"))?.ToLowerInvariant();
                if (conditions.Length == 1 && mode is null or "wait" && ReadTrigger(conditions[0]) is { } trigger)
                    return new("condition", 0, trigger, [], [], $"condition:{nodes}", name);
                Warn($"{name}：不支援的等待條件，該序列不會繼續。");
                return Empty("blocked");
            }
            if (type is not ("serial" or "parallel" or "folder" or "action" or ""))
            {
                Warn($"{name}：不支援的節點類型 {Label(type, "未知")}，不會猜測其分支。");
                return Empty("blocked");
            }
            var cues = type == "action" ? Items(obj, "Actions", "Action").SelectMany(x => ReadActions(x, name)).ToArray() : [];
            var childrenField = Field(obj, "Children");
            if (childrenField.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.Array))
                throw new FormatException($"{name}：Children 必須是 JSON 陣列。");
            var children = Array(childrenField).Select(ReadNode).ToArray();
            return new(type == "parallel" ? "parallel" : "serial", 0, null, children, cues);
        }

        public Node ReadWebExport(JsonElement source)
        {
            var children = new List<Node>();
            foreach (var item in Array(source))
            {
                Count();
                var kind = Text(Field(item, "kind")) ?? Text(Field(item, "type"));
                if (kind is "qt-control" or "burst-package") { Warn("舊版網頁匯出的快捷開關 或爆發套件不會執行。"); continue; }
                var at = Milliseconds(Field(item, "timeMs"), 1);
                var cue = Cue(Label(Text(Field(item, "name")), "時間軸提示"), UInt(Field(item, "actionId")), null);
                children.Add(new("serial", 0, null,
                    [new("delay", at, null, [], []), new("serial", 0, null, [], [cue])], []));
            }
            return new("parallel", 0, null, children.ToArray(), []);
        }

        public List<XaiverCountdownNote> Countdown { get; } = [];
        public List<XaiverOpenerAction> OpenerActions { get; } = [];

        public Node ReadOwnEvents(JsonElement top, long duration)
        {
            if (duration <= 0) throw new FormatException("Xaiver 時間軸長度必須大於零。");
            var executeField = Field(top, "executeOpener");
            if (executeField.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True or JsonValueKind.False))
                throw new FormatException("executeOpener 必須是布林值。");
            var execute = True(executeField);
            var opener = Field(top, "opener");
            if (execute && (UInt(Field(Field(top, "Meta"), "JobId")) == 0 ||
                opener.ValueKind != JsonValueKind.Array || opener.GetArrayLength() == 0))
                throw new FormatException("自動起手必須指定 Meta.JobId 並至少安排一格 GCD。");
            var countdown = Field(top, "countdown");
            ReadCountdown(countdown, execute);
            var children = new List<Node>();
            var zeroGcdLead = ReadZeroGcd(Field(top, "zeroGcd"), countdown, opener, duration, children, execute);
            // A notes-only editor draft can explicitly have no opener slots.
            if (opener.ValueKind != JsonValueKind.Undefined &&
                (opener.ValueKind != JsonValueKind.Array || opener.GetArrayLength() > 0))
                ReadOpener(opener, duration, children, execute, zeroGcdLead);
            var events = Field(top, "events");
            if (events.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Array))
                throw new FormatException("events 必須是 JSON 陣列。");
            foreach (var item in Array(events))
            {
                Count();
                var at = Milliseconds(Field(item, "startSeconds"), 1000);
                var length = Milliseconds(Field(item, "durationSeconds"), 1000);
                if (length == 0 || at + length > duration) throw new FormatException("事件超出時間軸長度。");
                AddManualCue(children, at, Label(Text(Field(item, "name")), "時間軸提示"));
            }
            return new("parallel", 0, null, children.ToArray(), []);
        }

        // Pre-pull notes are displayed in the planning panel only. They are never added to the playback tree.
        private void ReadCountdown(JsonElement source, bool execute)
        {
            if (source.ValueKind == JsonValueKind.Undefined) return;
            if (source.ValueKind != JsonValueKind.Array || source.GetArrayLength() > 20)
                throw new FormatException("countdown 必須是至多 20 筆的倒數手動清單。");
            var scheduled = new HashSet<long>();
            foreach (var item in source.EnumerateArray())
            {
                Count();
                var remaining = Milliseconds(Field(item, "secondsRemaining"), 1000);
                if (remaining is <= 0 or > 120_000)
                    throw new FormatException("倒數剩餘秒數必須大於 0，且不得超過 120 秒。");
                var label = RequiredName(Field(item, "name"), "倒數項目");
                if (execute)
                {
                    if (!scheduled.Add(remaining))
                        throw new FormatException("自動起手的同一倒數時間不能安排兩個動作。");
                    if (remaining <= 50) throw new FormatException("自動起手的倒數時間須大於 0.05 秒（以進入戰鬥為零點）。");
                    var itemField = Field(item, "itemId");
                    var actionField = Field(item, "actionId");
                    var hasItem = itemField.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);
                    var hasAction = actionField.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);
                    if (hasItem && hasAction) throw new FormatException("倒數項目只能指定技能或物品其中一項。");
                    var row = UInt(itemField);
                    if (hasItem && row == 0) throw new FormatException("倒數物品 ID 不正確。");
                    if (row != 0)
                    {
                        if (row >= 1_000_000 || OpenerActions.Exists(a => a.Kind == XaiverOpenerActionKind.Item))
                            throw new FormatException("倒數只允許一個爆發藥，itemId 須用普通品質 ID。");
                        OpenerActions.Add(new(-remaining, Math.Min(-50, -remaining + 450),
                            row, label, XaiverOpenerActionKind.Item, true, OptionalBoolean(item, "hq")));
                    }
                    else
                    {
                        var cast = OptionalBoolean(item, "precast");
                        var action = ReadActionRow(item, "倒數項目");
                        OpenerActions.Add(new(-remaining, Math.Min(-50, -remaining + 450), action,
                            label, cast ? XaiverOpenerActionKind.Gcd : XaiverOpenerActionKind.Ability, !cast));
                    }
                }
                Countdown.Add(new(remaining, label));
            }
        }

        private long ReadZeroGcd(JsonElement source, JsonElement countdown, JsonElement opener, long duration,
            List<Node> children, bool execute)
        {
            if (source.ValueKind == JsonValueKind.Undefined) return 0;
            if (source.ValueKind != JsonValueKind.Object)
                throw new FormatException("0GCD 必須是獨立設定物件。");
            if (!OptionalBoolean(source, "enabled")) return 0;
            Count();
            if (opener.ValueKind != JsonValueKind.Array || opener.GetArrayLength() == 0)
                throw new FormatException("啟用 0GCD 時必須至少安排第一個 GCD。");
            if (Array(countdown).Any(row => OptionalBoolean(row, "precast")))
                throw new FormatException("0GCD 不能搭配倒數預讀 GCD；兩者會衝突。");
            var lead = Milliseconds(Field(source, "leadSeconds"), 1000);
            if (lead is < 800 or > 1500 || lead >= duration)
                throw new FormatException("0GCD 預留時間必須為 0.8–1.5 秒。");
            var label = RequiredName(Field(source, "name"), "0GCD 爆發能力技");
            var self = OptionalBoolean(source, "self");
            AddManualCue(children, 0, $"0GCD｜{label}");
            if (execute)
                OpenerActions.Add(new(0, lead, ReadActionRow(source, "0GCD 爆發能力技"), label,
                    XaiverOpenerActionKind.Ability, self, Slot: 0, BeforeFirstGcd: true));
            return lead;
        }

        private void ReadOpener(JsonElement source, long duration, List<Node> children, bool execute, long initialOffset)
        {
            if (source.ValueKind != JsonValueKind.Array || source.GetArrayLength() == 0)
                throw new FormatException("opener 必須是至少一格的 GCD 陣列。");
            long start = initialOffset;
            var slotNumber = 0;
            foreach (var slot in source.EnumerateArray())
            {
                Count();
                slotNumber++;
                var field = $"起手 GCD {slotNumber}";
                var length = Milliseconds(Field(slot, "gcdSeconds"), 1000);
                if (length is < 500 or > 10_000 || start + length > duration)
                    throw new FormatException($"{field}：公冷須為 0.5–10 秒，且整格不得超出規劃長度。");

                var gcdLabel = RequiredName(Field(slot, "gcd"), field);
                AddManualCue(children, start, $"第 {slotNumber} 個 GCD：{gcdLabel}");
                if (execute)
                    OpenerActions.Add(new(start, start + Math.Min(length, 1250), ReadActionRow(slot, field),
                        gcdLabel, XaiverOpenerActionKind.Gcd, OptionalBoolean(slot, "self"), Slot: slotNumber));
                var weaves = Field(slot, "weaves");
                if (weaves.ValueKind != JsonValueKind.Undefined)
                {
                    var limit = XaiverWeaveBudget.IsShortCycle(length / 1000f) ? 1 : 2;
                    if (weaves.ValueKind != JsonValueKind.Array || weaves.GetArrayLength() > limit)
                        throw new FormatException($"{field}：weaves 必須是陣列，這格最多 {limit} 筆插技。");
                    var weaveNumber = 0;
                    long previousOffset = 0;
                    foreach (var weave in weaves.EnumerateArray())
                    {
                        Count();
                        var offset = Milliseconds(Field(weave, "offsetSeconds"), 1000);
                        if (offset <= previousOffset || offset >= length)
                            throw new FormatException($"{field}：插技秒數必須依序遞增，並落在當格公冷內。");
                        previousOffset = offset;
                        var name = RequiredName(Field(weave, "name"), field);
                        AddManualCue(children, start + offset, $"GCD {slotNumber}｜第 {++weaveNumber} 插：{name}");
                        if (execute)
                            OpenerActions.Add(new(start + offset, start + length, ReadActionRow(weave, field),
                                name, XaiverOpenerActionKind.Ability, OptionalBoolean(weave, "self"), Slot: slotNumber));
                    }
                }
                start += length;
            }
        }

        private static bool OptionalBoolean(JsonElement row, string key)
        {
            var value = Field(row, key);
            if (value.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True or JsonValueKind.False))
                throw new FormatException($"{key} 必須是布林值。");
            return True(value);
        }

        private static uint ReadActionRow(JsonElement value, string field)
        {
            var id = UInt(Field(value, "actionId"));
            return id is > 0 and < 1_000_000 ? id :
                throw new FormatException($"{field}：自動起手項目需要有效的 actionId。");
        }

        private void AddManualCue(List<Node> children, long at, string name)
        {
            var cue = Cue(Label(name, "時間軸提示"), 0, null, at);
            children.Add(new("serial", 0, null,
                [new("delay", at, null, [], []), new("serial", 0, null, [], [cue])], []));
        }

        private static string RequiredName(JsonElement value, string field)
        {
            var name = value.ValueKind == JsonValueKind.String ? Label(value.GetString(), "") : "";
            if (string.IsNullOrWhiteSpace(name)) throw new FormatException($"{field}：名稱不可空白。");
            return name;
        }

        public Segment[] ReadSegments(JsonElement sourceAnchors, JsonElement sourceEntries, bool fullFight = false, uint scopedTerritory = 0)
        {
            var anchors = new List<(string Key, string Name, long At, JsonElement Sync, bool Enabled, bool Phase, bool End, uint SourcePhase)>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in Array(sourceAnchors))
            {
                Count();
                if (OptionalBoolean(a, "IsTechnicalAnchor") | OptionalBoolean(a, "IsCommentAnchor")) continue;
                var key = Text(Field(a, "Guid"));
                if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                    throw new FormatException("PTL 錨點 Guid 不可空白或重複。");
                var at = Number(Field(a, "Time")) * 1000;
                if (!double.IsFinite(at) || at is < -600_000 or > MaxTime) throw new FormatException("PTL 錨點時間超出支援範圍。");
                var sync = Field(a, "Sync");
                if (sync.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.Object))
                    throw new FormatException("錨點的 Sync 必須是 JSON 物件。");
                anchors.Add((key, Label(Text(Field(a, "Name")), key), (long)Math.Round(at, MidpointRounding.AwayFromZero), sync,
                    Enabled(a),
                    OptionalBoolean(a, "IsPhaseAnchor"), OptionalBoolean(a, "IsEndAnchor"), UInt(Field(a,"xaiverUltimatePhase"))));
            }
            anchors.Sort((x, y) => x.At.CompareTo(y.At));
            if (anchors.Count < 2 || anchors.Zip(anchors.Skip(1)).Any(pair => pair.First.At == pair.Second.At))
                throw new FormatException("PTL 至少要有兩個時間不同的功能錨點。");
            if (anchors.Any(a => a.End && a.Phase) || anchors.Take(anchors.Count - 1).Any(a => a.End))
                throw new FormatException("PTL 結束錨點必須是最後一個功能錨點，不能同時是階段錨點。");
            if (anchors[0].At != 0 || !string.Equals(Text(Field(anchors[0].Sync, "Type")), "InCombat", StringComparison.OrdinalIgnoreCase))
                Warn("建議將第一個功能錨點設為 0 秒／InCombat；以相容模式讀入。");
            foreach (var a in anchors.Take(anchors.Count - 1))
                if (a.Enabled && string.Equals(Text(Field(a.Sync, "Type")), "CastStart", StringComparison.OrdinalIgnoreCase))
                {
                    if (ReadCastIds(a.Sync) is null)
                        throw new FormatException($"{a.Name}：CastStart 需要有效的正整數技能 ID，可用 | 分隔。");
                    ReadNpcNameId(a.Sync);
                }
            var entries = new Dictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Array(sourceEntries))
            {
                var group = Field(e, "EntryGroup");
                if (group.ValueKind == JsonValueKind.Undefined) group = Field(e, "EntryGroupDef");
                // Only flat FF Logs hints use the serialized-size budget instead of the
                // general execution tree budget. Other rows retain normal safeguards.
                var actions = Field(group, "Actions");
                var flatHint = fullFight && Text(Field(group, "Type")) == "action" &&
                    !Items(group, "Children", "Child").Any() &&
                    actions.ValueKind == JsonValueKind.Array && actions.GetArrayLength() == 1 &&
                    Text(Field(actions[0], "Type")) == "enqueueskill";
                if (!flatHint) Count();
                if (!Enabled(e)) continue;
                var key = Text(Field(e, "StartAnchorGuid"));
                var at = key is not null ? anchors.FindIndex(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) : -1;
                var name = Label(Text(Field(e, "Name")), "未命名事件");
                if (at < 0 || at >= anchors.Count - 1)
                {
                    Warn($"{name}：找不到有效起始錨點，已略過。"); continue;
                }
                var rawOffset = Number(Field(e, "Offset"));
                if (!double.IsFinite(rawOffset) || rawOffset < 0 || rawOffset > 3600)
                {
                    Warn($"{name}：Offset 不可為負數或無效值，已略過。"); continue;
                }
                var offset = (long)Math.Round(rawOffset * 1000, MidpointRounding.AwayFromZero);
                if (offset >= anchors[at + 1].At - anchors[at].At)
                {
                    Warn($"{name}：Offset 必須小於錨點間隔，已略過。"); continue;
                }
                if (group.ValueKind != JsonValueKind.Object) { Warn($"{name}：沒有支援的節點群組。"); continue; }
                if (!entries.TryGetValue(anchors[at].Key, out var list)) entries[anchors[at].Key] = list = [];
                if ((anchors[at].SourcePhase == 0 || anchors[at].SourcePhase == XaiverPartyRaidwideSpec.For(scopedTerritory)?.Phase) && anchors[at].Enabled && Enabled(group) && Text(Field(group,"Type"))?.Equals("action",StringComparison.OrdinalIgnoreCase)==true &&
                    !Items(group,"Children","Child").Any() && Field(group,"Action").ValueKind==JsonValueKind.Undefined &&
                    actions.ValueKind==JsonValueKind.Array)
                    foreach (var action in actions.EnumerateArray())
                        if (Text(Field(action,"Type"))?.Equals("partyMitigationByJob",StringComparison.OrdinalIgnoreCase)==true)
                            ReadTypedPartyMitigation(action,scopedTerritory);
                var before = nodes;
                try { flatHintScope = flatHint; list.Add(new(offset, ReadNode(group))); }
                finally { flatHintScope = false; if (flatHint) nodes = before; }
            }
            var segments = new List<Segment>();
            foreach (var a in anchors.Take(anchors.Count - 1))
            {
                if (a.At < 0)
                {
                    Warn("不播放進入戰鬥前的 PTL 段落；不執行倒數或預拉。"); continue;
                }
                var syncType = a.Enabled ? Text(Field(a.Sync, "Type")) : null;
                var sync = a.Enabled ? ReadTrigger(a.Sync) : null;
                var parameters = Field(a.Sync, "Params");
                var before = Field(a.Sync, "WindowBefore");
                var after = Field(a.Sync, "WindowAfter");
                var follow = a.Enabled && OptionalBoolean(a.Sync, "FollowActualCast");
                if (a.Enabled && string.Equals(syncType, "CastStart", StringComparison.OrdinalIgnoreCase) &&
                    OptionalBoolean(a.Sync, "xaiverFfLogsPrepared") &&
                    sync is not { InCombat: false, NpcNameId: not 0, Actions.Length: 1 })
                    throw new FormatException($"{a.Name}：FF Logs 讀條草稿須先核對明確 NPC 名稱 ID 及單一技能 ID，才能使用。");
                int occurrence = 1;
                var occurrenceField = Field(a.Sync, "CastOccurrence");
                if (follow)
                {
                    if (sync is not { InCombat: false, NpcNameId: not 0, Actions.Length: 1 } ||
                        segments.Count == 0 || segments[^1].Anchor is null)
                        throw new FormatException($"{a.Name}：實際讀條校準須有明確 NPC 名稱 ID、單一技能 ID、CastStart 及前一個實際同步錨點。");
                    if (occurrenceField.ValueKind != JsonValueKind.Undefined &&
                        (occurrenceField.ValueKind != JsonValueKind.Number || !occurrenceField.TryGetInt32(out occurrence) || occurrence is < 1 or > 12))
                        throw new FormatException($"{a.Name}：讀條輪次須為 1–12 的整數。");
                }
                SyncWindow? window = null;
                if (!follow && sync is { InCombat: false } &&
                    (parameters.ValueKind == JsonValueKind.Object || before.ValueKind != JsonValueKind.Undefined ||
                        after.ValueKind != JsonValueKind.Undefined))
                {
                    var left = before.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? 0 : Milliseconds(before, 1000);
                    var right = after.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? 0 : Milliseconds(after, 1000);
                    window = left == 0 && right == 0 ? new(a.Phase ? 10_000 : 2_500, a.Phase ? 10_000 : 2_500) : new(left, right);
                }
                if ((a.Enabled && (True(Field(a.Sync, "IsForceJump")) || !MatchesAnchorTime(a.Sync, "MatchTime", a.At) ||
                    !MatchesAnchorTime(a.Sync, "JumpTargetTime", a.At))) ||
                    (!string.IsNullOrEmpty(syncType) && !syncType.Equals("none", StringComparison.OrdinalIgnoreCase) && sync is null))
                {
                    Warn($"不支援錨點 {syncType} 或強制／自訂跳時；從該錨點起不播放。"); break;
                }
                segments.Add(new(a.At, sync, entries.TryGetValue(a.Key, out var list) ? list.OrderBy(x => x.Offset).ToArray() : [], window, a.Name, a.Phase, follow, occurrence));
            }
            return segments.ToArray();
        }

        private static bool MatchesAnchorTime(JsonElement sync, string field, long anchor)
        {
            var value = Field(sync, field);
            return value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ||
                Math.Abs(Number(value) * 1000 - anchor) < .5;
        }

        private Trigger? ReadTrigger(JsonElement condition)
        {
            var type = Text(Field(condition, "Type"))?.ToLowerInvariant();
            if (OptionalBoolean(condition, "Negate") | OptionalBoolean(condition, "Immediate")) return null;
            if (type == "incombat") return new(true, []);
            if (type != "caststart") return null;
            var npcNameId = ReadNpcNameId(condition);
            var ids = ReadCastIds(condition);
            if (ids is null) return null;
            return new(false, ids, npcNameId);
        }

        private static uint ReadNpcNameId(JsonElement rule)
        {
            uint id = 0;
            foreach (var field in new[] { Field(rule, "NpcNameId"), Field(Field(rule, "Params"), "NpcNameId") })
            {
                if (field.ValueKind == JsonValueKind.Undefined) continue;
                if (field.ValueKind != JsonValueKind.Number || !field.TryGetUInt32(out var next) ||
                    next == 0 || (id != 0 && id != next))
                    throw new FormatException("CastStart 的 NpcNameId 必須是單一有效的正整數 NPC 名稱 ID。");
                id = next;
            }
            return id;
        }

        private static uint[]? ReadCastIds(JsonElement rule)
        {
            var param = Field(rule, "Params");
            var raw = new[] { Text(Field(param, "ActionId")), Text(Field(param, "Regex")),
                Text(Field(rule, "ActionId")), Text(Field(rule, "Regex")) }
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && x != "0");
            var ids = raw?.Split('|').Select(x => uint.TryParse(x.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0).ToArray();
            return ids is { Length: > 0 and <= 30 } && ids.All(x => x != 0) ? ids : null;
        }

        private IEnumerable<XaiverTimelineCue> ReadActions(JsonElement action, string nodeName)
        {
            if (!Enabled(action)) { Count(); yield break; }
            if (string.Equals(Text(Field(action, "Type")), "EnqueueSkillGroup", StringComparison.OrdinalIgnoreCase))
            {
                Count();
                foreach (var row in Array(Field(action, "Skills")))
                {
                    Count();
                    if (!Enabled(row)) continue;
                    var id = UInt(Field(row, "ActionId"));
                    if (id != 0) yield return Cue(nodeName, id, null, job: UInt(Field(row, "JobId")));
                    else Warn($"{nodeName}：技能組含無效的技能 ID，已略過。");
                }
                yield break;
            }
            if (ReadAction(action, nodeName) is { } cue) yield return cue;
        }

        public XaiverTimelineCue? ReadObservedBinding(JsonElement action) => ReadAction(action, "實戰應用");

        private XaiverTimelineCue? ReadAction(JsonElement action, string nodeName)
        {
            Count();
            var type = Text(Field(action, "Type"))?.ToLowerInvariant();
            var param = Field(action, "Params");
            if (type == "partymitigationbyjob") return null; // native observer owns this intent, never nominal seconds.
            if (type is "showhint" or "hint")
                return Cue(Label(Text(Field(action, "Message")) ?? Text(Field(action, "Text")) ??
                    Text(Field(param, "message")) ?? Text(Field(param, "text")), nodeName), 0, null);
            if (type == "hudvisible")
            {
                var field = Field(action, "Visible");
                if (field.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Undefined)
                {
                    var visible = field.ValueKind != JsonValueKind.False;
                    return Cue(visible ? "開啟戰技懸浮窗" : "關閉戰技懸浮窗", 0, null, hudVisible: visible);
                }
                Warn("戰技懸浮窗的 Visible 須為布林值，已略過。");
                return null;
            }
            if (type == "joboptions")
            {
                var job = UInt(Field(action, "JobId"));
                var list = new List<XaiverTimelineJobOption>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var option in Array(Field(action, "Options")).Take(25))
                {
                    var key = Text(Field(option, "Key"));
                    var value = Field(option, "Enabled");
                    if (key is not { Length: > 0 and <= 90 } ||
                        !key.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '-' or '_') ||
                        value.ValueKind is not (JsonValueKind.True or JsonValueKind.False) || !seen.Add(key))
                    {
                        Warn($"{nodeName}：戰技選項格式不正確或重複，整組不套用。");
                        return null;
                    }
                    list.Add(new(key, value.GetBoolean()));
                }
                if (XaiverRoleLab.Find(job).Row != 0 && list.Count is > 0 and <= 24)
                    return Cue(nodeName, 0, null, job: job, jobOptions: list.AsReadOnly());
                Warn($"{nodeName}：請選擇職業及一到 24 個戰技選項。");
                return null;
            }
            if (type is XaiverTimelineBurstControls.HoldType or XaiverTimelineBurstControls.ReleaseType)
            {
                var job=UInt(Field(action,"JobId"));
                var lanes=(XaiverTimelineBurstLane)UInt(Field(action,"Lanes"));
                var trigger=Text(Field(action,"Trigger"));
                var hold=type==XaiverTimelineBurstControls.HoldType;
                var seconds=Field(action,"MaxSeconds");
                var max=seconds.ValueKind==JsonValueKind.Undefined?45d:Number(seconds);
                if(!XaiverTimelineBurstControls.Valid(job,lanes) || trigger is not (null or "" or "Timeline") ||
                    hold&&(!double.IsFinite(max)||max is <1 or >120))
                    throw new FormatException($"{nodeName}：爆發控制須選擇支援的職業／60、120爆發與有限延後時限；團輔觸發只用於已核對 V4。");
                return Cue($"{nodeName}｜{(hold?"延後":"放行")}{XaiverTimelineBurstControls.Label(lanes)}",
                    0,null,job:job) with {BurstControl=new(lanes,hold,hold?(int)Math.Round(max*1000):45_000)};
            }
            if (type is "queueaction" or "forceaction")
            {
                var id = UInt(Field(action, "ActionId"));
                var job = UInt(Field(action, "JobId"));
                if (id is > 0 and < 1_000_000 && XaiverRoleLab.Find(job).Row != 0)
                {
                    var cue = Cue(Label(Text(Field(action, "Name")), nodeName), id, null,
                        skillMode: type == "forceaction" ? XaiverTimelineSkillMode.Force : XaiverTimelineSkillMode.Queue,
                        job: job, liveSkill: true);
                    if (id == XaiverTimelineProvokeTarget.Action)
                    {
                        var destination=UInt(Field(action,"TargetNpcNameId"));
                        if(destination==0) Warn($"{nodeName}：挑釁缺少獨立指定目標，實戰不送出。請編輯挑釁目標 NPC 名稱 ID。");
                        cue=cue with {ProvokeTargetNpcNameId=destination, Label=destination==0
                            ? $"{cue.Label}｜挑釁目標未指定"
                            : $"{cue.Label}｜挑釁目標 NPC {destination}"};
                    }
                    return cue;
                }
                Warn($"{nodeName}：實際送招必須選定一個職業與技能。");
                return null;
            }
            if (type is "action" or "skillhint" or "enqueueskill" or "forceskill" or "queueskill")
            {
                var id = UInt(Field(action, "ActionId"));
                if (id != 0) return Cue(Label(Text(Field(action, "Name")), nodeName), id, null,
                    skillMode: type == "forceskill" ? XaiverTimelineSkillMode.Force :
                        type == "queueskill" ? XaiverTimelineSkillMode.Queue : XaiverTimelineSkillMode.Hint,
                    job: UInt(Field(action, "JobId")));
            }
            if (XaiverTimelineJobNodes.TryRead(type, param, out var songs))
                return Cue($"詩人歌長：{songs.WanderersMinuet}／{songs.MagesBallad}／{songs.ArmysPaeon} 秒", 0, songs);
            Warn($"{nodeName}：未支援的動作 {Label(type, "未知")}，不會執行。");
            return null;
        }

        private XaiverTimelineCue Cue(string name, uint id, XaiverBardSongDurations? songs, long at = 0,
            XaiverTimelineSkillMode skillMode = XaiverTimelineSkillMode.Hint, uint job = 0, bool? hudVisible = null,
            bool liveSkill = false, IReadOnlyList<XaiverTimelineJobOption>? jobOptions = null)
        {
            return new XaiverTimelineCue((++identity).ToString(CultureInfo.InvariantCulture), name, at, id, songs, skillMode, job, hudVisible, liveSkill, jobOptions);
        }
    }

    private static JsonElement Field(JsonElement e, string k)
    {
        if (e.ValueKind != JsonValueKind.Object) return default;
        if (e.TryGetProperty(k, out var v)) return v;
        foreach (var property in e.EnumerateObject())
            if (property.Name.Equals(k, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return default;
    }
    private static bool True(JsonElement e) => e.ValueKind == JsonValueKind.True;
    private static IEnumerable<JsonElement> Array(JsonElement e) =>
        e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];
    private static IEnumerable<JsonElement> Items(JsonElement element, string array, string single)
    {
        var e = Field(element, array);
        var x = Field(element, single);
        return e.ValueKind == JsonValueKind.Array ? Array(e) : x.ValueKind == JsonValueKind.Object ? [x] : [];
    }
    private static string? Text(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Number => e.GetRawText(),
        _ => null
    };
    private static uint UInt(JsonElement e) => uint.TryParse(Text(e), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
    private static double Number(JsonElement e) =>
        double.TryParse(Text(e), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : double.NaN;
    private static long Milliseconds(JsonElement e, int scale)
    {
        var v = Number(e) * scale;
        if (!double.IsFinite(v) || v < 0 || v > MaxTime)
            throw new FormatException("時間或延遲必須是 0–3600 秒內的有效數字。");
        return (long)Math.Round(v, MidpointRounding.AwayFromZero);
    }
    private static string Label(string? s, string fallback)
    {
        if (string.IsNullOrWhiteSpace(s)) return fallback;
        var output = new StringBuilder(120);
        foreach (var scalar in s.Trim().EnumerateRunes())
        {
            if (Rune.IsControl(scalar)) continue;
            if (output.Length + scalar.Utf16SequenceLength > 120) break;
            output.Append(scalar.ToString());
        }
        return output.Length == 0 ? fallback : output.ToString();
    }
}
