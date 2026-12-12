namespace XaiverRotation.Engine;

public readonly record struct XaiverTimelineContext(ulong Actor, uint Job, uint Territory)
{
    public bool IsValid => Actor != 0 && Job != 0 && Territory != 0;
}

public sealed class XaiverTimelinePlayback
{
    private readonly List<XaiverTimelineCast> casts = [];
    private const long CastResampleToleranceMs = 150;
    private readonly HashSet<string> fired = new(StringComparer.Ordinal);
    private readonly Queue<XaiverTimelineCue> recent = new();
    private readonly Dictionary<int, XaiverTimelineCast?> resolvedAnchors = new();
    private XaiverTimelineContext armed;
    private long started = -1;
    private long now;
    private readonly XaiverUcobRaidPreview ucobRaid = new();
    private long ucobLastCombat = -1;
    private int ucobCueId;
    private readonly XaiverUwuRaidPreview uwuRaid = new();
    private long uwuLastCombat = -1;
    private int uwuCueId;
    private readonly XaiverTeaRaidPreview teaRaid = new();
    private long teaLastCombat = -1;
    private int teaCueId;
    private readonly XaiverTopLiveObservation topRaid = new();
    private int topCueId;
    private readonly XaiverDsrRaidPreview dsrRaid = new();
    private int dsrCueId;
    private readonly XaiverFruRaidObserver fruRaid = new();
    private long fruLastCombat = -1;
    private int fruCueId;
    private bool allowBardSettings;
    private bool allowHudSettings;
    private bool allowLiveSkills, allowDmuMechanics;
    private readonly XaiverDmuMechanicPolicy dmuMechanics = new();
    private readonly XaiverDmuOrderedBombObserver dmuBombObserver = new();
    private long lastDmuEvidenceEvaluation = -1, dmuStaySerial, retiredDmuStaySerial;
    public bool DmuStaySuppressesXaiver => dmuStaySerial > 0;
    private bool allowJobOptions;
    private readonly List<XaiverTimelineJobOption> activeJobOptions = [];
    public IReadOnlyList<XaiverTimelineJobOption> JobOptionsFor(uint job) =>
        allowJobOptions && InProgress && !playerDead && armed.Job == job ? activeJobOptions : [];
    private const int LiveSkillCapacity = 8;
    private const int LiveSkillLifetimeMs = 3000;
    private readonly List<XaiverTimelineCue> pendingSkills = [];
    private bool playerDead;
    private readonly List<(long Start, long End)> deathWindows = [];

    public XaiverTimelineJournal Journal { get; } = new();
    public XaiverTimelinePlan? Plan { get; private set; }
    public bool IsArmed => armed.IsValid;
    public bool InProgress => IsArmed && started >= 0;
    public bool MayObserveUcobCutscene => InProgress && Plan?.IsUcobRaidPreview == true && ucobRaid.MayObserveIntermission;
    public bool MayObserveFruCutscene => InProgress && Plan?.IsFruRaidPreview == true && fruRaid.MayHoldIntermission;
    public bool MayObserveTeaCutscene => InProgress && Plan?.IsTeaRaidPreview == true && teaRaid.MayObserveIntermission;
    public long Elapsed => started >= 0 ? Math.Max(0, now - started) : 0;
    public XaiverBardSongDurations? SongOverride { get; private set; }
    public bool? HudOverride { get; private set; }
    public string Status { get; private set; } = "尚未載入規劃。";
    public IReadOnlyList<XaiverTimelineCue> Recent => recent.Reverse().OrderByDescending(x => x.At)
        .ThenByDescending(x => x.SkillMode).ToArray();
    public XaiverTimelineCue? LatestCue => recent.Count > 0 ? Recent[0] : null;

    public void Load(XaiverTimelinePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Stop("已載入，尚未啟動。");
        Plan = plan;
        Journal.Clear();
        recent.Clear();
    }

    public void Unload() => ClearLoadedPlan("已手動卸載時間軸。");

    public void ResetForNewSession() => ClearLoadedPlan("尚未載入規劃。");

    private void ClearLoadedPlan(string message)
    {
        Stop(message);
        Plan = null;
        Journal.Clear();
        now = 0;
        recent.Clear();
    }

