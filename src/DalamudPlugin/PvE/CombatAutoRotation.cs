using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

/// <summary>One explicit PvE session at a time; job implementations never choose a new target.</summary>
internal sealed class CombatAutoRotation
{
    private readonly MachinistAutoRotation machinist = new();
    private readonly TankAutoRotation tank = new();
    private readonly XaiverOrdinaryGcdQueueReceipt ordinaryGcdQueue = new();
    private readonly XaiverRangedApproachObservation rangedApproach = new();
    private readonly RangedAutoRotation ranged = new();
    private readonly MeleeAutoRotation melee = new();
    private readonly MonkPreparation monkPreparation = new();
    private readonly XaiverMachinistCountdownState machinistCountdown = new();
    private long nextMachinistPreparation;
    private string? machinistCountdownWait;
    private readonly CasterAutoRotation caster = new();
    private readonly HealerAutoRotation healer = new();
    private XaiverAutoRun session;
    private IRotation? activeRotation;
    private readonly XaiverEncounterRecovery recovery = new();
    private readonly XaiverPostCombatStop postCombatStop = new();
    private readonly XaiverDrkIntermissionRotationHold drkIntermissionRotation = new();
    private readonly XaiverUcobObservedRotationHold ucobObservedRotation = new();
    private readonly XaiverTargetlessInterruptRecovery targetlessInterrupt = new();
    private bool resumePending;
    private long encounterStartedAt = -1;
    private bool observedPeaceBeforePull;
    private ulong suspendedEnemy;
    private ulong timelineEnemy;
    private bool area;
    private bool? pendingAreaMode;
    private bool waitingForTarget;
    private bool supportSession;
    private long nextAutoSelection;
    private XaiverAutoTargetSync initialTarget;
    private IBattleNpc? activeEnemy;
    private IBattleNpc? automaticCandidate;
    private readonly XaiverFloatingControlState mode = new();
    private (uint Job, ulong Actor, uint Territory) armed;
    private long nextInitialTargetCheck;
    private long targetReadyAt;
    public XaiverFloatingMode SelectedMode => mode.Selected;
    public bool AutomaticTargeting => SelectedMode == XaiverFloatingMode.Auto;
    // A UI click may only remove the already active, scoped timeline veto.
    // It never toggles a saved preference or starts/dispatches the rotation.
    internal bool CanReleaseDrkTeamOpening => DrkOpeningScope(out _);
    private bool DrkOpeningScope(out long? elapsed)
    {
        elapsed = null;
        if (!IsEnabled || ActiveJob != 32 || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.ClientState.TerritoryType != XaiverUcobDrkMitigation.Territory ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            !Plugin.TimelinePlayback.DrkTeamBurstActive ||
            Plugin.TimelinePlayback.ObservedUcobPhase is not (0 or 1) ||
            Plugin.ObjectTable.LocalPlayer is not { Level:70, CurrentHp:>0 } actor ||
            actor.ClassJob.RowId != ActiveJob || actor.GameObjectId != armed.Actor ||
            activeRotation != tank || !session.IsValid ||
            activeEnemy is not { IsTargetable:true, CurrentHp:>0 } target ||
            !XaiverPveTarget.CanDamage(target) ||
            (Plugin.TimelinePlayback.ObservedUcobPhase == 0 && target.BaseId != XaiverUcobRaidPreview.Twintania))
            return false;
        elapsed = Plugin.ObservedCombatElapsed(actor.GameObjectId, Environment.TickCount64);
        return elapsed is >= 0 and < XaiverUcobDrkTeamBurst.OpeningFallbackMs;
    }

    internal bool TryReleaseDrkTeamOpening() => DrkOpeningScope(out var elapsed) &&
        Plugin.TimelinePlayback.ReleaseDrkTeamOpening(true, elapsed);

    public bool IsEnabled => mode.IsEnabled;
    internal bool WaitingForTarget => waitingForTarget;
    internal int? PostCombatStopSeconds => postCombatStop.RemainingSeconds;
    private XaiverSelectedPull selectedPull;
    private uint selectedPullStarter;
    private long nextSelectedPullAttempt;
    private string selectedPullWaitStatus = "";
    private bool SelectedPullEnabled => Plugin.SavedJobOptionConfiguration?.SelectedPullFor(ActiveJob) == true;

    internal void ObserveSelectedPullContext(ulong actor, uint territory, bool inCombat) =>
        selectedPull.ObserveContext(actor, territory, inCombat);

    private string status = "關閉";
    private bool preservingManualChannel;

    internal void SelectJobAttack(uint job, XaiverFloatingMode requested, bool areaMode)
    {
        XaiverJobAttackSelection.Apply(requested, job, Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0,
            automatic => Start(areaMode, automatic), () => Stop());
    }

    public bool IsRunning => session.IsValid || supportSession || (activeRotation == tank && session.Actor != 0);
    public bool AreaMode => area;
    internal bool? PendingAreaMode => pendingAreaMode;
    internal XaiverMachinistOpener MachinistOpenerStep => machinist.OpenerStep;
    internal ulong SelectedEncounterTarget => session.Target;
    public uint ActiveJob => IsEnabled ? armed.Job : 0;
    public string Status
    {
        get
        {
            if (PostCombatStopSeconds is { } seconds)
                return $"已離戰，將於 {seconds} 秒後關閉循環。";
            if (IsEnabled && preservingManualChannel && !Plugin.IsTraining)
                return "手動引導進行中，暫停自動技能。";
            if (waitingForTarget)
                return supportSession ? $"沒有可攻擊目標，僅處理隊伍治療與自身 MP。{healer.Status}"
                    : AutomaticTargeting && !Plugin.IsTraining ? "等待已交戰且在範圍內的敵人；你也可以自己選敵。"
                    : "等待你選擇可攻擊的 PvE 目標。";
            if (!IsRunning) return status;
            if (Plugin.IsTraining) return "練習模式：只提示，不會送出技能。";

            var executorStatus = activeRotation?.Status ?? status;
            if (session.Job == 31 && !string.IsNullOrEmpty(machinist.BurstStatus))
                executorStatus = $"{executorStatus} {machinist.BurstStatus}";
            var lastActivity = Math.Max(targetReadyAt, Plugin.Trace.LatestAcceptedAt);
            if (lastActivity > 0 && Environment.TickCount64 - lastActivity >= 8_000)
                return $"已有目標，但 8 秒未送出技能。請檢查距離、同步等級及技能開關。{executorStatus}";
            return executorStatus;
        }
    }

    internal static string? StartBlockedReason() => ReadArmContext(out _);

    private static string? ReadArmContext(out IPlayerCharacter? actor, bool requireAlive = true)
    {
        actor = null;
        if (!Plugin.ClientState.IsLoggedIn) return "尚未登入遊戲。";
        if (Plugin.ClientState.IsPvP) return "PvP 不支援自動循環。";
        if (Plugin.Transitioning || Plugin.ViewingCutscene) return "區域切換或過場期間不能啟動循環。";
        if (Plugin.ObjectTable.LocalPlayer is not { } player)
            return "無法取得玩家角色。";
        if (player.Address == 0 || XaiverTargetRanking.IsNoTarget(player.GameObjectId) || Plugin.ClientState.TerritoryType == 0)
            return "目前角色或區域資料不完整。";
        if (requireAlive && (player.CurrentHp == 0 || Plugin.Condition[ConditionFlag.Unconscious]))
            return "角色尚未復活。";
        var job = player.ClassJob.RowId;
        if (XaiverRotationEngine.FindPve(job) is null || XaiverRoleLab.Find(job).Capability != XaiverJobCapability.ManualStart)
            return "此職業尚未支援循環。";
        if (!Plugin.RotationEnabledFor(job))
            return "此職業未設定 PvE 預設。";
        actor = player;
        return null;
    }

