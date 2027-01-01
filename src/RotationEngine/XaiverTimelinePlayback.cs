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
    private XaiverTimelineContext autoHintContext;
    private XaiverDrkContinuousPull? drkContinuous;
    private XaiverDrkPendingLoad? drkPendingLoad;
    public bool IsDrkPendingLoad => drkPendingLoad is not null;
    public bool HasDrkAuthorization => IsDrkContinuousEnabled || IsDrkPendingLoad;
    public bool RequestDrkLoad(XaiverDrkLoadContext context, bool inCombat, long tick)
    {
        if (IsArmed || IsAutoFollowEnabled || HasDrkAuthorization || inCombat || tick < 0 ||
            !SupportsDrkContinuous(Plan) || !context.CanRequest) return false;
        drkPendingLoad = new(context, Plan!, tick);
        Status = "已載入並允許黑騎 V3 本次副本；等待指定副本、八人身份、原循環與脫戰確認。";
        return true;
    }
    public void OnDrkTerritoryChanged(uint territory)
    {
        if (IsDrkContinuousEnabled || drkPendingLoad is { } pending && !pending.AllowsTerritoryChange(territory))
            CancelDrkContinuous("區域已變更；黑騎連續戰鬥授權已撤銷。");
    }
    public void ObserveDrkLoad(XaiverDrkLoadContext context, XaiverDrkContinuousScope? scope,
        bool inCombat, bool alive, bool rotationEnabled, long tick)
    {
        if (drkPendingLoad is not { } pending) return;
        var result = pending.Observe(context, scope, Plan, tick);
        if (result == XaiverDrkPendingDecision.Revoke)
        {
            Stop("黑騎 V3 載入授權已撤銷：角色、區域、隊伍或時間軸已變更。"); return;
        }
        if (result != XaiverDrkPendingDecision.Bind || !alive || inCombat || !rotationEnabled) return;
        drkPendingLoad = null;
        if (!EnableDrkContinuous(scope, false, true, true, tick))
            Stop("黑騎 V3 無法安全啟用，請重新載入。");
    }
    private bool scopedMitigation, scopedGoldenGap;
    private int scopedMornOrdinal;
    private long scopedMornOnset = -1, lastVeilAcceptedAt = -1;
    private const long VeilRecastFloorMs = 90_000;
    private readonly Dictionary<(uint Phase, uint Cast), (ulong Boss, int Ordinal, long Onset)> scopedDefenseOrdinals = [];
    private readonly HashSet<uint> scopedDefenseInvalid = [];
    private long scopedDefenseSampleAt = -1;
    private long scopedGoldenObservationAt = -1;
    private long lastSheltronAcceptedAt = -1;
    private long autoHintIdleTick = -1;
    private const long AutoHintCombatEdgeMaxMs = 500;
    private long started = -1;
    private long now;
    private readonly XaiverUcobRaidPreview ucobRaid = new();
    private readonly XaiverUcobMitigationOccurrences drkOccurrences = new();
    private readonly HashSet<(int Ordinal,uint Action)> drkP4Accepted = [];
    private readonly XaiverUcobChartCalibration drkChartCalibration = new();
    public IReadOnlyList<XaiverUcobChartCalibration.Evidence> UcobChartEvidence => drkChartCalibration.Snapshot;
    public IReadOnlyList<XaiverUcobChartCalibration.PhaseEvidence> UcobChartPhases => drkChartCalibration.Phases;
    public XaiverUcobObservedOutputWindow.Snapshot UcobOutputWindow => ucobRaid.ReadOutputWindow(Elapsed);
    private readonly XaiverUcobGigaflareReference gigaflareReference = new();
    private readonly XaiverUwuTankPurgeReference uwuPurgeReference = new();
    private readonly XaiverTopHelloWorldReference topHelloReference = new();
    private readonly XaiverFruBurnishedGloryReference fruGloryReference = new();
    private readonly XaiverTeaCascadeReference teaCascadeReference = new();
    private readonly XaiverDsrHoliestReference dsrHoliestReference = new();
    private int lastGigaflareReference;
    private ulong gigaflarePull;
    private XaiverUcobGigaflareLease? gigaflareCurrent;
    private readonly HashSet<int> gigaflareAccepted = [];

    private bool drkNativeCombat;
    private readonly XaiverUcobDrkOpeningControl drkOpening = new();
    private XaiverRaidMitigationTicket? drkSoloReadyTicket;
    private long drkSoloReadyAt = -1;
    private long ucobLastCombat = -1;
    private int ucobCueId;
    private ulong bindingPull, bindingAttackWindow = 1, bindingPersonalEpoch = 1;
    private bool observedBindingInCombat;
    private uint observedBindingPhase;
    private XaiverRaidLiveBoss observedBindingBoss;
    private long observedBindingSampleAt = -1;
    private bool HasObservedBossBindings => Plan?.RaidBindings.Any(x => x.RequireObservedBoss) == true;
    private XaiverRaidExecutionEpoch ExecutionEpoch =>
        new(armed.Territory, bindingPull, observedBindingPhase, bindingAttackWindow, bindingPersonalEpoch);
    private readonly XaiverUwuRaidPreview uwuRaid = new();
    private long uwuLastCombat = -1;
    private int uwuCueId;
    private readonly XaiverTeaRaidPreview teaRaid = new();
    private long teaLastCombat = -1;
    private int teaCueId;
    private readonly XaiverTopLiveObservation topRaid = new();
    private int topCueId;
    private readonly XaiverDsrRaidPreview dsrRaid = new();
    private long dsrLastCombat = -1;
    private int dsrCueId;
    private readonly XaiverFruRaidObserver fruRaid = new();
    private long fruLastCombat = -1;
    private int fruCueId;
    private bool allowBardSettings;
    private bool allowHudSettings;
    private bool allowLiveSkills;
    private bool allowJobOptions;
    private readonly List<XaiverTimelineJobOption> activeJobOptions = [];
    private readonly Dictionary<XaiverTimelineBurstLane,(long Ends,int Segment)> activeBurstHolds = [];
    public XaiverTimelineBurstLane ActiveBurstHold(uint job)
    {
        if(!InProgress || playerDead || armed.Job!=job || !drkNativeCombat)return 0;
        var lanes=XaiverTimelineBurstLane.None;
        if(allowJobOptions)
            foreach(var (lane,lease) in activeBurstHolds)
                if(Elapsed<lease.Ends)lanes|=lane;
        if(job==32 && DrkOpeningState==XaiverUcobDrkOpeningState.WaitingForTeam)
            lanes|=Plan?.DrkOpeningNodes.Lanes??0;
        return lanes;
    }
    public IReadOnlyList<XaiverTimelineJobOption> JobOptionsFor(uint job)
    {
        var previous=allowJobOptions && InProgress && !playerDead && armed.Job==job ? activeJobOptions : [];
        var lanes=ActiveBurstHold(job);
        if(lanes==XaiverTimelineBurstLane.None)return previous;
        var hold=XaiverTimelineBurstControls.Overrides(job,lanes);
        if(hold.Count==0)return previous;
        if(previous.Count==0)return hold;
        // Narrow temporary off values take priority over other timeline toggles;
        // removing this lease simply restores the previous/saved values.
        return previous.Concat(hold).ToArray();
    }
    private const int LiveSkillCapacity = 8;
    private const int LiveSkillLifetimeMs = 3000;
    private readonly List<XaiverTimelineCue> pendingSkills = [];
    private bool playerDead;
    private readonly List<(long Start, long End)> deathWindows = [];

    public XaiverTimelineJournal Journal { get; } = new();
    public XaiverTimelinePlan? Plan { get; private set; }
    public bool IsDrkContinuousEnabled=>drkContinuous is not null;
    public XaiverDrkContinuousStage? DrkContinuousStage=>drkContinuous?.Stage;
    public bool DrkContinuousMayAwaitWipe=>drkContinuous?.MayAwaitWipe==true;
    public bool DrkContinuousMayWaitRotation=>drkContinuous?.MayWaitRotation==true;
    public static bool SupportsDrkContinuous(XaiverTimelinePlan? plan)=>XaiverDrkContinuousPull.Supports(plan);
    public bool EnableDrkContinuous(XaiverDrkContinuousScope? scope,bool inCombat,bool alive,bool rotationEnabled,long tick)
    {
        if(IsArmed||IsAutoFollowEnabled||IsDrkContinuousEnabled||inCombat||!alive||!rotationEnabled||
            tick<0||scope is not { Valid:true } verified||!SupportsDrkContinuous(Plan))return false;
        drkContinuous=new(verified,Plan!,tick);
        Status="已允許本次絕巴哈連續戰鬥；等待確認脫戰後進戰。";
        return true;
    }
    public void CancelDrkContinuous(string reason)
    {
        if(HasDrkAuthorization)Stop(reason);
    }
    public bool ConfirmDrkContinuousWipe(XaiverDrkContinuousScope? scope,long tick)
    {
        if(drkContinuous is not { } session)return false;
        if(!session.ConfirmWipe(scope,Plan,tick))
        {
            Stop("連續戰鬥：團滅時身分／隊伍／時間軸未確認，已撤銷。");return false;
        }
        Stop("已確認團滅；原本場技能、錨點、輪次全部重置。");
        drkContinuous=session;
        Status="已確認團滅，等待原循環重新啟用及確認脫戰；不重啟循環。";
        return true;
    }
    public void ObserveDrkContinuous(XaiverDrkContinuousScope? scope,bool inCombat,bool alive,bool rotationEnabled,
        bool recognizedIntermission,long tick)
    {
        if(drkContinuous is not { } session)return;
        switch(session.Observe(scope,Plan,inCombat,alive,rotationEnabled,recognizedIntermission,tick))
        {
            case XaiverDrkContinuousDecision.Revoke:
                Stop("連續戰鬥授權已撤銷：角色、隊伍、時間軸、循環或戰鬥邊緣失效。");break;
            case XaiverDrkContinuousDecision.ResetCurrentPull:
                Stop("戰鬥中止／角色倒下：已取消本場技能；只等待短暫且確定的原生團滅。");drkContinuous=session;break;
            case XaiverDrkContinuousDecision.Arm:
                if(scope is { } current && Arm(current.Context,false,useLiveSkills:true))drkContinuous=session;
                else Stop("連續戰鬥：無法安全預備新一場，已撤銷。");
                break;
        }
    }
    public bool IsArmed => armed.IsValid;
    public bool IsAutoFollowEnabled => autoHintContext.IsValid;
    public bool IsAutoHintEnabled => IsAutoFollowEnabled && !scopedMitigation;
    public bool IsUcobPldStAutoMitigation => IsAutoFollowEnabled && scopedMitigation;
    public bool InProgress => IsArmed && started >= 0;
    public bool MayObserveUcobCutscene => InProgress && Plan?.IsUcobRaidPreview == true && ucobRaid.MayObserveIntermission;
    public XaiverUcobRotationWitness? ReadUcobRotationWitness(XaiverTimelineContext context,long tick)
    {
        if(!InProgress || armed!=context || playerDead || HasDrkAuthorization ||
            Plan is not {IsUcobRaidPreview:true,ReferenceOnly:false,ExecutesOpener:false,HasLiveSkillNodes:false,HasJobOptionNodes:false} plan ||
            allowLiveSkills || scopedMitigation || allowJobOptions ||
            ucobRaid.ReadRotationTransition(Elapsed) is not {} proof) return null;
        var witness=new XaiverUcobRotationWitness(plan,started,proof with {SampleAt=started+proof.SampleAt});
        return witness.Fresh(tick)?witness:null;
    }
    public bool MayObserveDsrCutscene => InProgress && Plan?.IsDsrRaidPreview == true && dsrRaid.MayHoldIntermission;
    public bool MayObserveFruCutscene => InProgress && Plan?.IsFruRaidPreview == true && fruRaid.MayHoldIntermission;
    public bool MayObserveTeaCutscene => InProgress && Plan?.IsTeaRaidPreview == true && teaRaid.MayObserveIntermission;
    public long Elapsed => started >= 0 ? Math.Max(0, now - started) : 0;
    public XaiverBardSongDurations? SongOverride { get; private set; }
    public bool? HudOverride { get; private set; }
    public string Status { get; private set; } = "尚未載入規劃。";
    public IReadOnlyList<XaiverTimelineCue> Recent => recent.Reverse().OrderByDescending(x => x.At)
        .ThenByDescending(x => x.SkillMode).ToArray();
    // Read-only effect surface; original recent text/journal/dispatch are independent.
    public IReadOnlyList<XaiverTimelineNotice.Row> ActiveNotices(long tick, int rows = XaiverTimelineNotice.MaxRows) =>
        InProgress && !playerDead && drkNativeCombat && tick >= now && tick-now <= 500
            ? XaiverTimelineNotice.Read(Recent, Elapsed + (tick-now), rows) : [];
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
        allowLiveSkills = useLiveSkills && !Plan.ExecutesOpener && Plan.HasLiveSkillNodes;
        allowJobOptions = useJobOptions && Plan.HasJobOptionNodes;
        return true;
    }

    public bool EnableAutoHints(XaiverTimelineContext context, bool alreadyInCombat)
    {
        if (IsArmed || IsAutoFollowEnabled || alreadyInCombat || !context.IsValid ||
            Plan is not { CanAutoFollowHints: true } plan || plan.Job != context.Job || plan.Territory != context.Territory)
            return false;
        autoHintContext = context;
        autoHintIdleTick = -1; // Only a fresh framework observation can establish the edge.
        Status = "已啟用自動提示，等待下一場新戰鬥。";
        return true;
    }

    public bool EnableUcobPldStAutoMitigation(XaiverTimelineContext context, bool alreadyInCombat)
    {
        if (IsArmed || IsAutoFollowEnabled || alreadyInCombat || !context.IsValid ||
            Plan is not { IsUcobPldStMitigation: true } plan || plan.Job != context.Job || plan.Territory != context.Territory)
            return false;
        autoHintContext = context;
        autoHintIdleTick = -1;
        scopedMitigation = true;
        Status = "已啟用騎士 ST 單次幕簾，等待下一場新戰鬥。";
        return true;
    }

    // Native wipe notifications can precede the InCombat flag clearing. Retain
    // only read-only permission and require a newly observed idle frame.
    public void OnDutyWipe(bool allowAutoHintRetry, bool allowScopedMitigationRetry = false)
    {
        const string message = "團滅：已停止規劃並清除本場覆寫。";
        if (allowAutoHintRetry && IsAutoHintEnabled || allowScopedMitigationRetry && IsUcobPldStAutoMitigation)
            ResetAutoHintPull(message + " 自動提示等待下一場。");
        else
            Stop(message);
    }

    private void ResetAutoHintPull(string reason)
    {
        var retained = autoHintContext;
        var retainedMitigation = scopedMitigation;
        Stop(reason);
        autoHintContext = retained;
        scopedMitigation = retainedMitigation;
    }

    public void Stop(string reason = "規劃已停止。")
    {
        if (IsArmed) Journal.Record(new("session:end", "本次時間軸", 0, InProgress ? Elapsed : null,
            XaiverTimelineJournalState.Cancelled, reason));
        armed = default;
        drkContinuous=null;
        drkPendingLoad=null;
        autoHintContext = default;
        autoHintIdleTick = -1;
        scopedMitigation = scopedGoldenGap = false;
        scopedMornOrdinal = 0;
        scopedMornOnset = lastVeilAcceptedAt = -1;
        scopedGoldenObservationAt = -1;
        lastSheltronAcceptedAt = -1;
        scopedDefenseOrdinals.Clear();
        scopedDefenseInvalid.Clear();
        scopedDefenseSampleAt = -1;
        started = -1;
        casts.Clear();
        fired.Clear();
        resolvedAnchors.Clear();
        recent.Clear();
        deathWindows.Clear();
        ucobRaid.Reset();
        drkOccurrences.Reset();
        drkP4Accepted.Clear();
        drkChartCalibration.Reset();
        gigaflareReference.Reset();
        uwuPurgeReference.Reset();
        topHelloReference.Reset();
        fruGloryReference.Reset();
        teaCascadeReference.Reset();
        dsrHoliestReference.Reset();
        lastGigaflareReference = 0;
        gigaflareCurrent = null;
        gigaflareAccepted.Clear();
        drkNativeCombat = false;
        drkOpening.Reset();
        drkSoloReadyTicket = null; drkSoloReadyAt = -1;
        uwuRaid.Reset();
        uwuLastCombat = -1;
        uwuCueId = 0;
        ucobLastCombat = -1;
        ucobCueId = 0;
        observedBindingInCombat = false;
        observedBindingPhase = 0;
        observedBindingBoss = default;
        observedBindingSampleAt = -1;
        bindingAttackWindow = bindingPersonalEpoch = 1;
        teaRaid.Reset();
        teaLastCombat = -1;
        teaCueId = 0;
        topRaid.Reset();
        topCueId = 0;
        fruRaid.Reset();
        fruLastCombat = -1;
        fruCueId = 0;
        dsrRaid.Reset();
        dsrLastCombat = -1;
        dsrCueId = 0;
        playerDead = false;
        SongOverride = null;
        HudOverride = null;
        allowBardSettings = false;
        allowHudSettings = false;
        allowJobOptions = false;
        activeJobOptions.Clear();
        activeBurstHolds.Clear();
        CancelLiveSkills(reason);
        Status = reason;
    }

    public void Observe(XaiverTimelineContext context, bool inCombat, long tick, bool isPlayerDead = false,
        bool ucobCutscene = false)
    {
        if (IsAutoFollowEnabled && !IsArmed)
        {
            if (context != autoHintContext || !context.IsValid)
            {
                Stop("角色、職業、區域或 PvE 狀態變更，已取消自動提示。");
                return;
            }
            if (isPlayerDead || ucobCutscene)
            {
                autoHintIdleTick = -1;
                return;
            }
            if (!inCombat)
            {
                autoHintIdleTick = tick;
                return;
            }
            var continuousEdge = autoHintIdleTick >= 0 && tick - autoHintIdleTick is >= 0 and <= AutoHintCombatEdgeMaxMs;
            autoHintIdleTick = -1;
            var mitigation = IsUcobPldStAutoMitigation;
            if (!continuousEdge || !Arm(context, alreadyInCombat: false, useLiveSkills: mitigation)) return;
            // Restore only the mode lease. Auto hints never get execution; the
            // scoped mitigation mode has only the parser-validated defensive cue.
            autoHintContext = context;
            scopedMitigation = mitigation;
        }
        if (!IsArmed) return;
        if (!context.IsValid && ucobCutscene && (MayObserveUcobCutscene || MayObserveTeaCutscene || MayObserveFruCutscene ||
            MayObserveDsrCutscene)) context = armed;
        if (context != armed || !context.IsValid)
        {
            Stop("角色、職業、區域或 PvE 狀態變更，規劃已停止。");
            return;
        }
        if (started >= 0 && tick < now) return;
        now = tick;
        if (isPlayerDead != playerDead)
        {
            if (isPlayerDead && HasObservedBossBindings) bindingPersonalEpoch++;
            if (isPlayerDead && started >= 0) deathWindows.Add((tick, long.MaxValue));
            else if (!isPlayerDead && deathWindows.Count > 0 && deathWindows[^1].End == long.MaxValue)
                deathWindows[^1] = (deathWindows[^1].Start, tick);
        }
        playerDead = isPlayerDead;
        if (Plan?.HasNativeUcobEventIntents == true && (!inCombat || ucobCutscene || playerDead) && started >= 0)
        { gigaflareReference.Invalidate(); gigaflareCurrent = null; }
        if (Plan?.HasNativeUwuEventIntents == true && (playerDead || ucobCutscene) && started >= 0)
        { uwuPurgeReference.Invalidate(); gigaflareCurrent = null; }
        if (Plan?.HasNativeTopEventIntents==true && (!inCombat||ucobCutscene||playerDead) && started>=0)
        { topHelloReference.Invalidate(); gigaflareCurrent=null; }
        if (Plan?.HasNativeFruEventIntents==true && (!inCombat||ucobCutscene||playerDead) && started>=0)
        { fruGloryReference.Invalidate(); gigaflareCurrent=null; }
        if (Plan?.HasNativeTeaEventIntents==true && (playerDead||ucobCutscene||!inCombat&&started>=0))
        { teaCascadeReference.Invalidate(); gigaflareCurrent=null; }
        if (Plan?.HasNativeDsrEventIntents==true && (playerDead||ucobCutscene||!inCombat&&started>=0))
        { dsrHoliestReference.Invalidate(); gigaflareCurrent=null; }
        if (playerDead)
        {
            ClearPendingSkills("角色倒下，清除未送出的技能。");
            activeJobOptions.Clear();
            activeBurstHolds.Clear();
            recent.Clear();
            if (started < 0) return;
            Status = "角色倒下：暫停個人提示，保留本場時間。";
        }
        if (Plan is { } nativePlan && (nativePlan.IsUcobRaidPreview || nativePlan.HasNativeUcobEventIntents) && inCombat) ucobLastCombat = tick;
        drkNativeCombat = inCombat && !ucobCutscene;
        if (HasObservedBossBindings)
        {
            observedBindingInCombat = inCombat && !ucobCutscene;
            if (!observedBindingInCombat) InvalidateObservedBossBindings();
        }
        if ((Plan?.IsTeaRaidPreview == true || Plan?.HasNativeTeaEventIntents == true) && inCombat) teaLastCombat = tick;
        if ((Plan?.IsFruRaidPreview == true || Plan?.HasNativeFruEventIntents == true) && inCombat) fruLastCombat = tick;
        if (Plan?.IsDsrRaidPreview == true && inCombat) dsrLastCombat = tick;
        if ((Plan?.IsUwuRaidPreview == true || Plan?.HasNativeUwuEventIntents == true) && inCombat) uwuLastCombat = tick;
        var holdUwu = (Plan?.IsUwuRaidPreview == true || Plan?.HasNativeUwuEventIntents == true) && uwuRaid.MayHoldIntermission && uwuLastCombat >= 0 &&
            tick - uwuLastCombat is >= 0 and <= 90_000;
        var holdFru = MayObserveFruCutscene && fruLastCombat >= 0 && tick - fruLastCombat is >= 0 and <= 120_000;
        var holdDsr = MayObserveDsrCutscene && dsrLastCombat >= 0 && tick - dsrLastCombat is >= 0 and <= 90_000;
        if (!inCombat && !playerDead && !holdUwu && !holdFru && !holdDsr && !(MayObserveUcobCutscene && ucobLastCombat >= 0 &&
            tick - ucobLastCombat is >= 0 and <= 90_000) &&
            !(MayObserveTeaCutscene && teaLastCombat >= 0 && tick - teaLastCombat is >= 0 and <= 90_000))
        {
            if (started >= 0)
            {
                if (IsAutoFollowEnabled)
                {
                    ResetAutoHintPull("已離開戰鬥：自動提示等待下一場。");
                    autoHintIdleTick = tick;
                }
                else Stop("已離開戰鬥，規劃停止。本場的歌長覆寫已清除。");
            }
            return;
        }
        if (started < 0)
        {
            started = tick;
            if (HasObservedBossBindings) bindingPull++;
            if (Plan?.HasNativePartyRaidwideIntents == true) gigaflarePull++;
            Status = "播放中：按時間和實際讀條觸發。";
        }
        if (!playerDead) Status = "播放中：按時間和實際讀條觸發。";
        if (Elapsed > 3_600_000) Stop("已到一小時播放上限。");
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
        if (!InProgress || Plan is null || Plan.IsObservedRaidPreview || Plan.IsBuiltInPartyMitigation) return;
        var phase = -1;
        var cues = Plan.Evaluate(Elapsed, casts, Journal.Record, resolvedAnchors, index => phase = index);
        if (phase >= 0)
        {
            // Retire only unsent work from earlier PTL segments. Accepted
            // actions have already left this queue; independent raid tickets
            // and ordinary root nodes have no segment provenance.
            bool Retired(XaiverTimelineCue cue) => cue.SegmentIndex >= 0 && cue.SegmentIndex < phase;
            foreach(var key in activeBurstHolds.Where(x=>x.Value.Segment>=0&&x.Value.Segment<phase).Select(x=>x.Key).ToArray())
                activeBurstHolds.Remove(key);
            for (var i = pendingSkills.Count - 1; i >= 0; --i)
            {
                var cue = pendingSkills[i];
                if (!Retired(cue)) continue;
                RecordLiveSkill(cue, XaiverTimelineJournalState.Cancelled, "已確認王讀條錨點或轉場，舊區間未送出技能不補放。");
                pendingSkills.RemoveAt(i);
            }
            if (recent.Any(Retired))
            {
                var remaining = recent.Where(cue => !Retired(cue)).ToArray();
                recent.Clear();
                foreach (var cue in remaining) recent.Enqueue(cue);
            }
        }
        foreach (var item in cues)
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


    private void OfferScopedSheltron(IReadOnlyList<XaiverUcobActor> snapshots, XaiverUcobActor? source, string key)
    {
        if (!IsUcobPldStAutoMitigation || Plan?.UcobPldStMitigationVersion is not (2 or 3 or 4) || !allowLiveSkills ||
            !observedBindingInCombat || playerDead ||
            source is not { Targetable: true, Dead: false, NativeCastLength: >= 3850 and <= 4150 } cast ||
            cast.NativeCastTarget != armed.Actor || cast.CastOnset < 0 || Elapsed - cast.CastOnset is < 0 or > 900 ||
            !ucobRaid.MatchesTankbusterCaster(cast.Oid, cast.Instance, cast.Cast) ||
            snapshots.Count(a => a.Oid == cast.Oid && a.Instance != 0) != 1 ||
            pendingSkills.Any(c => c.SheltronTicket.HasValue) ||
            (lastSheltronAcceptedAt >= 0 && now - lastSheltronAcceptedAt < 4000))
            return;
        var ticket = new XaiverUcobSheltronTicket((uint)ucobRaid.Phase, cast.Oid, cast.Instance, cast.Cast,
            cast.NativeCastTarget, started + cast.CastOnset, started + cast.CastOnset + cast.NativeCastLength);
        uint action = XaiverUcobSheltron.Action;
        if (Plan.UcobPldStMitigationVersion == 4)
        {
            if (scopedDefenseInvalid.Contains((uint)ucobRaid.Phase)) return;
            if (scopedDefenseOrdinals.TryGetValue(((uint)ucobRaid.Phase, cast.Cast), out var count) &&
                count.Boss == cast.Instance && count.Onset == cast.CastOnset)
            {
                var row = Plan.UcobPldStDefenses.FirstOrDefault(a => a.Phase == ucobRaid.Phase &&
                    a.Cast == cast.Cast && a.Ordinal == count.Ordinal);
                if (row.Action != 0) action = row.Action; // Replace Sheltron on this cast; no fallback on cooldown.
            }
        }
        string label = action switch
        {
            XaiverUcobSheltron.Rampart => "鐵壁",
            XaiverUcobSheltron.Sentinel => "預警",
            XaiverUcobSheltron.Reprisal => "雪仇",
            _ => "盾陣",
        };
        var cue = new XaiverTimelineCue(key + ":st-tankbuster", label + "｜已確認讀條指向你", Elapsed,
            action, null, XaiverTimelineSkillMode.Queue, armed.Job, LiveSkill: true) { SheltronTicket = ticket };
        ApplyCueActions(ref cue);
    }

    public XaiverSheltronPermit CheckScopedSheltronSubmission(XaiverTimelineCue cue, XaiverUcobSheltronSample sample,
        ulong local, long tick, byte oath, bool alreadyCovered)
    {
        if (!IsUcobPldStAutoMitigation || Plan?.UcobPldStMitigationVersion is not (2 or 3 or 4) || !InProgress ||
            !allowLiveSkills || !observedBindingInCombat || playerDead || local != armed.Actor ||
            cue.ActionId is not (XaiverUcobSheltron.Action or XaiverUcobSheltron.Rampart or
                XaiverUcobSheltron.Sentinel or XaiverUcobSheltron.Reprisal) || cue.Job != XaiverTimelinePlan.PaladinJob ||
            cue.SheltronTicket is not { } ticket || !pendingSkills.Contains(cue) ||
            ticket.Phase != ucobRaid.Phase || scopedDefenseInvalid.Contains(ticket.Phase) ||
            !ucobRaid.MatchesTankbusterCaster(sample.BossOid, sample.Boss, sample.Cast))
            return XaiverSheltronPermit.Reject;
        return XaiverUcobSheltron.Check(ticket, sample, local, tick, oath,
            alreadyCovered || (lastSheltronAcceptedAt >= 0 && tick - lastSheltronAcceptedAt < 4000),
            needsOath: cue.ActionId == XaiverUcobSheltron.Action);
    }

    private void ObserveDrkMitigation(IReadOnlyList<XaiverUcobActor> actors, bool cutscene)
    {
        if (Plan?.IsUcobDrkStMitigation != true) return;
        drkOccurrences.Observe(ucobRaid.Phase, Elapsed, actors, ucobRaid.MatchesMitigationCaster, cutscene,
            observeGoldenSolo: Plan.UcobDrkStAssignments.Any(a => a.Phase == 5 && a.Cast == 9962),
            verifiedP3Downtime: ucobRaid.P3VerifiedDowntime);
        for (int i = pendingSkills.Count - 1; i >= 0; --i)
        {
            var cue = pendingSkills[i];
            if (cue.DrkMitigationTicket is not { } t) continue;
            if (!drkNativeCombat || !drkOccurrences.IsCurrent(t, Elapsed) ||
                !XaiverUcobDrkMitigation.IsEarlyM2(t.Assignment) && !actors.Any(a => a.Instance == t.Boss && a.Oid == t.BossOid && a.Cast == t.Assignment.Cast &&
                    a.Targetable && !a.Dead && XaiverUcobDrkMitigation.Within(a.CastOnset, t.StartedAt) &&
                    (t.Assignment.Recipient == XaiverRaidMitigationRecipient.Party || a.NativeCastTarget == t.Recipient)))
                FinishDrkMitigation(cue, XaiverRaidMitigationDecision.Stale);
        }
        if (!drkNativeCombat || playerDead || cutscene) return;
        foreach (var row in Plan.UcobDrkStAssignments)
        {
            var key = $"ucob-drk:{row.Phase}:{row.Cast}:{row.Ordinal}" + (XaiverUcobDrkMitigation.AllowsSeparateLayers(row)?$":{row.Action}":"");
            var label = XaiverUcobDrkMitigation.Describe(row);
            if (drkOccurrences.FreshDecision(row, armed.Actor, Elapsed) is { } reason &&
                reason != XaiverRaidMitigationDecision.Ready && fired.Add(key))
            {
                Journal.Record(new(key, label, Elapsed, Elapsed, XaiverTimelineJournalState.InvalidCondition,
                    XaiverUcobDrkMitigation.Explain(reason), row.Action));
                continue;
            }
            if (drkOccurrences.Ticket(row, armed.Actor, Elapsed) is not { } ticket || !fired.Add(key)) continue;
            var cue = new XaiverTimelineCue(key, label, Elapsed, row.Action, null,
                allowLiveSkills ? XaiverTimelineSkillMode.Queue : XaiverTimelineSkillMode.Hint,
                armed.Job, LiveSkill: allowLiveSkills) { DrkMitigationTicket = ticket };
            Journal.Record(new(key, label, ticket.StartedAt, Elapsed, XaiverTimelineJournalState.Synced,
                allowLiveSkills ? "已確認原生王讀條與輪次；等待技能窗口。" : "只提示；未允許自動技能。", row.Action));
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(cue);
            bool layeredP4 = IsLayeredP4(row);
            if (allowLiveSkills && layeredP4 && drkP4Accepted.Contains((row.Ordinal,row.Action)))
                RecordLiveSkill(cue,XaiverTimelineJournalState.InvalidCondition,"同輪雙王已有原生送招接受紀錄，不重複送出。");
            else if (allowLiveSkills && (layeredP4 || !pendingSkills.Any(c => c.DrkMitigationTicket is { } p &&
                p.Assignment.Recipient == row.Recipient && Math.Abs(p.EndsAt - ticket.EndsAt) <= 1000 &&
                (!XaiverUcobDrkMitigation.AllowsSeparateLayers(row) || p.Assignment.Action==row.Action))))
                ApplyCueActions(ref cue);
        }
    }

    public bool IsLayeredP4(XaiverRaidMitigationAssignment a) => Plan is { } p && XaiverUcobDrkMitigation.HasP4LayeredRound(p.UcobDrkStAssignments,a);

    public XaiverRaidMitigationDecision CheckDrkEarlyM2Submission(XaiverTimelineCue cue, ulong boss, uint oid, ulong local,
        long tick, uint level, bool idleNative, bool covered, bool ready)
    {
        if (Plan?.IsUcobDrkStMitigation!=true || !allowLiveSkills || !drkNativeCombat || !InProgress || playerDead ||
            local!=armed.Actor || cue.Job!=armed.Job || !pendingSkills.Contains(cue) ||
            cue.DrkMitigationTicket is not { } t || !XaiverUcobDrkMitigation.IsEarlyM2(t.Assignment) ||
            cue.ActionId!=XaiverUcobDrkMitigation.DarkMissionary || !XaiverUcobDrkMitigation.Scope(armed.Job,armed.Territory,level))
            return XaiverRaidMitigationDecision.InvalidCast;
        if (!idleNative || oid!=t.BossOid || boss!=t.Boss || !ucobRaid.MatchesMitigationCaster(oid,boss,9962) ||
            !drkOccurrences.IsEarlyCurrent(t,tick-started)) return XaiverRaidMitigationDecision.Stale;
        return covered?XaiverRaidMitigationDecision.AlreadyCovered:ready?XaiverRaidMitigationDecision.Ready:XaiverRaidMitigationDecision.Waiting;
    }

    public XaiverRaidMitigationDecision CheckDrkMitigationSubmission(XaiverTimelineCue cue,
        XaiverRaidMitigationSample absoluteSample, ulong local, long tick, uint level,
        bool alreadyCovered, bool available, uint mp, bool soloConfirmed = false,
        bool sharedConfirmed = false, bool coTankConfirmed = false, bool reserveProbe = false)
    {
        if (Plan?.IsUcobDrkStMitigation != true || !allowLiveSkills || !drkNativeCombat || !InProgress ||
            playerDead || local != armed.Actor || cue.Job != armed.Job ||
            cue.DrkMitigationTicket is not { } ticket || cue.ActionId != ticket.Assignment.Action ||
            !pendingSkills.Contains(cue))
            return XaiverRaidMitigationDecision.InvalidCast;
        if(IsLayeredP4(ticket.Assignment)&&drkP4Accepted.Contains((ticket.Assignment.Ordinal,ticket.Assignment.Action)))
            return XaiverRaidMitigationDecision.AlreadyCovered;
        var s = absoluteSample with { StartedAt = absoluteSample.StartedAt - started,
            EndsAt = absoluteSample.EndsAt - started };
        var decision = XaiverUcobDrkMitigation.Check(ticket, s, local, tick - started, armed.Job, armed.Territory, level,
            ucobRaid.MatchesMitigationCaster(s.BossOid, s.Boss, s.Cast), drkOccurrences.IsCurrent(ticket, tick - started),
            alreadyCovered, available, mp, soloConfirmed, sharedConfirmed, coTankConfirmed, IsLayeredP4(ticket.Assignment));
        if (!reserveProbe && (XaiverUcobDrkMitigation.IsGoldenSolo(ticket.Assignment) ||
            ticket.Assignment.Recipient == XaiverRaidMitigationRecipient.SharedTank))
        {
            // Only fresh geometry and viable resource/cooldown evidence reserve
            // normal self defense; ambiguous sharing never steals fallback.
            bool geometry = XaiverUcobDrkMitigation.IsGoldenSolo(ticket.Assignment) ? soloConfirmed : sharedConfirmed;
            drkSoloReadyTicket = geometry && available &&
                (ticket.Assignment.Action != XaiverUcobDrkMitigation.Tbn || mp >= 3000) &&
                (decision is XaiverRaidMitigationDecision.Ready or XaiverRaidMitigationDecision.Waiting) ? ticket : null;
            drkSoloReadyAt = drkSoloReadyTicket.HasValue ? tick : -1;
        }
        return decision;
    }
    // Read-only live queue view for the resource policy, not a schedule
    // forecast. It neither offers new tickets nor changes queue order.
    public IEnumerable<XaiverTimelineCue> PendingVerifiedDrkTbn(ulong actor, long tick, long nextAttempt = 0)
    {
        if (Plan?.IsUcobDrkStMitigation != true || !allowLiveSkills || !drkNativeCombat ||
            !InProgress || playerDead || armed.Actor != actor || armed.Job != XaiverUcobDrkMitigation.Job)
            yield break;
        foreach (var cue in pendingSkills)
            if (cue.ActionId == XaiverUcobDrkMitigation.Tbn && cue.Job == armed.Job &&
                cue.DrkMitigationTicket is { } t && t.Assignment.Action == XaiverUcobDrkMitigation.Tbn &&
                XaiverUcobDrkMitigation.Allowed(t.Assignment) &&
                drkOccurrences.IsCurrent(t,tick-started) &&
                XaiverDarkKnightPolicy.TbnDemandWindow(tick,started+t.EndsAt,Math.Max(tick,nextAttempt),
                    confirmed:true,ready:true,covered:false,rejected:false))
                yield return cue;
    }

    public bool DrkTeamBurstActive => Plan?.UcobDrkStAssignments.Any(a=>a.TeamPlan)==true &&
        InProgress && allowLiveSkills && !playerDead && drkNativeCombat;
    public int ObservedUcobPhase => ucobRaid.Phase;
    public uint? ExplicitDrkMedicineRow(bool nativeScope,int phase,long? elapsed) =>
        Plan?.HasExplicitDrkNodeActions==true
        ? XaiverUcobDrkTeamBurst.NodeMedicineRow(Plan.DrkMedicineNodes,DrkTeamBurstActive&&nativeScope,phase,elapsed)
        : null;
    private bool DrkOpeningAuthorized => DrkTeamBurstActive && Plan?.DrkOpeningNodes.Enabled==true;
    public XaiverUcobDrkOpeningState DrkOpeningState => drkOpening.Snapshot(DrkOpeningAuthorized, ObservedUcobPhase);
    public bool ObserveDrkTeamOpening(bool nativeScope, long? elapsed, bool teamBurst) =>
        drkOpening.Observe(DrkOpeningAuthorized && nativeScope, ObservedUcobPhase, elapsed, teamBurst);
    public bool ReleaseDrkTeamOpening(bool nativeScope, long? elapsed) =>
        drkOpening.ReleaseManually(DrkOpeningAuthorized && nativeScope, ObservedUcobPhase, elapsed);
    public bool ReservesDrkMitigation(bool personal, long tick) => Plan?.IsUcobDrkStMitigation == true &&
        allowLiveSkills && drkNativeCombat && InProgress && !playerDead &&
        pendingSkills.Any(c => c.DrkMitigationTicket is { } t &&
            t.Assignment.Recipient != XaiverRaidMitigationRecipient.CoTank &&
            XaiverUcobDrkMitigation.IsPersonal(t.Assignment) == personal &&
            drkOccurrences.IsCurrent(t, tick - started) && t.EndsAt - (tick - started) >= 600 &&
            (!(XaiverUcobDrkMitigation.IsGoldenSolo(t.Assignment) ||
               t.Assignment.Recipient == XaiverRaidMitigationRecipient.SharedTank) ||
                drkSoloReadyTicket == t && drkSoloReadyAt >= 0 && tick - drkSoloReadyAt is >= 0 and <= 250));
    public void DisplayDrkMitigationDecision(XaiverTimelineCue cue, XaiverRaidMitigationDecision decision)
    {
        if (cue.DrkMitigationTicket.HasValue && pendingSkills.Contains(cue))
            RecordLiveSkill(cue, decision == XaiverRaidMitigationDecision.Unavailable ?
                XaiverTimelineJournalState.Unavailable : XaiverTimelineJournalState.WaitingForTime,
                XaiverUcobDrkMitigation.Explain(decision));
    }

    public void DisplayDrkMitigationWait(XaiverTimelineCue cue, XaiverTimelineJournalState state, string reason)
    {
        if (cue.DrkMitigationTicket.HasValue && pendingSkills.Contains(cue))
            RecordLiveSkill(cue, state, reason);
    }

    public void FinishDrkMitigation(XaiverTimelineCue cue, XaiverRaidMitigationDecision decision)
    {
        if (!cue.DrkMitigationTicket.HasValue || !pendingSkills.Remove(cue)) return;
        RecordLiveSkill(cue, decision == XaiverRaidMitigationDecision.Stale ? XaiverTimelineJournalState.Expired :
            decision == XaiverRaidMitigationDecision.Unavailable ? XaiverTimelineJournalState.Unavailable : XaiverTimelineJournalState.InvalidCondition, XaiverUcobDrkMitigation.Explain(decision));
    }

    public void ObserveUcobRaid(IReadOnlyList<XaiverUcobActor> actors, bool downForCount, bool cutscene)
    {
        if (!InProgress || Plan is not { } activePlan || (!activePlan.IsUcobRaidPreview && !activePlan.HasNativeUcobEventIntents)) return;
        if (cutscene) recent.Clear();
        // Read the transition even if it suppresses this player's hints.
        if (ucobLastCombat < 0 || now - ucobLastCombat > 90_000)
        {
            Stop("絕巴哈實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observations = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        var phaseBefore = ucobRaid.Phase;
        var signals = ucobRaid.Observe(Elapsed, observations, downForCount, cutscene, playerDead);
        ObserveDrkMitigation(observations, cutscene);
        if (Plan.UcobDrkChartAnchors.Count != 0)
            drkChartCalibration.Observe(Plan.UcobDrkChartAnchors, ucobRaid.Phase, phaseBefore, Elapsed,
                drkNativeCombat && !cutscene, drkOccurrences.ChartVerified, drkOccurrences.ChartReads(Elapsed, observations));
        gigaflareCurrent = null;
        // Only a plan without any other execution owner may obtain this lease.
        if (!Plan.IsUcobDrkStMitigation && !Plan.IsUcobPldStMitigation && Plan.RaidBindings.Count == 0 &&
            gigaflareReference.Observe(ucobRaid, Elapsed, observations, drkNativeCombat,
                cutscene || playerDead) is { } evidence)
        {
            OfferScopedPartyRaidwide(evidence);
        }
        // The PTL retains its own existing hint/anchor evaluator. Native event
        // intents never derive from its nominal offset or enqueue an action ID.
        if (Plan.HasNativeUcobEventIntents) return;
        if (IsUcobPldStAutoMitigation && Plan.UcobPldStMitigationVersion == 4 && ucobRaid.Phase is >= 1 and <= 4)
        {
            var phase = (uint)ucobRaid.Phase;
            if (phase == phaseBefore && (scopedDefenseSampleAt < 0 || now - scopedDefenseSampleAt > 500))
                scopedDefenseInvalid.Add(phase);
            scopedDefenseSampleAt = now;
            bool HasUniqueScoped(uint oid, uint spell)
            {
                var members = observations.Where(a => a.Oid == oid && a.Instance != 0).Take(2).ToArray();
                return members.Length == 1 && members[0] is { Dead: false } sample &&
                    (sample.Targetable || phase == 3 && sample.Cast == 0 && ucobRaid.P3VerifiedDowntime) &&
                    ucobRaid.MatchesTankbusterCaster(oid, sample.Instance, spell);
            }
            bool verified = phase switch
            {
                1 => HasUniqueScoped(XaiverUcobRaidPreview.Twintania, 9897),
                2 => HasUniqueScoped(XaiverUcobRaidPreview.Nael, 9910),
                3 => HasUniqueScoped(XaiverUcobRaidPreview.Bahamut, 9941),
                4 => HasUniqueScoped(XaiverUcobRaidPreview.Twintania, 9897) &&
                     HasUniqueScoped(XaiverUcobRaidPreview.Nael, 9910),
                _ => false,
            };
            if (!verified) scopedDefenseInvalid.Add(phase);
            foreach (var known in scopedDefenseOrdinals)
                if (known.Key.Phase == phase && Elapsed - known.Value.Onset < 3550 &&
                    !observations.Any(a => a.Instance == known.Value.Boss && a.Cast == known.Key.Cast &&
                        Math.Abs(a.CastOnset - known.Value.Onset) <= 300))
                    scopedDefenseInvalid.Add(phase);
            foreach (var actor in observations)
            {
                if (!ucobRaid.MatchesTankbusterCaster(actor.Oid, actor.Instance, actor.Cast)) continue;
                var key = (phase, actor.Cast);
                if (scopedDefenseOrdinals.TryGetValue(key, out var previous) &&
                    actor.Instance == previous.Boss && Math.Abs(actor.CastOnset - previous.Onset) <= 300)
                    continue;
                if (cutscene || !actor.Targetable || actor.Dead || actor.CastOnset < 0 ||
                    Elapsed - actor.CastOnset is < 0 or > 900 || actor.NativeCastLength is < 3850 or > 4150 ||
                    observations.Count(a => a.Oid == actor.Oid && a.Instance != 0) != 1 ||
                    (previous.Boss != 0 && (actor.Instance != previous.Boss || actor.CastOnset - previous.Onset < 3850)))
                    scopedDefenseInvalid.Add(phase);
                else
                    scopedDefenseOrdinals[key] = (actor.Instance, previous.Ordinal + 1, actor.CastOnset);
            }
        }
        for (var i = pendingSkills.Count - 1; i >= 0; --i)
        {
            var pending = pendingSkills[i];
            if (pending.SheltronTicket is not { } ticket) continue;
            var expected = observations.Where(a => a.Oid == ticket.BossOid && a.Instance != 0).Take(2).ToArray();
            if (!cutscene && !scopedDefenseInvalid.Contains(ticket.Phase) &&
                expected.Length == 1 && expected[0] is { Targetable: true, Dead: false } actor &&
                ticket.Phase == ucobRaid.Phase && actor.Instance == ticket.Boss && actor.Cast == ticket.Cast &&
                actor.NativeCastTarget == ticket.Target && actor.CastOnset >= 0 &&
                Math.Abs(started + actor.CastOnset - ticket.StartedAt) <= 150)
                continue;
            FinishLiveSkill(pending, false, "盾陣讀條或目標已變更，不補放。");
        }
        long scopedOnset = -1;
        if (Plan.IsUcobPldStMitigation && ucobRaid.Phase >= 4)
        {
            // Continuous observations through native transition ensure we
            // cannot miss one stack and mistake a later cast as the first.
            if (phaseBefore >= 4 && (scopedGoldenObservationAt < 0 || now - scopedGoldenObservationAt > 500))
                scopedGoldenGap = true;
            scopedGoldenObservationAt = now;
        }
        if (Plan.IsUcobPldStMitigation && ucobRaid.Phase == 5)
        {
            var observed = observations.Where(a => a.Oid == XaiverUcobRaidPreview.Bahamut).Take(2).ToArray();
            var unique = observed.Length == 1 && observed[0].Instance == ucobRaid.GoldenBossInstance &&
                observed[0].Targetable && !observed[0].Dead && !cutscene;
            if (!unique || (phaseBefore == 4 && observed[0].Cast != XaiverTimelinePlan.UcobPldStMornAfah))
                scopedGoldenGap = true; // Any later Golden-only cast proves we missed the opening stack.
            if (Plan.UcobPldStMitigationVersion >= 3 && !scopedGoldenGap && unique && scopedMornOnset >= 0 &&
                Elapsed - scopedMornOnset < 5700 &&
                (observed[0].Cast != XaiverTimelinePlan.UcobPldStMornAfah ||
                 Math.Abs(observed[0].CastOnset - scopedMornOnset) > 300))
                scopedGoldenGap = true; // An aborted cast cannot prove a completed ordinal.
            if (!scopedGoldenGap && unique && observed[0].Cast == XaiverTimelinePlan.UcobPldStMornAfah)
            {
                var cast = observed[0];
                if (scopedMornOnset < 0 || cast.CastOnset > scopedMornOnset + 300)
                {
                    // A new ordinal must be a fresh complete cast start, never
                    // an estimate after a gap or a duplicate of one still active.
                    if (cast.CastOnset < 0 || Elapsed - cast.CastOnset is < 0 or > 900 ||
                        cast.NativeCastLength is < 5850 or > 6150 || scopedMornOrdinal >= 5 ||
                        (scopedMornOrdinal == 0 ? phaseBefore != 4 : cast.CastOnset - scopedMornOnset < 5850))
                        scopedGoldenGap = true;
                    else
                    {
                        scopedMornOnset = cast.CastOnset;
                        ++scopedMornOrdinal; // Count native casts even during individual death.
                        if (!playerDead && !cast.SuppressHint && Plan.UcobPldStMornOrdinals.Contains(scopedMornOrdinal) &&
                            (lastVeilAcceptedAt < 0 || now - lastVeilAcceptedAt >= VeilRecastFloorMs))
                            scopedOnset = cast.CastOnset;
                    }
                }
            }
        }
        if (HasObservedBossBindings) RefreshUcobBossBindings(observations, cutscene);
        foreach (var signal in signals)
        {
            var key = $"ucob-live:{++ucobCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用完整參考軸刻度", signal.Action));
            if (!cutscene) OfferScopedSheltron(observations, signal.Source, key);
            if (!Plan.IsUcobPldStMitigation ||
                (IsUcobPldStAutoMitigation && scopedOnset >= 0 && signal.Source is { } cast && cast.CastOnset == scopedOnset))
                TriggerObservedBindings(signal.Action, key, signal.Source);
        }
        Status = playerDead || cutscene ? "絕巴哈實戰觀察：保留階段，暫停個人提示。" : ucobRaid.Phase == 0 ? "絕巴哈實戰觀察：等待雙塔尼亞可選取。" :
            Plan.IsUcobDrkStMitigation
            ? $"黑騎 ST P{ucobRaid.Phase}｜{(drkOccurrences.Verified ? "原生讀條輪次已確認" : "輪次未確認，暫停安排")}｜{(allowLiveSkills ? "允許技能" : "只提示")}"
            : $"絕巴哈實戰觀察 P{ucobRaid.Phase}｜僅觀察已接線的讀條與可選取；完整清單供參考。";
    }

    private void OfferScopedPartyRaidwide(XaiverUcobGigaflareEvidence evidence)
    {
        if (Plan is null || XaiverPartyRaidwideSpec.For(evidence.Territory) is not { } spec) return;
        bool configured=Plan.PartyRaidwideIntents.Any(x=>x.Territory==evidence.Territory&&x.Ordinal==evidence.Ordinal);
        var choices = XaiverUcobGigaflareReference.ActionsForScope(armed.Job,spec.SyncLevel,spec.SyncLevel);
        if(configured && allowLiveSkills && choices.Count!=0 && !gigaflareAccepted.Contains(evidence.Ordinal))
            gigaflareCurrent=new(evidence.Boss,evidence.BossOid,evidence.Ordinal,started+evidence.StartedAt,
                started+evidence.EndsAt,now,armed.Actor,armed.Job,gigaflarePull,evidence.Territory,evidence.Companion);
        if(evidence.Ordinal<=lastGigaflareReference)return;
        lastGigaflareReference=evidence.Ordinal;
        var key=evidence.Territory switch {733=>$"gigaflare-reference:{evidence.Ordinal}",777=>$"tankpurge-reference:{evidence.Ordinal}",1122=>$"helloworld-reference:{evidence.Ordinal}",1238=>$"burnishedglory-reference:{evidence.Ordinal}",968=>$"holiest-reference:{evidence.Ordinal}",_=>$"cascade-reference:{evidence.Ordinal}"};
        var label=$"P{spec.Phase} {spec.Label}（{spec.Action}）第 {evidence.Ordinal} 次｜職業團減參考";
        var message=choices.Count==0?$"{spec.SyncLevel} 級無現有團減候選；只提示。":
            $"{spec.SyncLevel} 級團減資料："+string.Join("／",choices.Select(a=>$"{a.Name}({a.Row})"))+
            (configured&&allowLiveSkills?"；依原技能條件核對，未送出。":"；只提示，不自動送出。");
        Journal.Record(new(key,label,evidence.StartedAt,Elapsed,XaiverTimelineJournalState.Synced,message,evidence.Action));
        if(recent.Count==32)recent.Dequeue();
        recent.Enqueue(new(key,label+"｜"+message,Elapsed,0,null));
    }

    public XaiverUcobGigaflareLease? PartyRaidwideLease(ulong actor,uint job,long tick)
    {
        if(Plan?.HasNativePartyRaidwideIntents!=true || !allowLiveSkills || !InProgress || playerDead ||
           !drkNativeCombat || armed.Actor!=actor||armed.Job!=job || gigaflareCurrent is not { } lease ||
           XaiverPartyRaidwideSpec.For(armed.Territory) is not { } spec ||
           !spec.Matches(lease.Territory,lease.BossOid,lease.Action,lease.Ordinal,lease.EndsAt-lease.StartedAt) ||
           (armed.Territory switch {733=>ucobRaid.Phase!=3,777=>uwuRaid.Phase!=4,1122=>topRaid.Stage!=XaiverTopStage.HelloWorldPhase,1238=>fruRaid.Phase!=FruReadOnlyPhase.P1,887=>teaRaid.Phase!=1,968=>dsrRaid.LatestObservedPhase!=1,_=>true}) ||
           lease.Pull!=gigaflarePull || lease.Actor!=actor || lease.Job!=job ||
           gigaflareAccepted.Contains(lease.Ordinal) || tick<lease.SampledAt || tick-lease.SampledAt>250 ||
           lease.EndsAt-tick is <600 or >5000 ||
           !Plan.PartyRaidwideIntents.Any(i=>i.Territory==armed.Territory&&i.Ordinal==lease.Ordinal))
            return null;
        return lease;
    }
    // .395 engine API is deliberately retained and remains UCoB-specific.
    public XaiverUcobGigaflareLease? GigaflareLease(ulong actor,uint job,long tick) =>
        PartyRaidwideLease(actor,job,tick) is { Territory:733 } lease ? lease:null;

    public bool CompletePartyRaidwideLease(XaiverUcobGigaflareLease lease,long tick)
    {
        if(PartyRaidwideLease(lease.Actor,lease.Job,tick)!=lease || !gigaflareAccepted.Add(lease.Ordinal) ||
            XaiverPartyRaidwideSpec.For(lease.Territory) is not { } spec)return false;
        gigaflareCurrent=null;
        Journal.Record(new(lease.Territory switch {733=>$"gigaflare-accepted:{lease.Ordinal}",777=>$"tankpurge-accepted:{lease.Ordinal}",1122=>$"helloworld-accepted:{lease.Ordinal}",1238=>$"burnishedglory-accepted:{lease.Ordinal}",968=>$"holiest-accepted:{lease.Ordinal}",_=>$"cascade-accepted:{lease.Ordinal}"},
            $"P{spec.Phase} {spec.Label}第 {lease.Ordinal} 次",lease.StartedAt-started,Elapsed,
            XaiverTimelineJournalState.Accepted,"原生團減全部門檻核對後接受提交；不等於已命中。",spec.Action));
        return true;
    }
    public bool CompleteGigaflareLease(XaiverUcobGigaflareLease lease,long tick) =>
        lease.Territory==733 && CompletePartyRaidwideLease(lease,tick);

    public void ObserveUwuRaid(IReadOnlyList<XaiverUwuActor> actors)
    {
        if (!InProgress || Plan is not { } plan || (!plan.IsUwuRaidPreview && !plan.HasNativeUwuEventIntents)) return;
        if (uwuLastCombat < 0 || now - uwuLastCombat > 90_000)
        {
            Stop("絕神兵實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        var signals = uwuRaid.Observe(Elapsed, observed, playerDead);
        if(plan.HasNativeUwuEventIntents)
        {
            gigaflareCurrent=null;
            if(uwuPurgeReference.Observe(uwuRaid,Elapsed,observed,drkNativeCombat,playerDead) is { } evidence)
                OfferScopedPartyRaidwide(evidence);
            return; // Existing PTL keeps its own reference cue evaluator; no generic queue.
        }

        if (HasObservedBossBindings) RefreshSuppliedBossBindings(uwuRaid.CurrentAttackableBoss, cutscene: false);
        // The already-supported protected Tank Purge is tied to the actual
        // still-active cast, not merely the attackable phase window. A stopped
        // or changed cast cannot leave a valid queued action behind.
        for (int i = pendingSkills.Count - 1; i >= 0; --i)
        {
            var cue = pendingSkills[i];
            if (cue.ScopedUwuPurgeCastAt is not { } onset || cue.ObservedBossTicket is not { } ticket) continue;
            if (observed.Count(a => a.Id == ticket.BossInstance && a.BaseId == ticket.BossBaseId &&
                    a.Targetable && !a.Dead && a.Hp > 1 && a.Cast == 11143 && a.CastOnset >= 0 &&
                    a.NativeCastLength is >= 3850 and <= 4150 &&
                    XaiverUcobDrkMitigation.Within(started + a.CastOnset, onset)) == 1) continue;
            FinishLiveSkill(cue, false, "魔導火光原生讀條已中斷或變更，不補放。");
        }
        foreach (var signal in signals)
        {
            var key = $"uwu-live:{++uwuCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "只依觀察到的可選取或讀條", signal.Action));
            TriggerObservedBindings(signal.Action, key, supplied: signal.ExecutableBossCast);
        }
        Status = playerDead ? "絕神兵實戰觀察：保留階段，暫停個人提示。" : uwuRaid.Phase == 0 ?
            "絕神兵實戰觀察：等待迦樓羅可選取。" :
            $"絕神兵實戰觀察 P{uwuRaid.Phase}｜只提示已支援讀條。";
    }

    public void ObserveTopRaid(IReadOnlyList<XaiverTopActor> actors)
    {
        if (!InProgress || Plan is not { } plan || (!plan.IsTopRaidPreview && !plan.HasNativeTopEventIntents)) return;
        var signals = topRaid.Observe(actors, Elapsed, playerDead, onset => IsDuringDeathWindow(started + onset));
        if(plan.HasNativeTopEventIntents)
        {
            _=signals.ToArray();
            gigaflareCurrent=null;
            if(topHelloReference.Observe(topRaid,Elapsed,actors,drkNativeCombat,playerDead) is { } evidence) OfferScopedPartyRaidwide(evidence);
            return;
        }
        if (HasObservedBossBindings)
        {
            signals = signals.ToArray(); // collect current attack-window evidence before invoking any binding
            RefreshSuppliedBossBindings(topRaid.CurrentAttackableBoss, cutscene: false);
        }
        foreach (var signal in signals)
        {
            var key = $"top-live:{++topCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察讀條或可選取；不使用戰報刻度", signal.Action));
            TriggerObservedBindings(signal.Action, key, supplied: signal.ExecutableBossCast);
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

    public void ObserveTeaPrepull(IReadOnlyList<XaiverTeaActor> actors,long tick,bool unsafeState)
    {
        // Only the armed in-memory typed plan; never scan or queue for a preview.
        if(!IsArmed||InProgress||Plan?.HasNativeTeaEventIntents!=true)return;
        teaCascadeReference.Prepare(actors,tick,!unsafeState&&!playerDead&&!drkNativeCombat&&now==tick);
    }

    public void ObserveTeaRaid(IReadOnlyList<XaiverTeaActor> actors, bool cutscene)
    {
        if (!InProgress || Plan is not { } plan || (!plan.IsTeaRaidPreview && !plan.HasNativeTeaEventIntents)) return;
        if (cutscene) recent.Clear();
        if (teaLastCombat < 0 || now - teaLastCombat > 90_000)
        {
            Stop("絕亞歷山大實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        var signals = teaRaid.Observe(Elapsed, observed, playerDead, cutscene);
        if(plan.HasNativeTeaEventIntents)
        {
            gigaflareCurrent=null;
            if(teaCascadeReference.Observe(teaRaid,now,Elapsed,actors,drkNativeCombat,playerDead||cutscene) is { } evidence)
                OfferScopedPartyRaidwide(evidence);
            return;
        }
        if (HasObservedBossBindings) RefreshSuppliedBossBindings(teaRaid.CurrentAttackableBoss, cutscene);
        foreach (var signal in signals)
        {
            var key = $"tea-live:{++teaCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用 FFLogs 刻度或分期", signal.Action));
            TriggerObservedBindings(signal.Action, key, supplied: signal.ExecutableBossCast);
        }
        Status = playerDead || cutscene ? "絕亞歷山大實戰觀察：保留階段，暫停個人提示。" :
            $"絕亞歷山大實戰觀察 P{teaRaid.Phase}｜只提示已核對的讀條與可選取；完整清單供參考。";
    }

    public void ObserveDsrPrepull(IReadOnlyList<XaiverDsrActor> actors,long tick,bool unsafeState)
    {
        if(!IsArmed||InProgress||Plan?.HasNativeDsrEventIntents!=true)return;
        dsrHoliestReference.Prepare(actors,tick,!unsafeState&&!playerDead&&!drkNativeCombat&&now==tick);
    }

    public void ObserveDsrRaid(IReadOnlyList<XaiverDsrActor> actors, bool cutscene = false)
    {
        if (!InProgress || Plan is not {} plan || (!plan.IsDsrRaidPreview&&!plan.HasNativeDsrEventIntents)) return;
        if (cutscene) recent.Clear();
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        var signals = dsrRaid.Observe(Elapsed, observed, playerDead || cutscene);
        if(plan.HasNativeDsrEventIntents)
        {
            gigaflareCurrent=null;
            if(dsrHoliestReference.Observe(dsrRaid,now,Elapsed,actors,drkNativeCombat,playerDead||cutscene) is {} evidence)
                OfferScopedPartyRaidwide(evidence);
            return;
        }
        if (HasObservedBossBindings) RefreshSuppliedBossBindings(dsrRaid.CurrentAttackableBoss, cutscene);
        foreach (var signal in signals)
        {
            var key = $"dsr-live:{++dsrCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Label, Elapsed, 0, null));
            Journal.Record(new(key, signal.Label, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "副本角色及讀條直接觀察；受保護施放另驗原生可選取", signal.Action));
            TriggerObservedBindings(signal.Action, key, supplied: signal.ExecutableBossCast);
        }
        Status = playerDead || cutscene ? "絕龍詩實戰觀察：保留本場，暫停個人提示。" :
            dsrRaid.LatestObservedPhase == 0 ? "絕龍詩實戰觀察：等待支援的讀條。" :
            $"絕龍詩實戰觀察：最近讀條屬 P{dsrRaid.LatestObservedPhase}，不代表轉場已完成。";
    }

    public void ObserveFruRaid(IReadOnlyList<XaiverFruActor> actors, bool cutscene)
    {
        if (!InProgress || Plan is not { } plan || (!plan.IsFruRaidPreview && !plan.HasNativeFruEventIntents)) return;
        if (cutscene) recent.Clear();
        if (fruLastCombat < 0 || now - fruLastCombat > 120_000)
        {
            Stop("絕伊甸實戰觀察失去本場戰鬥訊號，已停止。");
            return;
        }
        var observed = deathWindows.Count == 0 ? actors : actors.Select(a =>
            a with { SuppressHint = a.CastOnset >= 0 && IsDuringDeathWindow(started + a.CastOnset) }).ToArray();
        var signals = fruRaid.Observe(Elapsed, observed, playerDead || cutscene);
        if(plan.HasNativeFruEventIntents)
        {
            gigaflareCurrent=null;
            if(fruGloryReference.Observe(fruRaid,Elapsed,actors,drkNativeCombat,playerDead||cutscene) is { } evidence)
                OfferScopedPartyRaidwide(evidence);
            return;
        }
        if (HasObservedBossBindings) RefreshSuppliedBossBindings(fruRaid.CurrentAttackableBoss, cutscene);
        foreach (var signal in signals)
        {
            var key = $"fru-live:{++fruCueId}";
            if (recent.Count == 32) recent.Dequeue();
            recent.Enqueue(new(key, signal.Name, Elapsed, 0, null));
            Journal.Record(new(key, signal.Name, Elapsed, Elapsed, XaiverTimelineJournalState.Synced,
                "直接觀察；不使用 FFLogs 刻度或分期", signal.ActionId));
            TriggerObservedBindings(signal.ActionId, key, supplied: signal.ExecutableBossCast);
        }
        Status = playerDead || cutscene ? "絕伊甸實戰觀察：保留階段，暫停個人提示。" : fruRaid.Phase switch
        {
            FruReadOnlyPhase.AwaitingP1 => "絕伊甸實戰觀察：等待 P1 王可選取。",
            FruReadOnlyPhase.CrystalIntermission => "絕伊甸冰幕過場：未收到同一冰幕死亡及 P3 蓋婭可選取前，不推進。",
            _ => $"絕伊甸實戰觀察 {fruRaid.Phase}｜只提示已支援讀條；未接瞬發與個人結算。"
        };
    }

    private void InvalidateObservedBossBindings()
    {
        if (observedBindingBoss.Usable) bindingAttackWindow++;
        observedBindingBoss = default;
        observedBindingSampleAt = -1;
        for (var i = pendingSkills.Count - 1; i >= 0; --i)
        {
            var cue = pendingSkills[i];
            if (!cue.ObservedBossTicket.HasValue) continue;
            RecordLiveSkill(cue, XaiverTimelineJournalState.Cancelled, "王已不可攻擊，這筆技能不補放。");
            pendingSkills.RemoveAt(i);
        }
    }

    private void RefreshUcobBossBindings(IReadOnlyList<XaiverUcobActor> actors, bool cutscene)
    {
        XaiverUcobActor observed = default;
        if (observedBindingInCombat && !cutscene && ucobRaid.GoldenBossInstance != 0)
        {
            foreach (var a in actors)
            {
                if (a.Oid != XaiverUcobRaidPreview.Bahamut || a.Instance == 0) continue;
                if (observed.Instance != 0) { InvalidateObservedBossBindings(); return; }
                observed = a;
            }
        }
        bool canHit = observed.Instance != 0 && observed.Instance == ucobRaid.GoldenBossInstance &&
            observed.Targetable && !observed.Dead;
        if (!canHit || (observedBindingSampleAt >= 0 && now - observedBindingSampleAt > XaiverRaidBindingExecutionPolicy.MaxSnapshotAgeMs))
            InvalidateObservedBossBindings();
        if (!canHit) return;
        observedBindingPhase = (uint)ucobRaid.Phase;
        observedBindingBoss = new(observed.Instance, observed.Oid, true, true, true);
        observedBindingSampleAt = now;
    }

    private void RefreshSuppliedBossBindings(XaiverRaidAttackableBoss? current, bool cutscene)
    {
        if (!observedBindingInCombat || cutscene || current is not { } boss ||
            boss.SampleAt < 0 || boss.SampleAt > Elapsed)
        {
            InvalidateObservedBossBindings();
            return;
        }
        if (observedBindingBoss.Usable && (bindingAttackWindow != boss.AttackWindow ||
            observedBindingPhase != boss.Phase || observedBindingBoss.Instance != boss.Instance ||
            observedBindingBoss.BaseId != boss.BaseId ||
            now - observedBindingSampleAt > XaiverRaidBindingExecutionPolicy.MaxSnapshotAgeMs))
            InvalidateObservedBossBindings();

        observedBindingPhase = boss.Phase;
        bindingAttackWindow = boss.AttackWindow;
        observedBindingBoss = new(boss.Instance, boss.BaseId, true, true, true);
        observedBindingSampleAt = started + boss.SampleAt;
    }

    /// <summary>Final boss-dependent binding check using a fresh client-side selected target.</summary>
    public XaiverRaidBindingPermit CheckObservedBossSubmission(XaiverTimelineCue cue, ulong actor, uint baseId,
        bool isAttackable, long tick)
    {
        if (cue.ObservedBossTicket is not { } ticket) return XaiverRaidBindingPermit.Permit;
        if (!pendingSkills.Contains(cue) || !InProgress || !allowLiveSkills) return XaiverRaidBindingPermit.Invalid;
        var current = new XaiverRaidBindingSubmission(ExecutionEpoch, observedBindingBoss,
            actor, armed.Job, cue.ActionId, observedBindingSampleAt, !playerDead, observedBindingInCombat, false);
        if (!isAttackable || baseId != ticket.BossBaseId) return XaiverRaidBindingPermit.WrongTarget;
        return XaiverRaidBindingExecutionPolicy.Check(ticket, current, tick);
    }

    private void TriggerObservedBindings(uint trigger, string observationKey, XaiverUcobActor? source = null,
        XaiverRaidBossCast? supplied = null)
    {
        if (trigger == 0 || Plan is null || playerDead || (!allowLiveSkills && !allowJobOptions)) return;
        foreach (var binding in Plan.RaidBindings)
        {
            if (binding.TriggerAction != trigger || binding.Cue.Job != armed.Job) continue;
            var cue = binding.Cue with { At = Elapsed, Key = $"{observationKey}:{binding.Cue.Key}" };
            if (binding.RequireObservedBoss)
            {
                long onset;
                if (source is { } actor && actor.Targetable && !actor.Dead &&
                    actor.Instance == observedBindingBoss.Instance && actor.Cast == trigger)
                    onset = actor.CastOnset;
                else if (supplied is { } evidence && evidence.Cast == trigger &&
                    evidence.Boss.Instance == observedBindingBoss.Instance && evidence.Boss.BaseId == observedBindingBoss.BaseId &&
                    evidence.Boss.Phase == observedBindingPhase && evidence.Boss.AttackWindow == bindingAttackWindow &&
                    evidence.Boss.SampleAt >= 0 && evidence.Boss.SampleAt <= Elapsed &&
                    started + evidence.Boss.SampleAt == observedBindingSampleAt)
                    onset = evidence.CastOnset;
                else
                    continue;
                if (onset < 0 || onset > Elapsed) continue;
                var observation = new XaiverRaidBindingObservation(ExecutionEpoch, observedBindingBoss,
                    trigger, started + onset, observedBindingSampleAt, !playerDead, observedBindingInCombat);
                if (XaiverRaidBindingExecutionPolicy.TryCreate(observation, trigger, cue.Job, cue.ActionId) is not { } ticket)
                    continue;
                cue = cue with { ObservedBossTicket = ticket,
                    ScopedMornCastAt = IsUcobPldStAutoMitigation && trigger == XaiverTimelinePlan.UcobPldStMornAfah ? started + onset : null,
                    ScopedUwuPurgeCastAt = Plan.IsUwuRaidPreview && trigger == 11143 ? started + onset : null };
            }
            ApplyCueActions(ref cue);
        }
    }

    private void ApplyCueActions(ref XaiverTimelineCue cue)
    {
        if(cue.BurstControl is { } burst)
        {
            if(allowJobOptions && cue.Job==armed.Job && XaiverTimelineBurstControls.Valid(cue.Job,burst.Lanes))
            {
                foreach(var lane in new[]{XaiverTimelineBurstLane.Sixty,XaiverTimelineBurstLane.OneTwenty})
                {
                    if(!burst.Lanes.HasFlag(lane))continue;
                    if(burst.Hold)activeBurstHolds[lane]=(Elapsed+burst.MaxMs,cue.SegmentIndex);
                    else activeBurstHolds.Remove(lane);
                }
                Journal.Record(new($"burst:{cue.Key}",cue.Label,cue.At,Elapsed,XaiverTimelineJournalState.Accepted,
                    burst.Hold?"已暫時關閉所選爆發開關；沒有送出技能。":"已解除本場延後；沿用原有選項，沒有送出技能。"));
            }
            else cue=cue with {Label=$"未套用爆發控制：{cue.Label}"};
        }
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
            if(cue.ActionId==XaiverTimelineProvokeTarget.Action && cue.ProvokeTargetNpcNameId==0)
            {
                RecordLiveSkill(cue,XaiverTimelineJournalState.InvalidCondition,
                    XaiverTimelineProvokeTarget.Explain(XaiverProvokePermit.MissingExplicitTarget));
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

    // Current pending cue and exact authored duty / pull identity. The observation
    // is distinct from the sync-cast source and grants no ability by itself.
    public bool TryProvokeScope(XaiverTimelineCue cue, XaiverTimelineContext context, long tick,
        out XaiverProvokeScope scope)
    {
        scope=default;
        if(cue.ActionId!=XaiverTimelineProvokeTarget.Action || cue.ProvokeTargetNpcNameId==0 ||
           !InProgress || !allowLiveSkills || playerDead || !drkNativeCombat || !context.IsValid ||
           context!=armed || Plan?.Territory!=context.Territory || cue.Job!=context.Job ||
           context.Job is not (19 or 21 or 32 or 37) || !pendingSkills.Contains(cue) ||
           tick-now is <0 or >XaiverTimelineProvokeTarget.MaxSnapshotAgeMs ||
           tick-started-cue.At is <0 or >LiveSkillLifetimeMs)return false;
        scope=new(context.Actor,context.Job,context.Territory,started,cue.Key,cue.ProvokeTargetNpcNameId,started+cue.At,now);
        return true;
    }

    public XaiverTimelineCue? NextLiveSkill()
    {
        if (!allowLiveSkills || !InProgress || playerDead) return null;
        for (var i = pendingSkills.Count - 1; i >= 0; i--)
        {
            var cue = pendingSkills[i];
            if (cue.DrkMitigationTicket is { } drk ? drk.EndsAt - Elapsed >= 600 : Elapsed - cue.At <= LiveSkillLifetimeMs) continue;
            RecordLiveSkill(cue, XaiverTimelineJournalState.Expired, "技能佇列已過期，未補放。");
            pendingSkills.RemoveAt(i);
        }
        if(pendingSkills.Count==0)return null;
        var head=pendingSkills[0];
        if(head.DrkMitigationTicket is { } t && IsLayeredP4(t.Assignment) && t.Assignment.Action==XaiverUcobDrkMitigation.Tbn)
        {
            // In this exact same P4 round, try a legal large layer before TBN.
            // Other phases and unrelated pending actions preserve their existing ordering.
            int firstBig=pendingSkills.FindIndex(c=>c.DrkMitigationTicket is { } b && IsLayeredP4(b.Assignment)&&
                b.Assignment.Ordinal==t.Assignment.Ordinal&&Math.Abs(b.StartedAt-t.StartedAt)<=2000&&XaiverUcobDrkMitigation.IsTeamP4Big(b.Assignment));
            if(firstBig>=0)return pendingSkills[firstBig];
        }
        return head;
    }

    public void FinishLiveSkill(XaiverTimelineCue cue, bool accepted, string detail)
    {
        if (!pendingSkills.Remove(cue)) return;
        if(accepted && cue.DrkMitigationTicket is { } t && IsLayeredP4(t.Assignment))
        {
            drkP4Accepted.Add((t.Assignment.Ordinal,t.Assignment.Action));
            for(int i=pendingSkills.Count-1;i>=0;--i)
            {
                var duplicate=pendingSkills[i];
                if(duplicate.DrkMitigationTicket is not { } b || !IsLayeredP4(b.Assignment)||b.Assignment.Ordinal!=t.Assignment.Ordinal||b.Assignment.Action!=t.Assignment.Action)continue;
                pendingSkills.RemoveAt(i);
                RecordLiveSkill(duplicate,XaiverTimelineJournalState.InvalidCondition,"同輪雙王已有原生送招接受紀錄，不重複送出。");
            }
        }
        if (accepted && cue.SheltronTicket.HasValue) lastSheltronAcceptedAt = now;
        if (accepted && cue.ScopedMornCastAt.HasValue) lastVeilAcceptedAt = now;
        RecordLiveSkill(cue, accepted ? XaiverTimelineJournalState.Accepted : XaiverTimelineJournalState.Rejected, detail);
    }

    public void CancelLiveSkills(string reason)
    {
        allowLiveSkills = false;
        activeBurstHolds.Clear();
        drkOpening.Reset();
        gigaflareCurrent = null;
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