    public bool Arm(XaiverTimelineContext context, bool alreadyInCombat, bool useBardSettings = false,
        bool useHudSettings = false, bool useLiveSkills = false, bool useJobOptions = false)
    {
        if (IsArmed) return false;
        if (Plan is { CanArm: false })
        {
            Status = Plan.ReferenceOnly ? "完整絕本時間軸只供編輯與參考，不能預備播放。" :
                "這份時間軸只有手動倒數清單，沒有可預備的播放內容。";
            return false;
        }
        if (alreadyInCombat || Plan is null || !context.IsValid || !Plan.Matches(context.Job, context.Territory))
        {
            Status = "無法預備：請先脫戰，並確認職業、副本和已載入規劃。";
            return false;
        }
        Stop("已預備，等待下一場 PvE 戰鬥。");
        recent.Clear();
        Journal.Clear();
        armed = context;
        allowBardSettings = useBardSettings && context.Job == 23 && !Plan.IsFruRaidPreview && !Plan.IsTopRaidPreview;
        allowHudSettings = useHudSettings && !Plan.IsFruRaidPreview && !Plan.IsTopRaidPreview;
        allowDmuMechanics = useLiveSkills && context.Territory == XaiverDmuMechanicPolicy.Territory &&
            !Plan.ReferenceOnly && !Plan.ExecutesOpener && (Plan.DmuAutoFacing || Plan.DmuAccelerationBomb);
        allowLiveSkills = useLiveSkills && !Plan.ExecutesOpener && Plan.HasLiveSkillNodes;
        allowJobOptions = useJobOptions && Plan.HasJobOptionNodes;
        return true;
    }

    public void Stop(string reason = "規劃已停止。")
    {
        if (IsArmed) Journal.Record(new("session:end", "本次時間軸", 0, InProgress ? Elapsed : null,
            XaiverTimelineJournalState.Cancelled, reason));
        armed = default;
        started = -1;
        casts.Clear();
        fired.Clear();
        resolvedAnchors.Clear();
        recent.Clear();
        deathWindows.Clear();
        ucobRaid.Reset();
        uwuRaid.Reset();
        uwuLastCombat = -1;
        uwuCueId = 0;
        ucobLastCombat = -1;
        ucobCueId = 0;
        teaRaid.Reset();
        teaLastCombat = -1;
        teaCueId = 0;
        topRaid.Reset();
        topCueId = 0;
        fruRaid.Reset();
        fruLastCombat = -1;
        fruCueId = 0;
        dsrRaid.Reset();
        dsrCueId = 0;
        playerDead = false;
        SongOverride = null;
        HudOverride = null;
        allowBardSettings = false;
        allowHudSettings = false;
        allowJobOptions = false;
        activeJobOptions.Clear();
        allowDmuMechanics = false;
        dmuMechanics.Reset();
        dmuBombObserver.Reset();
        lastDmuEvidenceEvaluation = -1;
        dmuStaySerial = retiredDmuStaySerial = 0;
        CancelLiveSkills(reason);
        Status = reason;
    }

    public void Observe(XaiverTimelineContext context, bool inCombat, long tick, bool isPlayerDead = false,
        bool ucobCutscene = false)
    {
        if (!IsArmed) return;
        if (!context.IsValid && ucobCutscene && (MayObserveUcobCutscene || MayObserveTeaCutscene || MayObserveFruCutscene)) context = armed;
        if (context != armed || !context.IsValid)
        {
            Stop("角色、職業、區域或 PvE 狀態變更，規劃已停止。");
            return;
        }
        if (started >= 0 && tick < now) return;
        now = tick;
        if (isPlayerDead != playerDead)
        {
            if (isPlayerDead && started >= 0) deathWindows.Add((tick, long.MaxValue));
            else if (!isPlayerDead && deathWindows.Count > 0 && deathWindows[^1].End == long.MaxValue)
                deathWindows[^1] = (deathWindows[^1].Start, tick);
        }
        playerDead = isPlayerDead;
        if (playerDead)
        {
            ClearPendingSkills("角色倒下，清除未送出的技能。");
            activeJobOptions.Clear();
            recent.Clear();
            if (started < 0) return;
            Status = "角色倒下：暫停個人提示，保留本場時間。";
        }
        if (Plan?.IsUcobRaidPreview == true && inCombat) ucobLastCombat = tick;
        if (Plan?.IsTeaRaidPreview == true && inCombat) teaLastCombat = tick;
        if (Plan?.IsFruRaidPreview == true && inCombat) fruLastCombat = tick;
        if (Plan?.IsUwuRaidPreview == true && inCombat) uwuLastCombat = tick;
        var holdUwu = Plan?.IsUwuRaidPreview == true && uwuRaid.MayHoldIntermission && uwuLastCombat >= 0 &&
            tick - uwuLastCombat is >= 0 and <= 90_000;
        var holdFru = MayObserveFruCutscene && fruLastCombat >= 0 && tick - fruLastCombat is >= 0 and <= 120_000;
        if (!inCombat && !playerDead && !holdUwu && !holdFru && !(MayObserveUcobCutscene && ucobLastCombat >= 0 &&
            tick - ucobLastCombat is >= 0 and <= 90_000) &&
            !(MayObserveTeaCutscene && teaLastCombat >= 0 && tick - teaLastCombat is >= 0 and <= 90_000))
        {
            if (started >= 0) Stop("已離開戰鬥，規劃停止。本場的歌長覆寫已清除。");
            return;
        }
        if (started < 0)
        {
            started = tick;
            Status = "播放中：按時間和實際讀條觸發。";
        }
        if (!playerDead) Status = "播放中：按時間和實際讀條觸發。";
        if (Elapsed > 3_600_000) Stop("已到一小時播放上限。");
    }