    public void Start(bool areaMode, bool automatic = false, bool allowInitialSelection = true)
    {
        // An explicit user mode request is a new authorization, never an
        // implicit continuation of a deferred ordinary UCoB controller.
        if(ucobObservedRotation.Pending) Stop("已手動重新選擇循環，撤銷過場保留。");
        ucobObservedRotation.Reset();
        if (!IsEnabled) Plugin.TimelineExecutor.Forget();
        var reason = ReadArmContext(out var player);
        if (reason is not null || player == null)
        {
            var attemptedJob = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
            var failure = reason ?? "目前角色資料不完整。";
            XaiverLiveDiagnostics.Record(attemptedJob, XaiverDecisionStage.Activation,
                reason == "此職業未設定 PvE 預設。" ? XaiverDecisionReason.JobDisabled : XaiverDecisionReason.HostUnavailable,
                failure);
            Stop(failure, diagnosticTrigger: XaiverRotationStopTrigger.ArmContextUnavailable);
            return;
        }

        var context = (player.ClassJob.RowId, player.GameObjectId, Plugin.ClientState.TerritoryType);
        if (IsEnabled && armed != context) Stop("已切換角色、職業或區域。");
        if (!IsEnabled)
        {
            area = areaMode;
            pendingAreaMode = null;
            recovery.Reset();
            resumePending = false;
            encounterStartedAt = -1;
            observedPeaceBeforePull = !Plugin.Condition[ConditionFlag.InCombat];
        }
        armed = context;
        var nextMode = automatic ? XaiverFloatingMode.Auto : XaiverFloatingMode.Manual;
        if (mode.Selected != nextMode)
        {
            initialTarget.ModeChanged(automatic, Plugin.TargetManager.Target?.GameObjectId ?? 0, allowInitialSelection);
            automaticCandidate = null;
            postCombatStop.Reset();
            Plugin.ClearActionHints();
        }
        mode.Select(nextMode);
        nextAutoSelection = 0;
        nextInitialTargetCheck = 0;
        if (!IsRunning) status = "模式已選擇；等待進入戰鬥。";
        // Update is the only path to arm a job executor. A click never casts or initiates combat.
    }

    // This is the persistent permission, not a report of the current attack lane.
    // Explicit timeline retry snapshots may temporarily retain their existing value.
    internal bool AreaPreferenceFor(Configuration configuration, uint job) => configuration.AreaFor(job);

    internal bool TrySetAreaPreference(Configuration configuration, uint job, bool areaMode)
    {
        if (!configuration.RotationEnabledFor(job) ||
            XaiverRoleLab.Find(job).Capability != XaiverJobCapability.ManualStart)
            return false;
        return CommitAreaPreference(configuration, job, areaMode);
    }

    // The limited BST field pilot is not registered as an ordinary job.
    // Editing its explicit shared preference never activates either sender,
    // and cannot modify an already-owned ordinary/timeline sequence.
    internal bool TrySetLimitedAreaPreference(Configuration configuration, uint job, bool areaMode)
    {
        if (job != XaiverLimitedJobs.BeastmasterRow || IsEnabled || !Plugin.ClientState.IsLoggedIn ||
            Plugin.ClientState.IsPvP || Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job ||
            Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active)
            return false;
        return CommitAreaPreference(configuration, job, areaMode);
    }

    private bool CommitAreaPreference(Configuration configuration, uint job, bool areaMode)
    {
        // Editing any supported job's shared button changes the same preference.
        // If a session is active, defer its permission to the existing legal sequence boundary.
        if (IsEnabled)
        {
            if (ReadArmContext(out var actor, requireAlive: false) is not null || actor is null ||
                (ActiveJob, actor.GameObjectId, Plugin.ClientState.TerritoryType) != armed ||
                actor.ClassJob.RowId != ActiveJob)
                return false;
            pendingAreaMode = areaMode == area ? null : areaMode;
        }
        // A shared permission never arms a session or changes Auto/Manual.
        if (configuration.AutomaticAreaEnabled != areaMode) configuration.SetAreaFor(job, areaMode);
        return true;
    }

    internal bool MayConfigureAutoTarget(uint job) =>
        ReadArmContext(out var actor, requireAlive: false) is null && actor is not null &&
        actor.ClassJob.RowId == job && (!IsEnabled || (job, actor.GameObjectId, Plugin.ClientState.TerritoryType) == armed);

    internal bool TrySetAutoTargetPriority(uint job, XaiverTargetPriority priority)
    {
        if (!MayConfigureAutoTarget(job) || !Plugin.TrySetAutoTargetPriorityFor(job, priority)) return false;
        RefreshAutoTargetSelection();
        return true;
    }

    internal bool TrySetAutoTargetOption(uint job, XaiverTargetPriority priority, bool enabled)
    {
        if (!MayConfigureAutoTarget(job) || !Plugin.TrySetAutoTargetOptionFor(job, priority, enabled)) return false;
        RefreshAutoTargetSelection();
        return true;
    }

    private void RefreshAutoTargetSelection()
    {
        // Re-rank the internal candidate without granting another visible selection receipt.
        if (!AutomaticTargeting) return;
        nextAutoSelection = 0;
        nextInitialTargetCheck = 0;
    }

    private unsafe void ApplyPendingAreaMode(IPlayerCharacter actor, bool timelineOwnsActions)
    {
        if (pendingAreaMode is not bool requested ||
            timelineOwnsActions || Plugin.TimelineExecutor.Active ||
            (Plugin.TimelinePlayback.Plan?.ExecutesOpener == true && Plugin.TimelinePlayback.IsArmed))
            return;

        if (activeRotation is { } executor)
        {
            var manager = ActionManager.Instance();
            if (actor.IsCasting || manager == null || manager->ActionQueued ||
                !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0 ||
                !executor.TrySetAreaMode(requested))
                return;
        }

        // Hints may describe a decision made in the previous area mode, but accepted actions,
        // combat identity, timeline, cooldowns, gauge state and opener progress are untouched.
        area = requested;
        pendingAreaMode = null;
        Plugin.ClearActionHints();
    }

    private static bool TankTargetlessEnabled(uint job) =>
        XaiverTankDefensePolicy.Supported(job) && !Plugin.IsTraining && !Plugin.IsTeachingProbe &&
        (Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(job) == true ||
         Plugin.SavedJobOptionConfiguration?.AutoTankRaidwideFor(job) == true ||
         Plugin.SavedJobOptionConfiguration?.AutoReprisalFor(job) == true);