    public bool ObserveDmuOrderedEvent(in XaiverDmuOrderedEvent observation) =>
        allowDmuMechanics && InProgress && !playerDead && Plan?.DmuAccelerationBomb == true &&
        observation.LocalPlayer == armed.Actor && observation.Territory == armed.Territory &&
        observation.Tick >= Math.Max(now, lastDmuEvidenceEvaluation) && dmuBombObserver.Observe(observation);

    // Runtime support is deliberately pause-only. It never issues input or
    // changes settings. An ordered native event producer is required to arm it.
    public void UpdateDmuStaySuppression(XaiverTimelineContext context, long tick)
    {
        if (!allowDmuMechanics || !InProgress || Plan?.DmuAccelerationBomb != true ||
            context != armed || tick < Math.Max(now, lastDmuEvidenceEvaluation)) return;
        lastDmuEvidenceEvaluation = tick;
        var receipt = dmuBombObserver.Read(tick);
        if (playerDead || dmuBombObserver.EvidenceInvalid)
        {
            retiredDmuStaySerial = Math.Max(retiredDmuStaySerial, Math.Max(dmuStaySerial, receipt.Serial));
            dmuStaySerial = 0;
        }
        else if (dmuStaySerial > 0 && receipt.VerifiedResolvedSerial == dmuStaySerial)
        {
            retiredDmuStaySerial = dmuStaySerial;
            dmuStaySerial = 0;
        }
        else if (dmuStaySerial == 0 && receipt.Serial > retiredDmuStaySerial && receipt.Remaining <= 1.5f &&
            XaiverDmuMechanicPolicy.Mode(receipt) == XaiverDmuBombMode.Stay)
        {
            dmuStaySerial = receipt.Serial;
            ClearPendingSkills("妖星：確認靜止炸彈，略過未送出的技能。");
        }
    }

    public XaiverDmuControlIntent EvaluateObservedDmuControl(in XaiverDmuMechanicFrame frame,
        ReadOnlySpan<XaiverDmuGazeEye> eyes)
    {
        if (!allowDmuMechanics || !InProgress || frame.Player != armed.Actor ||
            frame.Territory != armed.Territory || frame.Now < Math.Max(now, lastDmuEvidenceEvaluation)) return default;
        lastDmuEvidenceEvaluation = frame.Now;
        var validated = frame with
        {
            Bomb = dmuBombObserver.Read(frame.Now),
            EvidenceInvalid = frame.EvidenceInvalid || dmuBombObserver.EvidenceInvalid
        };
        return EvaluateDmuControl(validated, eyes);
    }

    public XaiverDmuControlIntent EvaluateDmuControl(in XaiverDmuMechanicFrame frame,
        ReadOnlySpan<XaiverDmuGazeEye> eyes)
    {
        if (!allowDmuMechanics || !InProgress || Plan is not { } plan ||
            frame.Player != armed.Actor || frame.Territory != armed.Territory || frame.Now < now) return default;
        var checkedFrame = playerDead ? frame with { Dead = true } : frame;
        return dmuMechanics.Step(checkedFrame, eyes, plan.DmuAutoFacing, plan.DmuAccelerationBomb);
    }

    public void RecordCast(uint actionId, long onsetTick, ulong source = 0, uint npcNameId = 0, bool selected = true)
    {
        if (!InProgress || Plan?.WatchesCast(npcNameId, actionId, selected) != true ||
            (!selected && source == 0) || onsetTick < started || onsetTick > now)
            return;
        // Target switches can make the observer rediscover the same cast with a
        // slightly different onset estimate. Keep genuine recasts and other targets.
        var elapsedOnset = onsetTick - started;
        for (var i = 0; i < casts.Count; i++)
        {
            var cast = casts[i];
            if (cast.Source != source || cast.NpcNameId != npcNameId || cast.ActionId != actionId ||
                Math.Abs(cast.At - elapsedOnset) > (source == 0 ? 0 : CastResampleToleranceMs))
                continue;
            // A previously observed scoped cast can subsequently become the selected
            // target's real cast. Keep the original onset and permit legacy matching.
            if (selected && !cast.Selected) casts[i] = cast with { Selected = true };
            return;
        }
        if (casts.Count >= 512) { Stop("讀條同步事件超過上限，已停止。"); return; }
        casts.Add(new(actionId, elapsedOnset, source, npcNameId, selected));
    }

    public void Process()
    {
        if (!InProgress || Plan is null || Plan.IsObservedRaidPreview) return;
        foreach (var item in Plan.Evaluate(Elapsed, casts, Journal.Record, resolvedAnchors))
        {
            var cue = item;
            if (!fired.Add(cue.Key) || (cue.Job != 0 && cue.Job != armed.Job)) continue;
            // No burst of late prompts or setting changes after a stall, late cast detection, or resync.
            if (Elapsed - cue.At > 1800)
            {
                Journal.Record(new($"cue:{cue.Key}", cue.Label, cue.At, Elapsed,
                    XaiverTimelineJournalState.Expired, "觀察時間已超過提示時限，未補發。", cue.ActionId));
                continue;
            }
            // Preserve the globally synchronized cast even when its personal
            // cue must expire. The death interval ends at the first living tick.
            var castDuringDeath = cue.CastOnset is { } onset && IsDuringDeathWindow(started + onset);
            if (playerDead || castDuringDeath || IsDuringDeathWindow(started + cue.At))
            {
                Journal.Record(new($"cue:{cue.Key}", cue.Label, cue.At, Elapsed,
                    XaiverTimelineJournalState.Expired, "角色倒下期間的舊提示未補發。", cue.ActionId));
                continue;
            }
            if (cue.SongDurations.HasValue)
            {
                if (allowBardSettings) SongOverride = cue.SongDurations;
                else cue = cue with { Label = $"未套用：{cue.Label}" };
            }
            if (cue.HudVisible is { } visible)
            {
                if (allowHudSettings) HudOverride = visible;
                else cue = cue with { Label = $"未套用：{cue.Label}" };
            }
            ApplyCueActions(ref cue);
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(cue);
        }
    }


    public void ObserveUcobRaid(IReadOnlyList<XaiverUcobActor> actors, bool downForCount, bool cutscene)
    {
        if (!InProgress || Plan?.IsUcobRaidPreview != true) return;
        if (cutscene) recent.Clear();
        // Read the transition even if it suppresses this player's hints.
        if (ucobLastCombat < 0 || now - ucobLastCombat > 90_000)
        {
            Stop("絕巴哈實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observations = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        foreach (var signal in ucobRaid.Observe(Elapsed, observations, downForCount, cutscene, playerDead))
        {
            var key = $"ucob-live:{++ucobCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用完整參考軸刻度", signal.Action));
            TriggerObservedBindings(signal.Action, key);
        }
        Status = playerDead || cutscene ? "絕巴哈實戰觀察：保留階段，暫停個人提示。" : ucobRaid.Phase == 0 ? "絕巴哈實戰觀察：等待雙塔尼亞可選取。" :
            $"絕巴哈實戰觀察 P{ucobRaid.Phase}｜僅觀察已接線的讀條與可選取；完整清單供參考。";
    }