    private bool ActivateSession(XaiverAutoRun candidate, IBattleNpc? current)
    {
        var executor = PickRotation(candidate.Job);
        if (executor is null)
        {
            status = "找不到此職業的 PvE 循環規則。";
            XaiverLiveDiagnostics.Record(candidate.Job, XaiverDecisionStage.Activation, XaiverDecisionReason.SkillData, status);
            return false;
        }
        // A targetless tank session uses only opted-in BMR or narrowly verified native defenses.
        // Healers retain their existing targetless triage; neither runs offense without a target.
        if (current is null ? (!executor.AllowsTargetless && !(executor == tank && TankTargetlessEnabled(candidate.Job))) || candidate.Target != 0 || candidate.Actor == 0 || candidate.Territory == 0
            : !candidate.IsValid || candidate.Target != current.GameObjectId)
        {
            status = "目前戰鬥角色或目標資料不完整。";
            XaiverLiveDiagnostics.Record(candidate.Job, XaiverDecisionStage.Activation, XaiverDecisionReason.TargetUnavailable, status);
            return false;
        }
        Plugin.Trace.Clear();
        Plugin.ClearActionHints();
        var startingJob = XaiverRotationEngine.FindPve(candidate.Job)?.Code ?? candidate.Job.ToString();
        try
        {
            if (!executor.Start(new XaiverRotationActivation(candidate.Job, area, current, resumePending, encounterStartedAt, observedPeaceBeforePull)))
            {
                status = $"{startingJob} 啟動失敗：{executor.Status}";
                XaiverLiveDiagnostics.Record(candidate.Job, XaiverDecisionStage.Activation, XaiverDecisionReason.SkillData, status);
                executor.Stop(status);
                return false;
            }
        }
        catch (Exception ex)
        {
            status = $"{startingJob} 啟動失敗：讀取遊戲技能資料時發生錯誤。可在 /xllog 查看詳細原因。";
            executor.Stop(status);
            XaiverLiveDiagnostics.Record(candidate.Job, XaiverDecisionStage.Activation, XaiverDecisionReason.SkillData, status);
            Plugin.Log.Error(ex, $"Xaiver PvE activation failed for {startingJob}.");
            return false;
        }
        activeRotation = executor;
        resumePending = false;
        session = candidate;
        supportSession = executor.AllowsTargetless;
        activeEnemy = current;
        targetReadyAt = current is not null ? Environment.TickCount64 : 0;
        nextAutoSelection = 0;
        waitingForTarget = false;
        return true;
    }

    private IRotation? PickRotation(uint job) => XaiverRotationEngine.FindPve(job)?.Adapter switch
    {
        XaiverPveAdapterKind.Machinist => machinist,
        XaiverPveAdapterKind.Ranged => ranged,
        XaiverPveAdapterKind.Melee => melee,
        XaiverPveAdapterKind.Caster => caster,
        XaiverPveAdapterKind.Healer => healer,
        XaiverPveAdapterKind.Tank => tank,
        _ => null
    };

    private static bool AllyStillFightingEncounter(ulong actor, ulong enemyId)
    {
        if (enemyId == 0) return false;
        // Match the previous enemy by identity, not whichever enemy is newly selected.
        ulong enemyTarget = 0;
        foreach (var entry in Plugin.ObjectTable)
            if (entry is IBattleNpc { CurrentHp: > 0 } enemy && enemy.GameObjectId == enemyId &&
                (enemy.StatusFlags & StatusFlags.InCombat) != 0)
            {
                enemyTarget = enemy.TargetObjectId;
                break;
            }
        if (enemyTarget == 0) return false;
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0 } ally &&
                ally.GameObjectId != 0 && ally.GameObjectId != actor &&
                (ally.StatusFlags & (StatusFlags.InCombat | StatusFlags.Hostile)) == StatusFlags.InCombat &&
                (enemyTarget == ally.GameObjectId || enemyTarget == actor))
                return true;
        return false;
    }

    internal void OnDutyWipe(bool preserveDrkContinuousSession = false)
    {
        XaiverPartyMitigationWeave.Reset();
        selectedPull = default;
        Plugin.Trace.Clear();
        if (IsEnabled) Stop("已偵測到團滅，上一場循環已重設。請重新啟動。",preserveDrkContinuousSession:preserveDrkContinuousSession);
    }

    public void RequestAstrologianCard()
    {
        if (IsRunning && session.Job == 33)
            healer.RequestAstrologianCard();
    }

    internal XaiverUcobRotationHoldDecision ObserveUcobOrdinaryIntermission(IPlayerCharacter? actor,
        bool alive,bool controlsVisible,bool inCombat,bool cutscene,bool dutyDone,bool wiped,long now)
    {
        XaiverUcobRotationWitness? witness=null;
        XaiverUcobRotationScope? scope=null;
        bool authorized=false;
        ulong verified=0;
        try
        {
            var context=new XaiverTimelineContext(armed.Actor,armed.Job,armed.Territory);
            witness=Plugin.TimelinePlayback.ReadUcobRotationWitness(context,now);
            // No continuous extra roster/target scan after the one-time
            // Golden handoff. P4 is the only place to prime a hold.
            scope=witness.HasValue&&(witness.Value.Transition.Phase==4||ucobObservedRotation.Pending)
                ? XaiverDrkContinuousNative.ReadOrdinary(controlsVisible,cutscene) : null;
            authorized=IsEnabled&&alive&&controlsVisible&&!dutyDone&&!wiped&&
                !Plugin.Transitioning&&!Plugin.IsTraining&&!Plugin.IsTeachingProbe&&
                !Plugin.TimelineExecutor.Active&&!Plugin.TimelineExecutor.RetryPending&&
                !Plugin.TimelinePlayback.HasDrkAuthorization&&pendingAreaMode is null&&
                Plugin.SavedJobOptionConfiguration is {StopAfterCombat:false}&&
                scope is {} current&&(current.Context.Job,current.Context.Actor,current.Context.Territory)==armed;
            // Read-only: the user's actual selected Golden boss must pass
            // the existing native selection rules; never acquire a target.
            verified=authorized&&!cutscene&&inCombat&&actor is not null&&scope is {} nativeScope&&witness is {} seen
                ? XaiverDrkContinuousNative.VerifyOrdinaryReturn(nativeScope,seen,actor,
                    Plugin.TargetManager.Target as IBattleNpc,target=>XaiverTargetSelector.CanContinueAuto(actor,target),now)
                : 0;
        }
        catch(Exception ex)
        {
            if(ucobObservedRotation.Pending)Plugin.Log.Debug(ex,"UCoB ordinary intermission scope read failed; revoke hold.");
            witness=null;scope=null;authorized=false;verified=0;
        }
        bool wasPending=ucobObservedRotation.Pending;
        var decision=ucobObservedRotation.Observe(scope,witness,SelectedMode,area,authorized,
            activeRotation is not null&&session.IsValid,inCombat,cutscene,session.Target,verified,now);
        if(decision==XaiverUcobRotationHoldDecision.Wait&&!wasPending)
        {
            // Discard old target, job executor and every stale pending attack.
            // Keep mode/armed scope and original encounter start, not an opener.
            ResetSession("絕巴哈雙子確定退場，保留原循環模式，等待黃金巴哈姆特。");
            selectedPull=default; selectedPullStarter=0;nextSelectedPullAttempt=0;selectedPullWaitStatus="";
            suspendedEnemy=timelineEnemy=0;resumePending=false;
            initialTarget=default;
            postCombatStop.Reset();
        }
        if(decision==XaiverUcobRotationHoldDecision.Resume)
        {
            // No Start() and no new visible selection receipt. The existing
            // normal updater re-reads native job readiness for the verified
            // selected boss; it cannot replay a combat opener.
            resumePending=true;observedPeaceBeforePull=false;
            initialTarget=ResumeExistingSelection(AutomaticTargeting,verified);
            status="黃金巴哈姆特回場已確認；續接當前職業循環，不重跑起手。";
        }
        return decision;
    }

    private static XaiverAutoTargetSync ResumeExistingSelection(bool automatic,ulong verified)
    {
        var sync=new XaiverAutoTargetSync();
        sync.ModeChanged(automatic,verified,allowInitialSelection:false);
        sync.ObserveSelected(verified,eligible:true);
        return sync;
    }

    private bool MatchesDrkIntermissionContext(XaiverDrkContinuousScope? scope) =>
        scope is { Valid:true } verified &&
        (verified.Context.Job, verified.Context.Actor, verified.Context.Territory) == armed;

    internal bool SuspendDrkIntermission(XaiverDrkContinuousScope? scope, bool alive, bool controlsVisible)
    {
        if (!drkIntermissionRotation.Suspend(scope, Plugin.TimelinePlayback.Plan,
            Plugin.TimelinePlayback.DrkContinuousStage, IsEnabled, alive, controlsVisible,
            MatchesDrkIntermissionContext(scope))) return false;
        // No new target selection receipt, start or native skill is issued.
        postCombatStop.Reset();
        Plugin.ClearActionHints();
        status = "絕巴哈已確認過場：暫停送出，保留原戰鬥循環模式。";
        return true;
    }

    internal XaiverDrkIntermissionRotationDecision ObserveDrkIntermission(XaiverDrkContinuousScope? scope,
        IPlayerCharacter? actor,bool alive,bool controlsVisible,bool inCombat)
    {
        if (!drkIntermissionRotation.Pending) return XaiverDrkIntermissionRotationDecision.None;
        // Require a fresh, actually attackable, engaged hostile within the normal
        // native selection range. Do not acquire targets, initiate a pull, or bypass BMR.
        var validTarget=false;
        if (actor is not null && inCombat && alive && controlsVisible && MatchesDrkIntermissionContext(scope))
        {
            var selected=Plugin.TargetManager.Target as IBattleNpc;
            validTarget=selected is not null && XaiverTargetSelector.CanContinueAuto(actor,selected);
            if (!validTarget && AutomaticTargeting)
                validTarget=XaiverTargetSelector.Select(actor,Plugin.AutoTargetPriority,session.Target,area:area) is { } candidate &&
                    XaiverTargetSelector.CanContinueAuto(actor,candidate);
        }
        return drkIntermissionRotation.Observe(scope,Plugin.TimelinePlayback.Plan,
            Plugin.TimelinePlayback.DrkContinuousStage,IsEnabled,alive,controlsVisible,
            MatchesDrkIntermissionContext(scope),inCombat,validTarget);
    }

    public void Stop(string reason = "關閉", bool preserveConfirmedWipeCandidate = false,
        bool preserveTimelinePlayback = false, bool preserveDrkContinuousSession = false,
        XaiverRotationStopTrigger? diagnosticTrigger = null)
    {
        // Only a native confirmed wipe/death/intermission host call may retain
        // a paused, explicit DRK duty lease. Every actual user Stop revokes it.
        if(!preserveDrkContinuousSession)Plugin.TimelinePlayback.CancelDrkContinuous(reason);
        drkIntermissionRotation.Reset();
        ucobObservedRotation.Reset();
        if (IsEnabled && armed.Job != 0)
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate,
                XaiverDecisionReason.RotationStopped, reason,
                stopTrigger: diagnosticTrigger ?? XaiverRotationStopClassifier.FromReason(reason));
        if (!preserveTimelinePlayback && Plugin.TimelinePlayback.Plan?.ExecutesOpener == true && Plugin.TimelinePlayback.IsArmed)
            Plugin.TimelinePlayback.Stop(reason);
        if (preserveConfirmedWipeCandidate) Plugin.TimelineExecutor.SuspendWipeAuthorization(AutomaticTargeting, AreaMode);
        else Plugin.TimelineExecutor.Forget();
        mode.Select(XaiverFloatingMode.Off);
        selectedPullStarter = 0;
        nextSelectedPullAttempt = 0;
        selectedPullWaitStatus = "";
        initialTarget.ModeChanged(false, 0);
        pendingAreaMode = null;
        postCombatStop.Reset();
        armed = default;
        recovery.Reset();
        resumePending = false;
        encounterStartedAt = -1;
        observedPeaceBeforePull = false;
        suspendedEnemy = timelineEnemy = 0;
        ResetSession(reason);
    }

    private void ResetSession(string reason)
    {
        ordinaryGcdQueue.Reset();
        rangedApproach.Reset();
        session = default;
        machinistCountdown.Reset();
        nextMachinistPreparation = 0;
        machinistCountdownWait = null;
        supportSession = false;
        Plugin.ClearActionHints();
        activeEnemy = null;
        automaticCandidate = null;
        targetReadyAt = 0;
        nextAutoSelection = 0;
        nextInitialTargetCheck = 0;
        waitingForTarget = false;
        activeRotation?.Stop(reason);
        activeRotation = null;
        status = reason;
    }

    internal bool ObservePostCombatStop(long now, bool enabled, int delaySeconds)
    {
        if (!enabled || !IsEnabled || recovery.IsSuspended ||
            ReadArmContext(out var player) is not null || player is null ||
            (player.ClassJob.RowId, player.GameObjectId, Plugin.ClientState.TerritoryType) != armed)
        {
            postCombatStop.Reset();
            return false;
        }

        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        if (!postCombatStop.Observe(true, inCombat, now, delaySeconds)) return false;
        Stop("退戰等待時間已到，自動循環已關閉。");
        return true;
    }

    private IBattleNpc? SelectedDistantMonkTarget(IPlayerCharacter actor)
    {
        if (armed.Job != 20 || Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.NoMeditation) ||
            Plugin.TargetManager.Target is not IBattleNpc target || !XaiverPveTarget.IsAttackable(target) ||
            XaiverPveTarget.HasConfirmedInvulnerability(target))
            return null;
        var offset = actor.Position - target.Position;
        var distance = new System.Numerics.Vector2(offset.X, offset.Z).Length() - Math.Max(0, target.HitboxRadius);
        using var aoe = XaiverOffensiveAoeGuard.Begin(actor, target);
        var effectiveArea = area && XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level);
        return XaiverMonkMeditation.OutOfReach(distance, effectiveArea) ? target : null;
    }

    // Reuse the observed party countdown, not a timer started by entering a mode.
    private unsafe bool TryMachinistCountdownReassemble(IPlayerCharacter actor, long now, long? countdown)
    {
        const uint row = 2876;
        var self = actor.GameObjectId;
        var manager = ActionManager.Instance();
        int? charges = manager != null && countdown is > 0 ? (int)manager->GetCurrentCharges(row) : null;
        var hasReassemble = false;
        foreach (var status in actor.StatusList)
            if (status.StatusId == 851 && status.RemainingTime > 0) hasReassemble = true;

        if (machinistCountdown.Observe(countdown, charges, hasReassemble))
        {
            nextMachinistPreparation = 0;
            machinistCountdownWait = null;
        }
        // Permission alone is not an active group lane. Before combat there is no
        // confirmed engaged cohort, so the normal single-target countdown stays available.
        if (!XaiverMachinistLivePolicy.CanPrepareCountdownReassemble(countdown, actor.Level, false,
                Plugin.Condition[ConditionFlag.InCombat], machinistCountdown.Consumed, hasReassemble))
            return false;
        if (now < nextMachinistPreparation) return false;

        if (actor.IsCasting || Plugin.Condition[ConditionFlag.BetweenAreas] ||
            Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent] || manager == null)
        {
            machinistCountdownWait = "整備等待：目前無法使用技能。";
            return false;
        }
        if (manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0)
        {
            machinistCountdownWait = "整備等待：技能佇列或動畫鎖尚未解除。";
            return false;
        }
        nextMachinistPreparation = now + 100;
        var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (!sheet.TryGetRow(row, out var action) || !action.CanTargetSelf || action.CanTargetHostile ||
            action.TargetArea || XaiverLocalActionRows.Key(action) != "Reassemble" ||
            manager->GetAdjustedActionId(row) != row)
        {
            machinistCountdownWait = "整備等待：未確認可用的整備技能。";
            return false;
        }
        if (!Plugin.AllowsSkill(row, automaticBurst: false))
        {
            machinistCountdownWait = "整備未送出：職業設定已停用整備。";
            return false;
        }
        // Charge accounting for the two-charge form uses the native charge pool. The
        // lower-level single-use form instead uses native cooldown readiness.
        var usesCharges = ActionManager.GetMaxCharges(row, (uint)actor.Level) > 1;
        var nativeStatus = XaiverLiveDiagnostics.Readiness(
            manager->GetActionStatus(ActionType.Action, row, self, !usesCharges), row);
        if (nativeStatus != 0 || (usesCharges && charges is not > 0))
        {
            machinistCountdownWait = $"整備等待：客戶端未就緒（狀態 {nativeStatus}，充能 {charges?.ToString() ?? "未知"}）。";
            return false;
        }

        if (!machinist.SubmitCountdownReassemble(manager, self))
        {
            machinistCountdownWait = "整備等待：客戶端尚未接受。";
            return false;
        }
        machinistCountdown.MarkSubmitted();
        machinistCountdownWait = null;
        return true;
    }

    private unsafe void TrySelectedPull(IPlayerCharacter actor, long now, bool timelineOwnsActions)
    {
        void Wait(string detail) => status = selectedPullWaitStatus = detail;
        if (timelineOwnsActions || Plugin.TimelineExecutor.Active ||
            (Plugin.TimelinePlayback.IsArmed && Plugin.TimelinePlayback.Plan?.ExecutesOpener == true))
        {
            Wait("主動開怪等待：由時間軸處理起手。");
            return;
        }
        if (XaiverTimelineExecutor.HasVisibleCountdown())
        {
            Wait("主動開怪等待：遊戲正在倒數，不搶拉。");
            return;
        }
        if (Plugin.TargetManager.Target is not IBattleNpc enemy || !XaiverPveTarget.IsTeachingTarget(enemy) ||
            enemy.Address == nint.Zero || actor.Address == nint.Zero)
        {
            Wait("主動開怪等待：請選中可攻擊的敵人。");
            return;
        }
        if (actor.IsCasting) { Wait("主動開怪等待：角色正在施法。"); return; }
        if (now < nextSelectedPullAttempt)
        {
            if (!string.IsNullOrEmpty(selectedPullWaitStatus)) status = selectedPullWaitStatus;
            return;
        }
        nextSelectedPullAttempt = now + 250;
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0)
        {
            Wait("主動開怪等待：原生佇列、技能確認或硬直尚未清除。");
            return;
        }

        // Resolve the starter for this job/base class, not another job's identical key.
        // SCH and ACN both have Ruin, but their actual action rows are distinct.
        if (XaiverRotationEngine.FindPve(armed.Job) is not { } rules) return;
        bool Owned(uint job) => job != 0 && (job == rules.JobRow || job == rules.BaseJobRow);
        if (selectedPullStarter == 0)
        {
            foreach (var candidate in XaiverLocalActionRows.KnownPveRows())
            {
                if (!Owned(candidate.ClassJob.RowId) || candidate.ClassJobLevel > actor.Level ||
                    XaiverLocalActionRows.Key(candidate) != rules.StarterAction ||
                    !candidate.CanTargetHostile || candidate.CanTargetSelf || candidate.TargetArea)
                    continue;
                selectedPullStarter = candidate.RowId;
                break;
            }
        }
        var row = selectedPullStarter != 0 ? manager->GetAdjustedActionId(selectedPullStarter) : 0;
        var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (row == 0 || !sheet.TryGetRow(row, out var action) || XaiverLocalActionRows.Key(action) is not { } key ||
            (!Owned(action.ClassJob.RowId) && !(action.ClassJob.RowId == 0 && rules.ActionNames.Contains(key))) ||
            action.ClassJobLevel > actor.Level || !action.IsPlayerAction || action.IsRoleAction || action.AffectsPosition ||
            !action.CanTargetHostile || action.CanTargetSelf || action.CanTargetParty || action.CanTargetAlliance ||
            action.CanTargetAlly || action.TargetArea || action.EffectRange != 0)
        {
            Wait("主動開怪等待：未確認本職業可用的單體起手技能。");
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.Candidate, XaiverDecisionReason.SkillData, row: row);
            return;
        }
        if (!Plugin.AllowsSkill(selectedPullStarter, row))
        {
            Wait("主動開怪等待：起手技能開關未啟用。");
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.Candidate, XaiverDecisionReason.SkillDisabled, row: row);
            return;
        }
        var target = enemy.GameObjectId;
        if (target == 0) return;
        var starterRange = (uint)ActionManager.GetActionInRangeOrLoS(row,
            (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)actor.Address,
            (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)enemy.Address);
        var rangeAllowed = XaiverNativeHostileRange.SelectedPullAllows(row, actor, enemy, starterRange);
        var nativeStatus = rangeAllowed ? manager->GetActionStatus(ActionType.Action, row, target) : 0;
        if (!rangeAllowed || nativeStatus != 0)
        {
            // The explicitly selected tank pull may start at ordinary ranged distance.
            // Keep the melee starter if legal; the alternate is independently proven and uses this same sender.
            var alternate = XaiverSelectedPullRanged.Ready(manager, actor, enemy, selectedPullStarter, row, starterRange, now);
            if (alternate == 0 || !sheet.TryGetRow(alternate, out action))
            {
                Wait(!rangeAllowed ? "主動開怪等待：距離、視線或目標驗證未通過。" : "主動開怪等待：原生技能未就緒。");
                XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.Candidate,
                    !rangeAllowed ? starterRange == 0 ? XaiverDecisionReason.TargetUnavailable : XaiverDecisionReason.NativeRangeOrSightRejected
                        : XaiverDecisionReason.NativeNotReady,
                    row: row, nativeStatus: !rangeAllowed ? starterRange : nativeStatus);
                return;
            }
            row = alternate;
        }
        if (!SelectedPullEnabled || Plugin.TargetManager.Target?.GameObjectId != target || Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.IsTraining || XaiverTimelineExecutor.HasVisibleCountdown())
        {
            Wait("主動開怪等待：送出前的目標或授權已變更。");
            return;
        }
        var label = XaiverLocalActionRows.Key(action)!;
        if (Plugin.TrainingBlocksSubmission(row, label, target)) return;
        if (!manager->UseAction(ActionType.Action, row, target))
        {
            Wait("主動開怪等待：遊戲未接受第一擊。");
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.Submission, XaiverDecisionReason.NativeRejected, row: row);
            return;
        }
        selectedPull.MarkSubmitted(actor.GameObjectId, Plugin.ClientState.TerritoryType);
        Plugin.Trace.Accepted(row, label, now);
        Wait("已送出第一擊；進戰後交給原循環。");
        XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.Submission, XaiverDecisionReason.Accepted, row: row);
    }

    private bool PreserveManualChannel(IPlayerCharacter actor, long now)
    {
        if (Plugin.IsTraining || !XaiverManualChannel.Active(actor) ||
            XaiverPartyMitigationWeave.MayReleaseOwnCollective(actor,now)) return false;
        preservingManualChannel = true;
        if (activeRotation == machinist) machinist.ObserveQueenReceiptWithoutTarget(now);
        Plugin.ClearActionHints();
        XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate,
            XaiverDecisionReason.ClientBusy, "手動引導進行中，暫停自動技能。");
        return true;
    }

    internal void ObserveTankStance(IPlayerCharacter actor) => tank.ObserveStance(actor);

    // Independent opt-in while attack rotation is OFF. No target, session, mode or opener changes.
    internal bool TryStandaloneStance(IPlayerCharacter actor, long now)
    {
        // Loading or arming a raid timeline is only preparation, not ownership of the sender.
        if (actor.CurrentHp == 0 || !XaiverTankStancePolicy.MayRunStandalone(IsEnabled,
                Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending))
            return false;
        tank.ObserveStance(actor); // Same accepted receipt as normal rotation, including after toggling OFF.
        return tank.TryPrepareStance(actor, now, standalone: true);
    }

    // Self-only opt-in preparation is available even while offensive rotation is OFF.
    internal bool TryStandaloneMonkPreparation(IPlayerCharacter actor, long now)
    {
        if (IsEnabled || actor.CurrentHp == 0 || actor.ClassJob.RowId != XaiverMonkFormShift.JobRow ||
            Plugin.Condition[ConditionFlag.InCombat] || Plugin.TimelineExecutor.Active ||
            Plugin.TimelineExecutor.RetryPending || Plugin.IsTraining)
            return false;
        var quick = Plugin.MeleeQuickOptions(actor.ClassJob.RowId);
        return monkPreparation.TryPrepare(actor, now,
            quick.Has(XaiverMeleeQuickOption.FormShift) && HasMonkFormShiftTarget(),
            !quick.Has(XaiverMeleeQuickOption.NoMeditation)) != MonkPreparation.Result.None;
    }

    private static bool HasMonkFormShiftTarget() =>
        Plugin.TargetManager.Target is IBattleNpc target && XaiverPveTarget.IsAttackable(target);

    public void Update(bool timelineOwnsActions = false)
    {
        preservingManualChannel = false;
        if (!IsEnabled)
            return;
        var blocked = ReadArmContext(out var actor, requireAlive: false);
        if (blocked is not null || actor == null ||
            (actor.ClassJob.RowId, actor.GameObjectId, Plugin.ClientState.TerritoryType) != armed)
        {
            Stop(blocked ?? "角色、職業或區域已變更，循環已關閉。",
                diagnosticTrigger: blocked is null ? XaiverRotationStopTrigger.ContextChanged : XaiverRotationStopTrigger.ArmContextUnavailable);
            return;
        }

        // Only the saved job preference grants permission. On combat end keep the user's selection
        // but discard every previous target, card request, mudra and pending attack.
        var now = Environment.TickCount64;
        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        void ControllerGate(string gate) => XaiverLiveDiagnostics.RuntimeGate(new(armed.Job,
            SelectedMode, Plugin.IsTraining, inCombat, true, Plugin.TimelineExecutor.Active,
            timelineOwnsActions, gate), now, controller: true);
        var alive = actor.CurrentHp > 0 && !Plugin.Condition[ConditionFlag.Unconscious];
        var visibleSelection = Plugin.TargetManager.Target;
        var visibleId = visibleSelection?.GameObjectId ?? 0;
        var canObserveTarget = AutomaticTargeting && alive && !Plugin.IsTraining;
        bool CanKeepVisible(IBattleNpc enemy) => XaiverTargetSelector.CanContinueAuto(actor, enemy) ||
            (canObserveTarget && inCombat && session.IsValid &&
             XaiverTargetSelector.CanKeepObservedVisible(actor, enemy, initialTarget.PreviouslyEligibleSelection, session.Target));
        var eligibleSelection = canObserveTarget && visibleSelection is IBattleNpc visibleEnemy &&
            CanKeepVisible(visibleEnemy);
        XaiverLiveDiagnostics.ObserveTargetRelation(actor,visibleSelection,
            canObserveTarget ? eligibleSelection : null,now);
        var confirmedSelectionLoss = canObserveTarget && initialTarget.SelectionLossSubject != 0 &&
            !eligibleSelection
            ? XaiverTargetSelector.ObserveSelectionLoss(actor, initialTarget.SelectionLossSubject, visibleId)
            : XaiverAutoTargetLoss.None;
        var selectionWasPending = initialTarget.Pending;
        initialTarget.ObserveSelected(visibleId, eligibleSelection, confirmedSelectionLoss);
        if (!selectionWasPending && initialTarget.Pending)
            nextAutoSelection = 0; // A new native loss receipt is not gated by the previous ranking refresh.
        if (alive) tank.ObserveStance(actor);
        var encounteredEnemy = suspendedEnemy != 0 ? suspendedEnemy :
            session.Target != 0 ? session.Target : timelineEnemy;
        var allyFighting = (!alive || recovery.IsSuspended) &&
            AllyStillFightingEncounter(actor.GameObjectId, encounteredEnemy);
        switch (recovery.Observe(alive, inCombat, allyFighting, confirmedWipe: false, now))
        {
            case XaiverRecoveryDecision.RequireRearm:
                Stop("無法確認仍是原戰鬥，上一場循環已重設。請重新啟動。", preserveConfirmedWipeCandidate: true);
                return;
            case XaiverRecoveryDecision.Suspend:
                suspendedEnemy = encounteredEnemy;
                timelineEnemy = 0;
                XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.Recovery);
                ResetSession("角色倒下，循環已暫停；若仍是同一場，復活後會從當前狀態續接。");
                return;
            case XaiverRecoveryDecision.Wait:
                ControllerGate("等待復活或戰鬥續接確認");
                return;
            case XaiverRecoveryDecision.ResumeCurrentFight:
                suspendedEnemy = 0;
                resumePending = true;
                status = "已復活；重新讀取目前狀態，不重跑起手。";
                break;
        }
        ApplyPendingAreaMode(actor, timelineOwnsActions);
        if (!alive || inCombat || armed.Job != 31)
        {
            machinistCountdown.Reset();
            nextMachinistPreparation = 0;
            machinistCountdownWait = null;
        }
        if (alive && inCombat && encounterStartedAt < 0) encounterStartedAt = now;
        if (mode.Observe(inCombat, false) == XaiverRotationPhase.WaitingForCombat)
        {
            if (resumePending)
            {
                Stop("復活後原戰鬥已結束，請重新啟動循環。");
                return;
            }
            encounterStartedAt = -1;
            observedPeaceBeforePull = alive;
            timelineEnemy = 0;
            if (IsRunning) ResetSession("模式已選擇；等待進入戰鬥。");
            waitingForTarget = false;
            status = "模式已選擇；等待進入戰鬥。";
            if (alive && PreserveManualChannel(actor, now)) return;
            if (alive && !timelineOwnsActions && XaiverTankStancePolicy.For(armed.Job) is not null)
            {
                using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
                if (tank.TryPrepareStance(actor, now))
                {
                    status = "已送出自身坦姿；等待進入戰鬥。";
                    return; // Do not submit a separate selected-pull action in the same frame.
                }
            }
            if (alive && armed.Job == XaiverMonkFormShift.JobRow && !timelineOwnsActions &&
                !Plugin.TimelineExecutor.Active && !Plugin.TimelineExecutor.RetryPending && !Plugin.IsTraining)
            {
                using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
                var quick = Plugin.MeleeQuickOptions(armed.Job);
                var prep = monkPreparation.TryPrepare(actor, now,
                    quick.Has(XaiverMeleeQuickOption.FormShift) && HasMonkFormShiftTarget(),
                    !quick.Has(XaiverMeleeQuickOption.NoMeditation));
                if (prep != MonkPreparation.Result.None)
                {
                    status = prep switch
                    {
                        MonkPreparation.Result.Meditation => "已送出陰陽鬥氣；等待進入戰鬥。",
                        MonkPreparation.Result.FormShift => "已送出演武；等待進入戰鬥。",
                        _ => "武僧備戰技能暫未接受；等待原生狀態。",
                    };
                    return; // Do not submit a selected-pull action in the same frame.
                }
            }
            if (alive && armed.Job == 31 && !Plugin.IsTraining)
            {
                using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
                var countdown = XaiverTimelineExecutor.ReadMachinistCountdown(out var nativeSource);
                if (timelineOwnsActions || Plugin.TimelineExecutor.ReservesCountdownReassemble)
                {
                    if (countdown is > 0)
                        status = "整備：起手時間軸本幀優先，或已排入倒數整備。";
                }
                else if (TryMachinistCountdownReassemble(actor, now, countdown))
                    status = "已送出整備；等待進入戰鬥。";
                else if (machinistCountdown.AutoSubmitted)
                    status = "整備已送出；等待進入戰鬥。";
                else if (machinistCountdown.Consumed)
                    status = "已觀察到整備狀態或充能消耗，本輪不再送出。";
                else if (machinistCountdownWait is { } wait)
                    status = wait;
                else if (countdown is > 0)
                    status = $"整備：{(AutomaticTargeting ? "自動選敵" : "手動選敵")}已讀到倒數 {countdown.Value / 1000f:F1} 秒（{nativeSource}）。";
                else
                    status = $"整備：尚無有效遊戲倒數（{nativeSource}）。";
            }
            if (selectedPull.CanAttempt(SelectedPullEnabled, IsEnabled, inCombat, alive, Plugin.IsTraining))
                TrySelectedPull(actor, now, timelineOwnsActions);
            else if (SelectedPullEnabled && selectedPull.AwaitingCombat && alive && !Plugin.IsTraining)
                status = "已送出第一擊，等待進戰，不會重複開怪。";
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.WaitingForCombat);
            ControllerGate(SelectedPullEnabled && alive && !Plugin.IsTraining ? status : "等待進戰；未送出一般循環");
            return;
        }

        if (timelineOwnsActions)
        {
            if (activeRotation == machinist) machinist.ObserveQueenReceiptWithoutTarget(now);
            // Preserve only an observed hostile. Do not dispatch the regular rotation while
            // the timeline owns submission, but recovery must remember the encounter even before ActivateSession.
            if (timelineEnemy == 0 && Plugin.TargetManager.Target is IBattleNpc timelineTarget &&
                XaiverPveTarget.IsAttackable(timelineTarget))
                timelineEnemy = timelineTarget.GameObjectId;
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate,
                XaiverDecisionReason.ClientBusy, "時間軸本幀優先處理技能");
            return;
        }

        if (alive && PreserveManualChannel(actor, now)) return;

        var selected = XaiverTargetSelector.Select(actor, XaiverTargetPriority.Manual, session.Target);
        var liveAuto = AutomaticTargeting && !Plugin.IsTraining;
        // Record the ordinary controller's acceptance before applying alternate
        // evidence. Independent defense must retain that original scope.
        var ordinarySelected = selected is not null && (!liveAuto || CanKeepVisible(selected));
        // The existing manual target wins only for the scoped ranged lane. Never feed
        // missing-flag evidence to automatic scanning, return receipts, AoE or interrupts.
        var scopedVisible = Plugin.TargetManager.Target is IBattleNpc visibleRanged &&
            XaiverVisibleRangedEngagement.CanKeep(actor, visibleRanged) &&
            (armed.Job != 20 || Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.MonkRangedChakra) &&
                Plugin.JobGauges.Get<global::Dalamud.Game.ClientState.JobGauge.Types.MNKGauge>().Chakra is >= 5 and <= 10) &&
            !(armed.Job == 30 && (melee.KeepTargetForMudra ||
                XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(actor))) ? visibleRanged : null;
        var visibleRangedOnly = scopedVisible is not null;
        if (scopedVisible is not null)
            selected = scopedVisible;
        if (liveAuto && !visibleRangedOnly && selected is not null)
        {
            if (!CanKeepVisible(selected)) selected = null;
            else initialTarget.ObserveSelected(selected.GameObjectId, eligible: true);
        }
        // A client-native clear during temporary untargetability is not a
        // deliberate clear of a live target. Recover only that exact prior
        // session enemy once after it really becomes legal again.
        var returningReceipt = initialTarget.ReturnableNativeLoss;
        if (liveAuto && inCombat && alive && selected is null && session.IsValid &&
            returningReceipt == session.Target &&
            Plugin.ObjectTable.SearchById(session.Target) is IBattleNpc returning &&
            XaiverTargetSelector.CanRecoverNativeReturn(actor, returning,
                returningReceipt, session.Target) &&
            initialTarget.TryTakeVisibleSelection(inCombat, Plugin.IsTraining, timelineOwnsActions,
                returning.GameObjectId, Plugin.TargetManager.Target?.GameObjectId ?? 0))
        {
            // Recheck native conditions immediately before actual write. No
            // retry after a rejected write and no change to the generic cohort.
            if (XaiverTargetSelector.CanRecoverNativeReturn(actor, returning,
                returningReceipt, session.Target))
            {
                Plugin.TargetManager.Target = returning;
                if (Plugin.TargetManager.Target?.GameObjectId == returning.GameObjectId)
                {
                    initialTarget.ObserveSelected(returning.GameObjectId, eligible: true);
                    selected = returning;
                }
            }
        }
        var needsSoftTarget = XaiverAutoTargetSync.MayResolveWithoutSelection(
            AutomaticTargeting, inCombat, Plugin.IsTraining, timelineOwnsActions, selected is not null);
        if (liveAuto && !visibleRangedOnly && (initialTarget.Pending || needsSoftTarget))
        {
            var candidateValid = automaticCandidate is { } candidate && XaiverTargetSelector.CanContinueAuto(actor, candidate);
            var keepSequence = !initialTarget.StartupPending && candidateValid && automaticCandidate?.GameObjectId == session.Target &&
                (session.Job == 31 && machinist.KeepTargetForWildfire || session.Job == 30 && melee.KeepTargetForMudra);
            if (!keepSequence && (now >= nextAutoSelection || (automaticCandidate is not null && !candidateValid)))
            {
                nextAutoSelection = now + Plugin.AutoTargetRefresh;
                var dragonLine = armed.Job == 22 && area;
                automaticCandidate = XaiverTargetSelector.Select(actor, Plugin.AutoTargetPriority, session.Target, dragonLine, area);
                candidateValid = automaticCandidate is not null && XaiverTargetSelector.CanContinueAuto(actor, automaticCandidate);
            }
            if (candidateValid && automaticCandidate is { } firstAutomatic && initialTarget.Pending)
            {
                var selectedNow = Plugin.TargetManager.Target;
                if (selectedNow is IBattleNpc nowEnemy && CanKeepVisible(nowEnemy))
                {
                    // Revalidate immediately before any visible write. A manual
                    // selection or return into native range must win this frame.
                    initialTarget.ObserveSelected(nowEnemy.GameObjectId, eligible: true);
                    selected = nowEnemy;
                }
                else if (XaiverTargetSelector.CanContinueAuto(actor, firstAutomatic) &&
                    initialTarget.TryTakeVisibleSelection(inCombat, Plugin.IsTraining, timelineOwnsActions,
                        firstAutomatic.GameObjectId, selectedNow?.GameObjectId ?? 0))
                {
                    Plugin.TargetManager.Target = firstAutomatic;
                    if (Plugin.TargetManager.Target?.GameObjectId == firstAutomatic.GameObjectId)
                        selected = firstAutomatic;
                }
            }

            // Only the startup or confirmed-loss receipt above may alter the visible
            // selection. Without that receipt, continue to use the internal enemy ID.
            if (needsSoftTarget && selected is null && candidateValid)
                selected = automaticCandidate;
        }
        else
        {
            automaticCandidate = null;
            nextAutoSelection = 0;
        }

        // A hard interrupt has its own observed, engaged caster. A missing damage
        // target must not suppress it wholesale. No offensive session is started.
        if (selected is null && alive && !Plugin.IsTraining)
        {
            using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
            if (targetlessInterrupt.TryUse(actor, now)) return;
        }

        // A manually observed invulnerable hostile may still cast raidwide/tankbuster.
        // Keep it out of the offensive selector and run only the existing tank defense path.
        var mitigationAnchor = selected is null && PickRotation(armed.Job) == tank &&
            Plugin.TargetManager.Target is IBattleNpc observed && XaiverPveTarget.IsAttackable(observed) &&
            XaiverPveTarget.HasConfirmedInvulnerability(observed) ? observed : null;
        if (!IsRunning)
        {
            if (now < nextInitialTargetCheck) return;
            nextInitialTargetCheck = now + 250;
            var first = selected ?? SelectedDistantMonkTarget(actor) ?? mitigationAnchor;
            if (first == null && PickRotation(armed.Job)?.AllowsTargetless != true && !TankTargetlessEnabled(armed.Job))
            {
                waitingForTarget = true;
                XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.TargetUnavailable);
                return;
            }

            var next = new XaiverAutoRun(armed.Job, armed.Actor, first?.GameObjectId ?? 0, armed.Territory);
            if (!ActivateSession(next, first))
            {
                Stop(status, diagnosticTrigger: XaiverRotationStopTrigger.ActivationFailed);
                return;
            }
        }

        activeEnemy = selected;
        if (activeEnemy is not { IsTargetable: true, CurrentHp: > 0 } target)
        {
            rangedApproach.Reset();
            if (activeRotation == tank) tank.ResetSaltObservation();
            ControllerGate("共用選敵後無有效攻擊目標；僅可執行合法無目標技能");
            if (!waitingForTarget) Plugin.ClearActionHints();
            waitingForTarget = true;
            if (activeRotation == machinist) machinist.ObserveQueenReceiptWithoutTarget(now);
            XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.TargetUnavailable);
            using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
            using var aoe = XaiverOffensiveAoeGuard.Begin(actor, null);
            if (activeRotation == melee && SelectedDistantMonkTarget(actor) is { } distantMonkTarget)
            {
                if (Plugin.MeleeQuickOptions(20).Has(XaiverMeleeQuickOption.MonkRangedChakra))
                    XaiverLiveDiagnostics.Gate(XaiverDecisionReason.MonkRangedMeditationOnlyTarget);
                melee.Update(actor, distantMonkTarget); // No retarget if the only activity is charging Chakra.
            }
            else if (mitigationAnchor is not null && activeRotation == tank)
                tank.Update(actor, mitigationAnchor, mitigationOnly: true);
            else if (activeRotation == tank && TankTargetlessEnabled(armed.Job))
                tank.Update(actor, null, mitigationOnly: true);
            else if (supportSession) activeRotation?.Update(actor, null);
            else if (session.Job == 42 && activeRotation == caster &&
                Plugin.PictomancerQuickOptions.Has(XaiverPictomancerQuickOption.PaintDuringDowntime) &&
                Plugin.ObjectTable.SearchById(session.Target) is IBattleNpc { CurrentHp: > 0, IsTargetable: false } previous)
                caster.Update(actor, previous, downtime: true);
            return;
        }
        if (waitingForTarget || session.Target != target.GameObjectId)
        {
            Plugin.ClearActionHints();
            targetReadyAt = now;
        }
        waitingForTarget = false;
        session = session with { Target = target.GameObjectId };

        if (activeRotation is { } executor)
        {
            using var decision = XaiverLiveDiagnostics.Begin(armed.Job, actor);
            using var aoe = XaiverOffensiveAoeGuard.Begin(actor, target,
                smartAuto: !visibleRangedOnly && AutomaticTargeting && area && !(session.Job == 31 && machinist.KeepTargetForWildfire) &&
                    !(session.Job == 30 && melee.KeepTargetForMudra));
            ControllerGate("已確認有效目標，進入職業技能選擇；不代表技能已送出");
            using var rangedOnly = XaiverVisibleRangedEngagement.Begin(actor, target, visibleRangedOnly, targetlessDefense: !ordinarySelected);
            var approach = rangedApproach.Observe(new(actor.ClassJob.RowId,actor.Level,actor.GameObjectId,actor.Address,
                target.GameObjectId,target.Address,Plugin.ClientState.TerritoryType),
                actor.Position,target.Position,target.HitboxRadius,Environment.TickCount64);
            using var prequeue = XaiverOrdinaryGcdQueue.Begin(actor, target, ordinaryGcdQueue, approach);
            executor.Update(actor, target);
            if (executor.Halted)
            {
                XaiverLiveDiagnostics.Record(armed.Job, XaiverDecisionStage.RotationGate, XaiverDecisionReason.NoCandidate, executor.Status);
                Stop(executor.Status, diagnosticTrigger: XaiverRotationStopTrigger.ExecutorHalted);
            }
        }
    }
}