    public void ObserveUwuRaid(IReadOnlyList<XaiverUwuActor> actors)
    {
        if (!InProgress || Plan?.IsUwuRaidPreview != true) return;
        if (uwuLastCombat < 0 || now - uwuLastCombat > 90_000)
        {
            Stop("絕神兵實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        foreach (var signal in uwuRaid.Observe(Elapsed, observed, playerDead))
        {
            var key = $"uwu-live:{++uwuCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "只依觀察到的可選取或讀條", signal.Action));
            TriggerObservedBindings(signal.Action, key);
        }
        Status = playerDead ? "絕神兵實戰觀察：保留階段，暫停個人提示。" : uwuRaid.Phase == 0 ?
            "絕神兵實戰觀察：等待迦樓羅可選取。" :
            $"絕神兵實戰觀察 P{uwuRaid.Phase}｜只提示已支援讀條。";
    }

    public void ObserveTopRaid(IReadOnlyList<XaiverTopActor> actors)
    {
        if (!InProgress || Plan?.IsTopRaidPreview != true) return;
        foreach (var signal in topRaid.Observe(actors, Elapsed, playerDead, onset => IsDuringDeathWindow(started + onset)))
        {
            var key = $"top-live:{++topCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察讀條或可選取；不使用戰報刻度", signal.Action));
            TriggerObservedBindings(signal.Action, key);
        }
        Status = playerDead ? "絕歐米茄實戰觀察：保留階段，暫停個人提示。" : topRaid.Stage switch
        {
            XaiverTopStage.HelloWorldPhase => "絕歐米茄 P3｜只提示已核對的讀條。",
            XaiverTopStage.ThreeTrios => "絕歐米茄 P5｜只觀察三運起點與可選取。",
            XaiverTopStage.WaitingForAlpha => "絕歐米茄｜等待阿爾法歐米茄可選取。",
            XaiverTopStage.TransitionFailed => "絕歐米茄｜盲信轉場失敗，不進 P6。",
            XaiverTopStage.Alpha => "絕歐米茄 P6｜只觀察可選取與宇宙記憶。",
            _ => "絕歐米茄實戰觀察：等待 P3 首領可選取。"
        };
    }

    public void ObserveTeaRaid(IReadOnlyList<XaiverTeaActor> actors, bool cutscene)
    {
        if (!InProgress || Plan?.IsTeaRaidPreview != true) return;
        if (cutscene) recent.Clear();
        if (teaLastCombat < 0 || now - teaLastCombat > 90_000)
        {
            Stop("絕亞歷山大實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        foreach (var signal in teaRaid.Observe(Elapsed, observed, playerDead, cutscene))
        {
            var key = $"tea-live:{++teaCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用 FFLogs 刻度或分期", signal.Action));
            TriggerObservedBindings(signal.Action, key);
        }
        Status = playerDead || cutscene ? "絕亞歷山大實戰觀察：保留階段，暫停個人提示。" :
            $"絕亞歷山大實戰觀察 P{teaRaid.Phase}｜只提示已核對的讀條與可選取；完整清單供參考。";
    }

    public void ObserveDsrRaid(IReadOnlyList<XaiverDsrActor> actors)
    {
        if (!InProgress || Plan?.IsDsrRaidPreview != true) return;
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        foreach (var signal in dsrRaid.Observe(Elapsed, observed, playerDead))
        {
            var key = $"dsr-live:{++dsrCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "副本角色及讀條直接觀察；不推算轉場或可選取", signal.Action));
            TriggerObservedBindings(signal.Action, key);
        }
        Status = playerDead ? "絕龍詩實戰觀察：保留本場，暫停個人提示。" :
            dsrRaid.LatestObservedPhase == 0 ? "絕龍詩實戰觀察：等待支援的讀條。" :
            $"絕龍詩實戰觀察：最近讀條屬 P{dsrRaid.LatestObservedPhase}，不代表轉場已完成。";
    }

    public void ObserveFruRaid(IReadOnlyList<XaiverFruActor> actors, bool cutscene)
    {
        if (!InProgress || Plan?.IsFruRaidPreview != true) return;
        if (cutscene) recent.Clear();
        if (fruLastCombat < 0 || now - fruLastCombat > 120_000)
        {
            Stop("絕伊甸實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        foreach (var signal in fruRaid.Observe(Elapsed, observed, playerDead || cutscene))
        {
            var key = $"fru-live:{++fruCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Name, Elapsed, 0, null));
            Journal.Record(new(key, signal.Name, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用 FFLogs 刻度或分期", signal.ActionId));
            TriggerObservedBindings(signal.ActionId, key);
        }
        Status = playerDead || cutscene ? "絕伊甸實戰觀察：保留階段，暫停個人提示。" : fruRaid.Phase switch
        {
            FruReadOnlyPhase.AwaitingP1 => "絕伊甸實戰觀察：等待 P1 王可選取。",
            FruReadOnlyPhase.CrystalIntermission => "絕伊甸冰幕過場：未收到同一冰幕死亡及 P3 蓋婭可選取前，不推進。",
            _ => $"絕伊甸實戰觀察 {fruRaid.Phase}｜只提示已支援讀條；未接瞬發與個人結算。"
        };
    }

    private void TriggerObservedBindings(uint trigger, string observationKey)
    {
        if (trigger == 0 || Plan is null || playerDead || (!allowLiveSkills && !allowJobOptions)) return;
        foreach (var binding in Plan.RaidBindings)
        {
            if (binding.TriggerAction != trigger || binding.Cue.Job != armed.Job) continue;
            var cue = binding.Cue with { At = Elapsed, Key = $"{observationKey}:{binding.Cue.Key}" };
            ApplyCueActions(ref cue);
        }
    }

    private void ApplyCueActions(ref XaiverTimelineCue cue)
    {
        if (cue.JobOptions is { } options)
        {
            if (allowJobOptions)
            {
                foreach (var option in options)
                {
                    activeJobOptions.RemoveAll(x => x.Key == option.Key);
                    if (activeJobOptions.Count == 128) activeJobOptions.RemoveAt(0);
                    activeJobOptions.Add(option);
                }
            }
            else cue = cue with { Label = $"未套用戰技選項：{cue.Label}" };
        }
        if (cue.LiveSkill && allowLiveSkills)
        {
            if (DmuStaySuppressesXaiver)
            {
                RecordLiveSkill(cue, XaiverTimelineJournalState.Cancelled, "妖星：靜止炸彈期間，不補送此技能。");
                return;
            }
            if (pendingSkills.Count == LiveSkillCapacity)
                RecordLiveSkill(cue, XaiverTimelineJournalState.Cancelled, "佇列已滿，未加入。");
            else
            {
                int firstNormal = cue.SkillMode == XaiverTimelineSkillMode.Force
                    ? pendingSkills.FindIndex(x => x.SkillMode != XaiverTimelineSkillMode.Force) : -1;
                if (firstNormal < 0) pendingSkills.Add(cue);
                else pendingSkills.Insert(firstNormal, cue);
                RecordLiveSkill(cue, XaiverTimelineJournalState.WaitingForTime, "已加入技能佇列。");
            }
        }
    }

    public XaiverTimelineCue? NextLiveSkill()
    {
        if (!allowLiveSkills || !InProgress || playerDead || DmuStaySuppressesXaiver) return null;
        for (var i = pendingSkills.Count - 1; i >= 0; i--)
        {
            var cue = pendingSkills[i];
            if (Elapsed - cue.At <= LiveSkillLifetimeMs) continue;
            RecordLiveSkill(cue, XaiverTimelineJournalState.Expired, "技能佇列已過期，未補放。");
            pendingSkills.RemoveAt(i);
        }
        return pendingSkills.Count > 0 ? pendingSkills[0] : null;
    }

    public void FinishLiveSkill(XaiverTimelineCue cue, bool accepted, string detail)
    {
        if (!pendingSkills.Remove(cue)) return;
        RecordLiveSkill(cue, accepted ? XaiverTimelineJournalState.Accepted : XaiverTimelineJournalState.Rejected, detail);
    }

    public void CancelLiveSkills(string reason)
    {
        allowLiveSkills = false;
        ClearPendingSkills(reason);
    }

    private void ClearPendingSkills(string reason)
    {
        foreach (var cue in pendingSkills) RecordLiveSkill(cue, XaiverTimelineJournalState.Cancelled, reason);
        pendingSkills.Clear();
    }

    private void RecordLiveSkill(XaiverTimelineCue cue, XaiverTimelineJournalState state, string detail) =>
        Journal.Record(new($"live-skill:{cue.Key}", cue.Label, cue.At, InProgress ? Elapsed : null, state, detail, cue.ActionId));

    private bool IsDuringDeathWindow(long tick)
    {
        for (var i = deathWindows.Count - 1; i >= 0; i--)
        {
            var window = deathWindows[i];
            if (tick >= window.End) return false;
            if (tick >= window.Start) return true;
        }
        return false;
    }
}
