using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using XaiverRotation.Engine;
using Lumina.Excel.Sheets;
using GameAction = Lumina.Excel.Sheets.Action;
using GameItem = Lumina.Excel.Sheets.Item;
using ActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;

namespace Xaiver.Dalamud;

internal sealed class XaiverTimelineExecutor
{
    private readonly XaiverOpenerSequence sequence = new();
    private readonly XaiverDrkSaltNative saltStability = new();
    private static readonly XaiverMovingCountdown MachinistCountdownSamples = new();
    internal XaiverOpenerAction? TeachingStep =>
        sequence.PendingStep is { Kind: not XaiverOpenerActionKind.Item } step ? step : null;
    private XaiverTimelinePlan? plan;
    private XaiverTimelinePlan? authorized;
    private XaiverTimelineContext owner;
    private long lastArmedAt;
    private (bool Automatic, bool Area)? suspendedWipeMode;
    private readonly XaiverWipeOpenerRetry retry = new();
    private ulong pinnedEnemy;
    private int lastAttemptedIndex = -1;
    private (XaiverTimelineJournalState State, string Detail) attemptDetail;
    private Action<int, XaiverOpenerAction, XaiverTimelineJournalState, long>? onSkipped;

    private bool Block(XaiverTimelineJournalState state, string detail)
    {
        attemptDetail = (state, detail);
        return false;
    }

    private static void RecordStep(XaiverTimelineJournal journal, int index, XaiverOpenerAction step,
        XaiverTimelineJournalState state, long? at, string detail = "") =>
        journal.Record(new($"step:{index}", step.Label, step.At, at, state, detail, step.Row));
    internal string Status { get; private set; } = "";
    internal bool Active => sequence.IsActive;
    internal bool ReservesCountdownReassemble
    {
        get
        {
            if (!Active || plan is null) return false;
            foreach (var step in plan.OpenerActions)
                if (step.At < 0 && step.Self && step.Kind == XaiverOpenerActionKind.Ability && step.Row == 2876)
                    return true;
            return false;
        }
    }
    internal bool RetryPending => retry.IsPending;
    internal int PendingCount => Active ? sequence.PendingCount : 0;
    internal XaiverOpenerAction? PeekPending(int offset) => Active ? sequence.PeekPending(offset) : null;
    internal int? ConfirmedWeaves => Active ? sequence.ConfirmedWeaves : null;

    internal XaiverOpenerRetryGrant? CaptureWipeRetry(XaiverTimelinePlayback playback, bool enabled, bool automatic, bool area, long now)
    {
        // The timeline may have stopped just before the native wipe event because the local player died.
        var observed = XaiverTimelineObservation.Context(requireAlive: false);
        return (enabled || suspendedWipeMode.HasValue) && !Plugin.IsTraining && authorized is { } candidate &&
            ReferenceEquals(candidate, playback.Plan) && (!observed.IsValid || observed == owner) &&
            (playback.IsArmed || (now >= lastArmedAt && now - lastArmedAt < 30_000))
            ? new(candidate, owner, suspendedWipeMode?.Automatic ?? automatic, suspendedWipeMode?.Area ?? area) : null;
    }

    internal void QueueWipeRetry(XaiverOpenerRetryGrant grant, long now)
    {
        retry.Queue(grant, now);
        Status = "團滅：已清除舊起手，等待復活與退戰後自動預備。";
    }

    internal void ObserveWipeRetry(XaiverTimelinePlayback playback, CombatAutoRotation rotation, long now, bool visible)
    {
        if (!retry.IsPending) return;
        var candidate = retry.Consume(playback.Plan, XaiverTimelineObservation.Context(requireAlive: false), now,
            visible && Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.IsTraining,
            Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 } && !Plugin.Condition[ConditionFlag.Unconscious],
            Plugin.Condition[ConditionFlag.InCombat],
            Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent],
            ReadCountdown() != null);
        if (candidate is { } next)
        {
            if (playback.Arm(next.Owner, alreadyInCombat: false))
            {
                rotation.Start(areaMode: next.AreaMode, automatic: next.AutomaticTargeting, allowInitialSelection: false);
                if (rotation.IsEnabled)
                {
                    Arm(next.Plan);
                    Status = "團滅後已自動預備，等待下一次倒數或進入戰鬥。";
                    return;
                }
            }
            playback.Stop("無法重新預備自動起手，請確認職業循環設定。");
        }
        if (!retry.IsPending) Status = "已取消自動重新預備。";
    }

    internal void SuspendWipeAuthorization(bool automatic, bool area)
    {
        Reset();
        if (authorized is not null) suspendedWipeMode = (automatic, area);
    }

    internal void Forget()
    {
        Reset();
        retry.Cancel();
        authorized = null;
        owner = default;
        lastArmedAt = 0;
        suspendedWipeMode = null;
    }

    internal void Arm(XaiverTimelinePlan candidate)
    {
        Reset();
        retry.Cancel();
        plan = authorized = candidate;
        owner = XaiverTimelineObservation.Context();
        lastArmedAt = Environment.TickCount64;
        suspendedWipeMode = null;
        sequence.Arm(candidate.OpenerActions);
        Status = "自動起手已預備，等待遊戲倒數或進入戰鬥。";
    }

    internal void Reset()
    {
        sequence.Stop();
        saltStability.Reset();
        provokeReceipt=null;
        waitingP5MissionaryCooldown=null;
        rejectedTbnDemand = null;
        rejectedTbnAt = -1;
        pinnedEnemy = 0;
        lastAttemptedIndex = -1;
        onSkipped = null;
        plan = null;
        Status = "";
    }

    internal unsafe bool Tick(XaiverTimelinePlayback playback, long now)
    {
        if (authorized is not null && !ReferenceEquals(playback.Plan, authorized)) Forget();
        if (playback.IsArmed && ReferenceEquals(playback.Plan, authorized)) lastArmedAt = now;
        if (plan == null) return false;
        if (!playback.IsArmed || !ReferenceEquals(playback.Plan, plan) || Plugin.IsTraining ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            Plugin.ClientState.IsPvP || Plugin.Condition[ConditionFlag.Unconscious])
        {
            Reset();
            return false;
        }
        if (!sequence.IsActive) return false;
        var fighting = playback.InProgress;
        var target = Plugin.TargetManager.Target as IBattleNpc;
        saltStability.Observe(player, target, now);
        if (pinnedEnemy != 0 && target?.GameObjectId != pinnedEnemy)
        {
            if (sequence.PendingStep is { } abandoned)
                RecordStep(playback.Journal, sequence.StepIndex, abandoned, XaiverTimelineJournalState.Cancelled,
                    fighting ? playback.Elapsed : null, "原目標變更；不補放。");
            sequence.Stop();
            Status = "起手已停止：原目標已變更，不補放技能。";
            return false;
        }

        long? countdown = fighting ? null :
            player.ClassJob.RowId == 31 && sequence.PendingStep is { Row: 2876, At: < 0, Self: true }
                ? ReadMachinistCountdown(out _) : ReadCountdown();
        var at = fighting ? playback.Elapsed : countdown.HasValue ? -countdown.Value : (long?)null;
        onSkipped ??= (index, step, state, when) => RecordStep(playback.Journal, index, step, state, when,
            state switch
            {
                XaiverTimelineJournalState.MissingGcd => "此格的 GCD 沒有送出。",
                XaiverTimelineJournalState.SkillDisabled => "此技能已停用，略過後繼續起手。",
                _ => "已超過可送出的時限。",
            });
        var before = sequence.PendingStep;
        var beforeIndex = sequence.StepIndex;
        var next = sequence.Next(now, fighting, playback.Elapsed, countdown, onSkipped,
            step => step.Kind == XaiverOpenerActionKind.Item || AllowsActionForm(step.Row, player.ClassJob.RowId));
        if (before is { } cancelled && !sequence.IsActive && sequence.StepIndex == 0)
            RecordStep(playback.Journal, beforeIndex, cancelled, XaiverTimelineJournalState.Cancelled, at,
                "倒數取消、重新開始，或原戰鬥已結束。");
        if (next is { } action)
        {
            lastAttemptedIndex = sequence.StepIndex;
            if (!fighting && action is { Row: 2876, At: < 0, Self: true } &&
                player.ClassJob.RowId == 31 && HasOwnStatus(player, 851))
            {
                RecordStep(playback.Journal, sequence.StepIndex, action, XaiverTimelineJournalState.Cancelled,
                    at, "已有整備狀態，跳過以免用掉第二次充能。");
                sequence.Accepted();
                return false;
            }
            if (action.BeforeFirstGcd && ActionManager.Instance() != null)
            {
                var nativeGcd = ActionManager.Instance()->GetRecastGroupDetail(57);
                if (nativeGcd != null && nativeGcd->IsActive && sequence.SkipIssuedZeroGcd())
                {
                    RecordStep(playback.Journal, sequence.StepIndex - 1, action, XaiverTimelineJournalState.Cancelled,
                        at, "已觀察到 GCD 運作，0GCD 不再補放。");
                    return sequence.IsActive && fighting;
                }
            }
            if (Submit(player, target, action, fighting, countdown))
            {
                RecordStep(playback.Journal, sequence.StepIndex, action, XaiverTimelineJournalState.Accepted,
                    at, "客戶端已接受；不等於命中。");
                if (!action.Self && target is not null) pinnedEnemy = target.GameObjectId;
                sequence.Accepted();
                Status = $"自動起手已送出：{action.Label}。";
                return true;  // Never submit from the regular rotation in the same frame.
            }
            RecordStep(playback.Journal, sequence.StepIndex, action, attemptDetail.State, at, attemptDetail.Detail);
            Status = $"自動起手等待：{action.Label}（{attemptDetail.Detail}）。";
        }
        if (sequence.PendingStep is { } pending && (fighting || countdown.HasValue))
        {
            if (sequence.StepIndex != lastAttemptedIndex)
                RecordStep(playback.Journal, sequence.StepIndex, pending, XaiverTimelineJournalState.WaitingForTime, at);
            var intended = pending.Self || pending.Kind == XaiverOpenerActionKind.Item
                ? player.GameObjectId : target?.GameObjectId ?? 0;
            Plugin.NextAction.Observe(pending.Row, pending.Label, intended, now, XaiverNextActionStage.Scheduled);
        }
        if (!sequence.IsActive)
            Status = "自動起手已結束或取消；不會補放過期動作。";
        return sequence.IsActive && fighting;
    }

    internal static unsafe bool HasVisibleCountdown()
    {
        var agent = AgentCountDownSettingDialog.Instance();
        return agent != null && (agent->ShowingCountdown || ReadCountdown() is > 0);
    }

    internal static unsafe long? ReadCountdown()
    {
        var agent = AgentCountDownSettingDialog.Instance();
        if (agent == null || !agent->Active || !float.IsFinite(agent->TimeRemaining) ||
            agent->TimeRemaining is <= 0 or > 120)
            return null;
        return (long)(agent->TimeRemaining * 1000);
    }

    internal static unsafe long? ReadMachinistCountdown(out string source)
    {
        var agent = AgentCountDownSettingDialog.Instance();
        if (agent == null)
        {
            MachinistCountdownSamples.Reset();
            source = "遊戲倒數未載入";
            return null;
        }
        var observed = MachinistCountdownSamples.Observe(agent->ShowingCountdown, agent->CountdownAddonId,
            agent->InitiatorId, agent->TimeRemaining, Environment.TickCount64);
        var result = XaiverMachinistLivePolicy.ReadMachinistCountdown(agent->Active, agent->ShowingCountdown,
            agent->CountdownAddonId, agent->InitiatorId, agent->TimeRemaining, agent->PrevTimeRemaining) ?? observed;
        source = result.HasValue ? agent->Active ? "遊戲倒數" : "已確認正在遞減的畫面倒數" :
            agent->ShowingCountdown ? "倒數畫面存在，尚未收到有效秒數" : "沒有倒數訊號";
        return result;
    }

    private long nextLiveSkillAttempt;
    private XaiverProvokeReceipt? provokeReceipt;
    private XaiverRaidMitigationTicket? waitingP5MissionaryCooldown;
    private XaiverRaidMitigationTicket? rejectedTbnDemand;
    private long rejectedTbnAt = -1;

    internal unsafe bool TryLiveSkill(XaiverTimelinePlayback playback, long now)
    {
        saltStability.Observe(Plugin.ObjectTable.LocalPlayer, Plugin.TargetManager.Target as IBattleNpc, now);
        var nextCue=playback.NextLiveSkill();
        if(nextCue is null)provokeReceipt=null;
        if (nextCue?.DrkMitigationTicket != waitingP5MissionaryCooldown) waitingP5MissionaryCooldown=null;
        if (nextCue is not { } cue || now < nextLiveSkillAttempt ||
            Plugin.IsTraining || Plugin.ClientState.IsPvP || !Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            player.ClassJob.RowId != cue.Job)
            return false;
        nextLiveSkillAttempt = now + 100;
        var provoke = cue.ActionId==XaiverTimelineProvokeTarget.Action;
        XaiverProvokePermit finalProvoke= XaiverProvokePermit.Permit;
        bool CheckProvoke()
        {
            finalProvoke=XaiverTimelineProvokeNative.Verify(playback,cue,player,provokeReceipt,out var checkedTarget);
            if(finalProvoke!=XaiverProvokePermit.Permit)return false;
            provokeReceipt=checkedTarget;
            return true;
        }
        if(provoke && !CheckProvoke())
        {
            playback.FinishLiveSkill(cue,false,XaiverTimelineProvokeTarget.Explain(finalProvoke));
            provokeReceipt=null;
            return false;
        }
        var manager = ActionManager.Instance();
        if (manager == null || Plugin.WaitingForActionConfirmation(manager, now))
        {
            playback.DisplayDrkMitigationWait(cue, XaiverTimelineJournalState.ClientBusy, "等待前一個原生技能確認。");
            return false;
        }
        var actions = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!actions.TryGetRow(cue.ActionId, out var action))
        {
            playback.FinishLiveSkill(cue, false, "找不到指定技能。");
            return false;
        }
        var ability = action.ActionCategory.RowId == 4;
        // A scheduled role-utility cue must not cancel an underway mudra/TCJ.
        // Return without completing it; normal queue deadlines still decide
        // whether it can be retried after the native sequence ends.
        if (cue.Job == 30 && action.IsRoleAction &&
            XaiverManualPositionalPreview.HasActiveNinjaMudraOrTenChiJin(player))
            return false;
        if (cue.Job == 38 && action.IsRoleAction &&
            RangedLivePreview.HasActiveDancerImprovisation(player))
            return false;
        var step = new XaiverOpenerAction(cue.At, cue.DrkMitigationTicket is { } timed ? timed.EndsAt - 600 : cue.At + 3000, cue.ActionId, cue.Label,
            ability ? XaiverOpenerActionKind.Ability : XaiverOpenerActionKind.Gcd,
            action.CanTargetSelf && !action.CanTargetHostile);
        bool scopedSheltron = cue.SheltronTicket.HasValue;
        if (playback.IsUcobPldStAutoMitigation &&
            (!step.Self || !ability || manager->GetAdjustedActionId(cue.ActionId) != cue.ActionId ||
             (scopedSheltron ? cue.ActionId is not (XaiverUcobSheltron.Action or XaiverUcobSheltron.Rampart or
                 XaiverUcobSheltron.Sentinel or XaiverUcobSheltron.Reprisal) : cue.ActionId != 3540 || !cue.ObservedBossTicket.HasValue)))
        {
            playback.FinishLiveSkill(cue, false, "僅可用確認原生自身幕簾，其他技能形態不送出。");
            return false;
        }
        if (ValidateAction(step, cue.Job) != XaiverOpenerIssue.None)
        {
            playback.FinishLiveSkill(cue, false, "非目前職業可用、非自用／敵對技能，或需地面指定。");
            return false;
        }
        if (!AllowsActionForm(cue.ActionId, cue.Job))
        {
            playback.FinishLiveSkill(cue, false, "職業技能開關已停用。");
            return false;
        }
        var enemy = Plugin.TargetManager.Target as IBattleNpc;
        if (cue.ObservedBossTicket.HasValue &&
            playback.CheckObservedBossSubmission(cue, enemy?.GameObjectId ?? 0, enemy?.BaseId ?? 0,
                enemy is not null && XaiverPveTarget.IsAttackable(enemy), now) != XaiverRaidBindingPermit.Permit)
        {
            playback.FinishLiveSkill(cue, false, "王或戰鬥階段已變更，這筆技能不補放。");
            return false;
        }
        if (!step.Self)
        {
            if (enemy is null || !XaiverPveTarget.IsAttackable(enemy) ||
                player.Address == nint.Zero || enemy.Address == nint.Zero ||
                ActionManager.GetActionInRangeOrLoS(cue.ActionId,
                    (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)player.Address,
                    (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)enemy.Address) != 0)
                return false;
        }

        // Existing weapon-cycle tracking remains authoritative. Require an observed
        // local GCD before offering an extra weave from the timeline.
        if (ability)
        {
            var gcd = manager->GetRecastGroupDetail(57);
            if (gcd == null || !gcd->IsActive || !float.IsFinite(gcd->Elapsed) || !float.IsFinite(gcd->Total) ||
                gcd->Elapsed < 0 || gcd->Elapsed >= gcd->Total)
            {
                playback.DisplayDrkMitigationWait(cue, XaiverTimelineJournalState.WeaveWindow, "尚無合法的原生 GCD 插技窗口。");
                return false;
            }
            var estimatedStart = now - (long)(gcd->Elapsed * 1000);
            var recentTrace = Plugin.Trace.NewestFirst();
            var hasAcceptedGcd = recentTrace.Any(x => x.Tick >= estimatedStart - 300 && !x.IsItem &&
                actions.TryGetRow(x.Row, out var prior) && prior.ActionCategory.RowId is 2 or 3);
            // In this one-defense mode native active global recast can reflect a
            // manual GCD; not a reason to skip the queue, lock, readiness, or
            // minimum remaining recast checks. Use only its early weave window.
            if (!hasAcceptedGcd && (!playback.IsUcobPldStAutoMitigation || gcd->Elapsed is < 0.55f or > 0.85f))
            {
                playback.DisplayDrkMitigationWait(cue, XaiverTimelineJournalState.WeaveWindow, "等待本場已確認的 GCD。");
                return false;
            }
            var alreadyWoven = recentTrace.Count(x => x.Tick >= estimatedStart &&
                (x.IsItem || actions.TryGetRow(x.Row, out var prior) && prior.ActionCategory.RowId == 4));
            if (!XaiverWeaveBudget.CanWeave(alreadyWoven, gcd->Total - gcd->Elapsed, XaiverWeaveBudget.IsShortCycle(gcd->Total)))
            {
                playback.DisplayDrkMitigationWait(cue, XaiverTimelineJournalState.WeaveWindow, "插技預算或剩餘 GCD 不足。");
                return false;
            }
        }

        if (cue.ScopedMornCastAt is { } mornCastAt)
        {
            var castCheckAt = Environment.TickCount64;
            if (enemy is null || !XaiverPveTarget.IsAttackable(enemy) || !enemy.IsCasting ||
                enemy.CastActionType != (byte)ActionType.Action || enemy.CastActionId != 9964 ||
                !float.IsFinite(enemy.TotalCastTime) || enemy.TotalCastTime is < 5.85f or > 6.15f ||
                !float.IsFinite(enemy.CurrentCastTime) || enemy.CurrentCastTime is < 0 or > 3 ||
                Math.Abs(castCheckAt - (long)(enemy.CurrentCastTime * 1000) - mornCastAt) > 150)
            {
                playback.FinishLiveSkill(cue, false, "Morn Afah 原生讀條已中斷或變更，幕簾不補放。");
                return false;
            }
        }
        if (cue.ScopedUwuPurgeCastAt is { } purgeCastAt)
        {
            var checkedAt = Environment.TickCount64;
            if (enemy is null || !XaiverPveTarget.IsAttackable(enemy) || !enemy.IsCasting ||
                enemy.CastActionType != (byte)ActionType.Action || enemy.CastActionId != 11143 ||
                !float.IsFinite(enemy.TotalCastTime) || enemy.TotalCastTime is < 3.85f or > 4.15f ||
                !float.IsFinite(enemy.CurrentCastTime) || enemy.CurrentCastTime < 0 ||
                enemy.TotalCastTime - enemy.CurrentCastTime < .35f ||
                Math.Abs(checkedAt - (long)(enemy.CurrentCastTime * 1000) - purgeCastAt) > 150)
            {
                playback.FinishLiveSkill(cue, false, "魔導火光原生讀條已中斷、變更或過期，不補放。");
                return false;
            }
        }
        if (cue.SheltronTicket is { } sheltron)
        {
            // Re-read the actual cast at the native submission boundary. Not the
            // selected target, target-of-target, enmity order, or log hit victim.
            var caster = Plugin.ObjectTable.SearchById(sheltron.Boss) as IBattleNpc;
            var spentCheckAt = Environment.TickCount64;
            if (cue.ActionId == XaiverUcobSheltron.Reprisal &&
                !CanApplyScopedReprisal(sheltron, caster, player, enemy))
            {
                playback.FinishLiveSkill(cue, false, "未確認雪仇只覆蓋指定王、已減傷或距離不符。");
                return false;
            }
            var permit = CheckScopedSheltronNative(playback, cue, caster, player, spentCheckAt);
            if (permit == XaiverSheltronPermit.Wait) return false;
            if (permit != XaiverSheltronPermit.Permit)
            {
                playback.FinishLiveSkill(cue, false, "讀條、實際目標或時間窗失效，盾陣不補放。");
                return false;
            }
        }
        XaiverRaidMitigationTicket? allyTicket = null;
        if (cue.DrkMitigationTicket is { } drk)
        {
            var decision = CheckDrkMitigationNative(playback, cue, drk, player, manager, action,
                out var waitCooldown, wasCooldownWaiting:waitingP5MissionaryCooldown==drk);
            if(waitCooldown)waitingP5MissionaryCooldown=drk;
            if (decision is XaiverRaidMitigationDecision.Waiting or XaiverRaidMitigationDecision.SoloUnconfirmed or
                XaiverRaidMitigationDecision.SharedUnconfirmed or XaiverRaidMitigationDecision.CoTankUnconfirmed)
            {
                if(waitCooldown)playback.DisplayDrkMitigationWait(cue,XaiverTimelineJournalState.WaitingForTime,
                    "暗黑布道冷卻可於本次原生讀條合法窗口內轉好，等待並重新核對；不補放、不替換。");
                else playback.DisplayDrkMitigationDecision(cue, decision);
                return false;
            }
            if (decision != XaiverRaidMitigationDecision.Ready)
            {
                waitingP5MissionaryCooldown=null;
                playback.FinishDrkMitigation(cue, decision);
                return false;
            }
            if (drk.Assignment.Recipient == XaiverRaidMitigationRecipient.CoTank)
                allyTicket = drk; // only the typed native cast ticket can name a friendly target
        }
        if (!Submit(player, enemy, step, fighting: true, countdown: null, allyTicket: allyTicket,
            finalProvokeGuard: provoke ? () =>
            {
                if(!CheckProvoke())return false;
                if(provokeReceipt?.Instance==enemy?.GameObjectId)return true;
                finalProvoke=XaiverProvokePermit.WrongSelection;
                return false;
            } : null))
        {
            if(provoke && finalProvoke!=XaiverProvokePermit.Permit)
            {
                playback.FinishLiveSkill(cue,false,XaiverTimelineProvokeTarget.Explain(finalProvoke));
                provokeReceipt=null;
                return false;
            }
            // An actual native refusal is distinct from waiting for a weave or
            // an early cast. The original retry path stays, but does not keep
            // the resource strategy locked on the failed demand.
            if (cue.DrkMitigationTicket is { Assignment.Action: XaiverUcobDrkMitigation.Tbn } failedTbn &&
                attemptDetail.State == XaiverTimelineJournalState.Rejected)
            {
                rejectedTbnDemand = failedTbn;
                rejectedTbnAt = Environment.TickCount64;
            }
            return false;
        }
        waitingP5MissionaryCooldown=null;
        playback.FinishLiveSkill(cue, true, "遊戲已接受送招。");
        if(provoke)provokeReceipt=null;
        return true;
    }

    internal unsafe bool HasVerifiedDrkTbnDemand(XaiverTimelinePlayback playback, IPlayerCharacter player,
        ActionManager* manager, long now)
    {
        const uint tbn = XaiverUcobDrkMitigation.Tbn;
        if (Active || RetryPending || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            Plugin.ClientState.IsPvP || !Plugin.ClientState.IsLoggedIn ||
            Plugin.Transitioning || Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.Condition[ConditionFlag.Unconscious] || player.CurrentHp == 0 || player.IsDead || player.IsCasting ||
            Plugin.ObjectTable.LocalPlayer?.GameObjectId != player.GameObjectId || player.CurrentMp < 3000 ||
            manager == null || manager->ActionQueued || !AllowsActionForm(tbn,player.ClassJob.RowId) ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(tbn,out var action))
            return false;
        foreach (var cue in playback.PendingVerifiedDrkTbn(player.GameObjectId,now,nextLiveSkillAttempt))
        {
            if (cue.DrkMitigationTicket is not { } ticket) continue;
            if (rejectedTbnDemand == ticket && rejectedTbnAt >= 0 && now - rejectedTbnAt is >= 0 and <= 5000)
                continue;
            var step = new XaiverOpenerAction(cue.At,ticket.EndsAt-600,tbn,cue.Label,XaiverOpenerActionKind.Ability,true);
            if (ValidateAction(step,cue.Job) != XaiverOpenerIssue.None) continue;
            var decision = CheckDrkMitigationNative(playback,cue,ticket,player,manager,action,out _,reserveProbe:true);
            if (decision is XaiverRaidMitigationDecision.Ready or XaiverRaidMitigationDecision.Waiting)
                return true;
        }
        return false;
    }

    private static unsafe XaiverRaidMitigationDecision CheckDrkMitigationNative(XaiverTimelinePlayback playback,
        XaiverTimelineCue cue, XaiverRaidMitigationTicket ticket, IPlayerCharacter player,
        ActionManager* manager, GameAction action, out bool waitCooldown, bool reserveProbe = false,
        bool wasCooldownWaiting = false)
    {
        waitCooldown=false;
        if (!XaiverUcobDrkMitigation.Scope(player.ClassJob.RowId, Plugin.ClientState.TerritoryType, player.Level) ||
            Plugin.Transitioning || Plugin.ViewingCutscene || !action.IsPlayerAction || action.IsPvP ||
            action.ActionCategory.RowId != 4 || !action.CanTargetSelf || action.CanTargetHostile ||
            action.TargetArea || action.ClassJobLevel > player.Level ||
            manager->GetAdjustedActionId(cue.ActionId) != cue.ActionId ||
            ticket.Assignment.Recipient == XaiverRaidMitigationRecipient.CoTank &&
                (cue.ActionId != XaiverUcobDrkMitigation.Tbn || !action.CanTargetParty))
            return XaiverRaidMitigationDecision.InvalidCast;
        var expectedCategory = cue.ActionId == XaiverUcobDrkMitigation.LivingDead
            ? XaiverEmergencyInvulnerabilityPolicy.For(XaiverUcobDrkMitigation.Job)?.JobCategory ?? 0
            : XaiverTankDefensePolicy.ExpectedActionCategory(XaiverUcobDrkMitigation.Job, cue.ActionId);
        if (expectedCategory == 0 || action.ClassJobCategory.RowId != expectedCategory ||
            action.IsRoleAction != (cue.ActionId is XaiverUcobDrkMitigation.Rampart or XaiverUcobDrkMitigation.Reprisal))
            return XaiverRaidMitigationDecision.InvalidCast;
        var caster = Plugin.ObjectTable.SearchById(ticket.Boss) as IBattleNpc;
        if (XaiverUcobDrkMitigation.IsEarlyM2(ticket.Assignment))
        {
            if (reserveProbe || caster is null || !XaiverPveTarget.IsAttackable(caster) || caster.IsCasting ||
                Plugin.DutyState.ContentFinderCondition.RowId!=280 || player.IsCasting || player.IsDead || caster.IsDead ||
                (caster.StatusFlags & StatusFlags.InCombat)==0 || action.RowId!=XaiverUcobDrkMitigation.DarkMissionary ||
                action.ClassJobLevel!=66 || action.Range!=0 || action.EffectRange!=30 || action.Recast100ms!=900 || action.Cast100ms!=0)
                return XaiverRaidMitigationDecision.Stale;
            var members=ReadDrkParty();
            bool inRange=members.Count==8 && members.Any(p=>p.GameObjectId==player.GameObjectId) && members.All(p=>p.CurrentHp>0 && !p.IsDead && p.MaxHp>=p.CurrentHp && (p.StatusFlags&StatusFlags.Hostile)==0 &&
                float.IsFinite(System.Numerics.Vector3.Distance(player.Position,p.Position)) &&
                System.Numerics.Vector3.Distance(player.Position,p.Position)<=30);
            bool hasBuff=player.StatusList.Any(s=>s.StatusId==1894 && float.IsFinite(s.RemainingTime)&&s.RemainingTime>XaiverUcobDrkMitigation.EarlyM2CoverageSeconds(playback.Elapsed-ticket.StartedAt));
            bool canUse=inRange && !manager->IsRecastTimerActive(ActionType.Action,cue.ActionId) &&
                manager->GetActionStatus(ActionType.Action,cue.ActionId,player.GameObjectId)==0;
            return playback.CheckDrkEarlyM2Submission(cue,caster.GameObjectId,caster.BaseId,player.GameObjectId,
                Environment.TickCount64,player.Level,true,hasBuff,canUse);
        }
        if (caster is null || !XaiverPveTarget.IsAttackable(caster) || !caster.IsCasting ||
            caster.CastActionType != (byte)ActionType.Action || caster.IsCastInterruptible ||
            caster.CastActionId != ticket.Assignment.Cast)
            return XaiverRaidMitigationDecision.WrongBossOrPhase;
        var length = caster.TotalCastTime;
        var elapsed = caster.CurrentCastTime;
        if (!float.IsFinite(length) || !float.IsFinite(elapsed) || length <= 0 ||
            elapsed < 0 || elapsed >= length)
            return XaiverRaidMitigationDecision.InvalidCast;
        var now = Environment.TickCount64;
        var start = now - (long)(elapsed * 1000);
        float remaining = length - elapsed;
        var sample = new XaiverRaidMitigationSample(caster.GameObjectId, caster.BaseId,
            playback.ObservedUcobPhase, caster.CastActionId, caster.CastTargetObjectId, start,
            start + (long)(length * 1000), AliveAndTargetable: true);
        var assignment = ticket.Assignment;
        var party = (XaiverUcobDrkMitigation.IsGoldenSolo(assignment) ||
            XaiverUcobDrkMitigation.IsGoldenShared(assignment) ||
            assignment.Recipient == XaiverRaidMitigationRecipient.CoTank) ? ReadDrkParty() : [];
        var center = party.SingleOrDefault(p => p.GameObjectId == caster.CastTargetObjectId);
        var geometry = center is null ? [] : PositionsAround(party, center);
        bool sharedConfirmed = XaiverUcobDrkMitigation.IsGoldenShared(assignment) &&
            XaiverUcobDrkMitigation.SharedVerified(player.GameObjectId, caster.CastTargetObjectId,
                Plugin.PartyList.IsAlliance, geometry);
        bool coTankConfirmed = assignment.Recipient == XaiverRaidMitigationRecipient.CoTank &&
            center is not null && XaiverUcobDrkMitigation.CoTankVerified(player.GameObjectId, caster.CastTargetObjectId,
                Plugin.PartyList.IsAlliance, geometry) && DrkAllyRange(player, center);
        var actionTarget = assignment.Recipient == XaiverRaidMitigationRecipient.CoTank ?
            (coTankConfirmed ? center : null) : player;
        var active = (actionTarget?.StatusList.Where(s => float.IsFinite(s.RemainingTime) && s.RemainingTime > remaining)
            .Select(s => s.StatusId)) ?? Enumerable.Empty<uint>();
        bool covered = cue.ActionId == XaiverUcobDrkMitigation.LivingDead ?
            active.Any(s => s is 810 or 811 or 3255) :
            assignment.Recipient != XaiverRaidMitigationRecipient.Party && (assignment.TeamPlan&&assignment.Phase==5 ?
                XaiverUcobDrkMitigation.ExactTeamCoverage(cue.ActionId,active) : playback.IsLayeredP4(assignment) ?
                XaiverUcobDrkMitigation.P4LayerCovered(cue.ActionId,active) : XaiverTankDefensePolicy.Protected(active));
        bool ready = actionTarget is not null && !manager->IsRecastTimerActive(ActionType.Action, cue.ActionId) &&
            manager->GetActionStatus(ActionType.Action, cue.ActionId, actionTarget.GameObjectId) == 0;
        // Waiting is returned before action availability by the normal
        // scheduler. The resource probe MUST prove every real requirement
        // even for these first few hundred milliseconds before the legal lead.
        if (reserveProbe)
        {
            if (!ready || covered || !XaiverDarkKnightPolicy.TbnDemandWindow(now,sample.EndsAt,now,
                    confirmed:true,ready:ready,covered:covered,rejected:false))
                return XaiverRaidMitigationDecision.Unavailable;
            if (assignment.Recipient == XaiverRaidMitigationRecipient.CoTank && !coTankConfirmed)
                return XaiverRaidMitigationDecision.CoTankUnconfirmed;
            if (XaiverUcobDrkMitigation.IsGoldenShared(assignment) && !sharedConfirmed)
                return XaiverRaidMitigationDecision.SharedUnconfirmed;
        }
        float reprisalDistance=float.NaN;
        if (ticket.Assignment.Recipient == XaiverRaidMitigationRecipient.Party)
        {
            if (cue.ActionId == XaiverUcobDrkMitigation.Reprisal)
            {
                var distance = System.Numerics.Vector3.Distance(player.Position, caster.Position);
                reprisalDistance=distance;
                if (assignment.TeamPlan&&assignment.Phase==5 ? !XaiverUcobDrkMitigation.TeamReprisalInRange(distance) : !float.IsFinite(distance)||distance>5f) ready=false;
                covered = caster.StatusList.Any(s => s.StatusId == 1193 && s.RemainingTime > remaining);
                foreach (var obj in Plugin.ObjectTable)
                    if (obj is IBattleNpc npc && npc.GameObjectId != caster.GameObjectId && XaiverPveTarget.IsAttackable(npc))
                    {
                        var other = System.Numerics.Vector3.Distance(player.Position, npc.Position);
                        if (!float.IsFinite(other) || !float.IsFinite(npc.HitboxRadius) ||
                            other <= 5f + npc.HitboxRadius) ready = false;
                    }
            }
            else
            {
                int members = 1;
                covered = assignment.TeamPlan&&assignment.Phase==5 ? XaiverUcobDrkMitigation.ExactTeamCoverage(cue.ActionId,active) : XaiverTankDefensePolicy.GroupProtected(active);
                for (int i = 0; i < Math.Min(8, Plugin.PartyList.Length); ++i)
                {
                    if (Plugin.PartyList[i]?.GameObject is not IPlayerCharacter p) { ready = false; continue; }
                    if (p.GameObjectId == player.GameObjectId || p.CurrentHp == 0) continue;
                    ++members;
                    var distance = System.Numerics.Vector3.Distance(player.Position, p.Position);
                    if (!float.IsFinite(distance) || distance > 30) ready = false;
                    if (!(assignment.TeamPlan&&assignment.Phase==5) && XaiverTankDefensePolicy.GroupProtected(p.StatusList.Where(s =>
                        float.IsFinite(s.RemainingTime) && s.RemainingTime > remaining).Select(s => s.StatusId)))
                        covered = true;
                }
                if (members < 2) ready = false;
            }
        }
        bool soloConfirmed = XaiverUcobDrkMitigation.IsGoldenSolo(assignment) &&
            XaiverUcobDrkMitigation.SoloVerified(player.GameObjectId, Plugin.PartyList.IsAlliance,
                PositionsAround(party, player));
        var decision = playback.CheckDrkMitigationSubmission(cue, sample, player.GameObjectId, now, player.Level,
            covered, ready, player.CurrentMp, soloConfirmed, sharedConfirmed, coTankConfirmed,reserveProbe);
        if(assignment.TeamPlan&&assignment.Phase==5&&cue.ActionId==XaiverUcobDrkMitigation.Reprisal &&
            XaiverUcobDrkMitigation.TeamReprisalMayWait(reprisalDistance,remaining,covered,decision))
            return XaiverRaidMitigationDecision.Waiting;
        // Do not promote any unrelated unavailable action. Only the already
        // authorized, current P5 Missionary ticket can wait for a verified
        // recast, and later frames must keep the same actual target/party.
        if(!reserveProbe && XaiverUcobDrkMitigation.IsP5Missionary(ticket.Assignment))
        {
            if(wasCooldownWaiting && (decision is XaiverRaidMitigationDecision.Ready or XaiverRaidMitigationDecision.Waiting) &&
                !XaiverP5MissionaryCooldownNative.Recheck(ticket,player,caster,manager,action))
                return XaiverRaidMitigationDecision.Unavailable;
            // The relative ticket can expire before a slightly shifted native
            // estimate. Never use the later endpoint for a recovery promise.
            var remainingWindow=Math.Min(remaining,(ticket.EndsAt-playback.Elapsed)/1000f);
            if(decision==XaiverRaidMitigationDecision.Unavailable && !covered &&
                XaiverP5MissionaryCooldownNative.MayWait(ticket,player,caster,manager,action,remainingWindow))
            {
                waitCooldown=true;
                return XaiverRaidMitigationDecision.Waiting;
            }
        }
        return decision;
    }

    private static List<IPlayerCharacter> ReadDrkParty()
    {
        var party = new List<IPlayerCharacter>();
        if (!Plugin.PartyList.IsAlliance && Plugin.PartyList.Length == 8)
            for (int i = 0; i < 8; i++)
            {
                if (Plugin.PartyList[i] is not { } member ||
                    member.GameObject is not IPlayerCharacter p || member.EntityId != p.EntityId ||
                    !XaiverUcobDrkMitigation.HasKnownTarget(p.GameObjectId) ||
                    party.Any(prev => prev.GameObjectId == p.GameObjectId)) return [];
                party.Add(p);
            }
        return party;
    }

    private static List<XaiverRaidPartyPosition> PositionsAround(List<IPlayerCharacter> party, IPlayerCharacter center)
    {
        return party.Select(p =>
        {
            var delta = new System.Numerics.Vector2(p.Position.X-center.Position.X,p.Position.Z-center.Position.Z);
            return new XaiverRaidPartyPosition(p.GameObjectId,p.ClassJob.RowId,p.CurrentHp>0,delta.Length());
        }).ToList();
    }

    private static unsafe bool DrkAllyRange(IPlayerCharacter player, IPlayerCharacter target) =>
        target.IsTargetable && target.CurrentHp > 0 && player.Address != nint.Zero && target.Address != nint.Zero &&
        ActionManager.GetActionInRangeOrLoS(XaiverUcobDrkMitigation.Tbn,
            (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)player.Address,
            (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)target.Address) == 0;

    private static unsafe IPlayerCharacter? RecheckDrkAllyTarget(IPlayerCharacter player, XaiverRaidMitigationTicket ticket)
    {
        // Do not select an arbitrary friendly character or substitute the
        // current target. The previously verified native cast must still
        // point at the same other tank with legal geometry/range.
        if (ticket.Assignment.Recipient != XaiverRaidMitigationRecipient.CoTank ||
            ticket.Assignment.Action != XaiverUcobDrkMitigation.Tbn ||
            !XaiverUcobDrkMitigation.Scope(player.ClassJob.RowId, Plugin.ClientState.TerritoryType, player.Level) ||
            player.CurrentMp < 3000 || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.ObjectTable.SearchById(ticket.Boss) is not IBattleNpc caster ||
            !XaiverPveTarget.IsAttackable(caster) || !caster.IsCasting ||
            caster.CastActionType != (byte)ActionType.Action || caster.IsCastInterruptible ||
            caster.BaseId != ticket.BossOid || caster.CastActionId != ticket.Assignment.Cast ||
            caster.CastTargetObjectId != ticket.Recipient ||
            !float.IsFinite(caster.TotalCastTime) || !float.IsFinite(caster.CurrentCastTime) ||
            caster.TotalCastTime is < 3.85f or > 4.15f || caster.CurrentCastTime < 0 ||
            caster.TotalCastTime - caster.CurrentCastTime < .6f)
            return null;
        var party = ReadDrkParty();
        var target = party.SingleOrDefault(p => p.GameObjectId == ticket.Recipient);
        if (target is null) return null;
        var geometry = PositionsAround(party, target);
        if (!XaiverUcobDrkMitigation.CoTankVerified(player.GameObjectId, ticket.Recipient,
            Plugin.PartyList.IsAlliance, geometry) || !DrkAllyRange(player, target) ||
            (XaiverUcobDrkMitigation.IsGoldenShared(ticket.Assignment) &&
             !XaiverUcobDrkMitigation.SharedVerified(player.GameObjectId, ticket.Recipient, Plugin.PartyList.IsAlliance, geometry)))
            return null;
        // Recheck coverage on the ally at the final native dispatch boundary.
        float remaining = caster.TotalCastTime - caster.CurrentCastTime;
        if (XaiverTankDefensePolicy.Protected(target.StatusList.Where(s =>
            float.IsFinite(s.RemainingTime) && s.RemainingTime > remaining).Select(s => s.StatusId)))
            return null;
        return target;
    }

    private static bool CanApplyScopedReprisal(XaiverUcobSheltronTicket ticket, IBattleNpc? caster,
        IPlayerCharacter player, IBattleNpc? selected)
    {
        // Level-synced Reprisal is a 5-yalm self-centered AoE, not a targeted hit.
        // Refuse an already applied debuff and any other potentially hit enemy.
        if (ticket.Phase != 3 || ticket.Cast != 9941 || caster is null || selected?.GameObjectId != ticket.Boss ||
            !XaiverPveTarget.IsAttackable(caster)) return false;
        var distance = System.Numerics.Vector3.Distance(player.Position, caster.Position);
        if (!float.IsFinite(distance) || distance > 5f ||
            caster.StatusList.Any(s => s.StatusId == 1193 && s.RemainingTime > 0))
            return false;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc npc || npc.GameObjectId == ticket.Boss || !XaiverPveTarget.IsAttackable(npc))
                continue;
            var other = System.Numerics.Vector3.Distance(player.Position, npc.Position);
            if (!float.IsFinite(other) || !float.IsFinite(npc.HitboxRadius) || other <= 5f + npc.HitboxRadius)
                return false;
        }
        return true;
    }

    private static XaiverSheltronPermit CheckScopedSheltronNative(XaiverTimelinePlayback playback, XaiverTimelineCue cue,
        IBattleNpc? caster, IPlayerCharacter player, long now)
    {
        if (caster is null || !XaiverPveTarget.IsAttackable(caster) || !caster.IsCasting ||
            caster.CastActionType != (byte)ActionType.Action ||
            player.ClassJob.RowId != 19 || Plugin.ClientState.TerritoryType != XaiverUcobRaidPreview.Territory ||
            Plugin.Transitioning || Plugin.ViewingCutscene)
            return XaiverSheltronPermit.Reject;
        var length = caster.TotalCastTime;
        var elapsed = caster.CurrentCastTime;
        if (!float.IsFinite(length) || !float.IsFinite(elapsed) || length is < 3.85f or > 4.15f ||
            elapsed < 0 || elapsed >= length)
            return XaiverSheltronPermit.Reject;
        var start = now - (long)(elapsed * 1000);
        var sample = new XaiverUcobSheltronSample(caster.BaseId, caster.GameObjectId, caster.CastActionId,
            caster.CastTargetObjectId, start, start + (long)(length * 1000), AliveAndTargetable: true);
        byte oath = cue.ActionId == XaiverUcobSheltron.Action
            ? Plugin.JobGauges.Get<global::Dalamud.Game.ClientState.JobGauge.Types.PLDGauge>().OathGauge : (byte)0;
        return playback.CheckScopedSheltronSubmission(cue, sample, player.GameObjectId, now, oath, alreadyCovered: false);
    }

    private unsafe bool Submit(IPlayerCharacter player, IBattleNpc? enemy, XaiverOpenerAction step,
        bool fighting, long? countdown, XaiverRaidMitigationTicket? allyTicket = null,
        Func<bool>? finalProvokeGuard = null)
    {
        if(step.Kind!=XaiverOpenerActionKind.Item && step.Row==XaiverTimelineProvokeTarget.Action && finalProvokeGuard is null)
            return Block(XaiverTimelineJournalState.InvalidCondition,
                XaiverTimelineProvokeTarget.Explain(XaiverProvokePermit.MissingExplicitTarget));
        if (XaiverManualChannel.Active(player))
            return Block(XaiverTimelineJournalState.ClientBusy, "手動引導進行中，等待引導結束");
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || player.IsCasting ||
            Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent])
            return Block(XaiverTimelineJournalState.ClientBusy, "客戶端佇列、詠唱或區域狀態未就緒");
        if (!float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0)
            return Block(XaiverTimelineJournalState.AnimationLock, "等待動畫鎖結束");

        if (step.Kind == XaiverOpenerActionKind.Item)
        {
            if (fighting || countdown is null) return Block(XaiverTimelineJournalState.InvalidCondition, "物品只限有效倒數");
            if (ValidateItem(step) != XaiverOpenerIssue.None || !HasItem(step))
                return Block(XaiverTimelineJournalState.Unavailable, "物品不可用或背包沒有對應品質");
            var itemAction = step.Row + (step.HighQuality ? 1_000_000u : 0u);
            return SubmitNative(manager, ActionType.Item, itemAction, step, 0xE0000000, 65535);
        }

        var job = player.ClassJob.RowId;
        var actionIssue = ValidateAction(step, job);
        if (actionIssue != XaiverOpenerIssue.None || !AllowsActionForm(step.Row, job))
            return Block(XaiverTimelineJournalState.InvalidCondition, "職業、技能形態或開關不符");
        if (job == 32 && XaiverDrkSaltStability.IsPlacement(step.Row, manager->GetAdjustedActionId(step.Row)) &&
            !saltStability.Observe(player, enemy, Environment.TickCount64))
            return Block(XaiverTimelineJournalState.WaitingForTime, "腐穢大地：等待可攻擊目標持續穩定且進入實際範圍。");
        var parent = XaiverOpenerValidation.RequiredActionParent(job, step.Row);
        if (parent != 0 && !XaiverOpenerValidation.MatchesObservedForm(step.Row, parent,
                manager->GetAdjustedActionId(parent), HasOwnStatus(player, 3865), HasOwnStatus(player, 3866),
                HasOwnStatus(player, 851)))
            return Block(XaiverTimelineJournalState.InvalidCondition, "尚未確認所需的技能變招或狀態");

        var targetId = step.Self ? player.GameObjectId : enemy?.GameObjectId ?? 0;
        if (allyTicket is { } ally)
        {
            if (!fighting || !step.Self || step.Row != XaiverUcobDrkMitigation.Tbn ||
                RecheckDrkAllyTarget(player, ally) is not { } legalAlly)
                return Block(XaiverTimelineJournalState.InvalidCondition, "盟友黑夜：原生目標或隊伍位置已失效，未送出。");
            targetId = legalAlly.GameObjectId;
        }
        if (targetId == 0 || (!step.Self && (enemy is null || !enemy.IsTargetable || enemy.CurrentHp == 0 ||
                (fighting ? !XaiverPveTarget.IsAttackable(enemy) :
                    (enemy.StatusFlags & (StatusFlags.Hostile | StatusFlags.Friend | StatusFlags.PartyMember | StatusFlags.AllianceMember)) != StatusFlags.Hostile))))
            return Block(XaiverTimelineJournalState.MissingTarget, "沒有可用的預定目標");

        if (!fighting)
        {
            if (countdown is not { } left) return Block(XaiverTimelineJournalState.InvalidCondition, "沒有有效倒數");
            var castMs = ActionManager.GetAdjustedCastTime(ActionType.Action, step.Row);
            if (!step.Self && (step.Kind != XaiverOpenerActionKind.Gcd || castMs <= 0 || castMs < left || castMs > left + 500))
                return Block(XaiverTimelineJournalState.WaitingForTime, "讀條長度與倒數窗口尚未對齊");
            if (step.Self && step.Kind != XaiverOpenerActionKind.Ability)
                return Block(XaiverTimelineJournalState.InvalidCondition, "倒數自身動作必須為能力");
        }
        else if (step.BeforeFirstGcd)
        {
            // The optional zero slot is distinct from normal oGCD weaves.
            // Require actual combat, a known inactive native GCD, and all
            // ordinary target, status, cooldown, queue and animation gates.
            var gcd = manager->GetRecastGroupDetail(57);
            if (!Plugin.Condition[ConditionFlag.InCombat] || gcd == null || gcd->IsActive || step.Kind != XaiverOpenerActionKind.Ability || step.Slot != 0 ||
                sequence.ConfirmedWeaves != 0)
                return Block(XaiverTimelineJournalState.WeaveWindow, "0GCD 需要尚未開始的原生 GCD。");
        }
        else if (step.Kind == XaiverOpenerActionKind.Ability)
        {
            var gcd = manager->GetRecastGroupDetail(57); // Native global recast group, zero-based.
            if (gcd == null || !gcd->IsActive)
                return Block(XaiverTimelineJournalState.WeaveWindow, "尚未觀察到可插技的 GCD 窗口");
            var remaining = gcd->Total - gcd->Elapsed;
            if (player.ClassJob.RowId == 31 && step.Row is 36979 or 36980 && XaiverWeaveBudget.IsShortCycle(gcd->Total)
                ? !XaiverMachinistLivePolicy.CanWeaveOverheatDamage(sequence.ConfirmedWeaves, remaining, 0)
                : !XaiverWeaveBudget.CanWeave(sequence.ConfirmedWeaves, remaining, XaiverWeaveBudget.IsShortCycle(gcd->Total)))
                return Block(XaiverTimelineJournalState.WeaveWindow, "插技次數或剩餘 GCD 窗口不足");
        }

        using var aoe = XaiverOffensiveAoeGuard.Begin(player, enemy);
        if (!XaiverOffensiveAoeGuard.SubmissionAllowed(step.Row, targetId) ||
            !XaiverOffensiveAoeGuard.SubmissionAllowed(manager->GetAdjustedActionId(step.Row), targetId))
            return Block(XaiverTimelineJournalState.InvalidCondition, "群體攻擊需要命中至少 3 個已交戰目標");
        // A recharging second charge does not make the remaining charge unusable.
        // Keep the native readiness checks, bypassing only the shared recast flag
        // for this exact self-targeted countdown action when a charge is confirmed.
        var chargedCountdownReassemble = !fighting && job == 31 &&
            step is { Row: 2876, Self: true, Kind: XaiverOpenerActionKind.Ability } &&
            ActionManager.GetMaxCharges(step.Row, (uint)player.Level) > 1;
        if (chargedCountdownReassemble && manager->GetCurrentCharges(step.Row) == 0)
            return Block(XaiverTimelineJournalState.Unavailable, "整備沒有可用充能");
        return SubmitNative(manager, ActionType.Action, step.Row, step, targetId,
            checkRecast: !chargedCountdownReassemble, finalProvokeGuard:finalProvokeGuard);
    }

    private unsafe bool SubmitNative(ActionManager* manager, ActionType type, uint id,
        XaiverOpenerAction step, ulong target, uint extra = 0, bool checkRecast = true,
        Func<bool>? finalProvokeGuard = null)
    {
        var nativeStatus = manager->GetActionStatus(type, id, target, checkRecast);
        if (nativeStatus != 0)
            return Block(XaiverTimelineJournalState.Unavailable, manager->IsRecastTimerActive(type, id) ?
                "技能仍在冷卻" : $"遊戲回報尚未就緒（{nativeStatus}）");
        // Scripted opener and cue dispatch do not pass through the job adapter.
        if (type == ActionType.Action && Plugin.ObjectTable.LocalPlayer is { } player &&
            player.ClassJob.RowId == 31)
        {
            var battery = Plugin.JobGauges.Get<MCHGauge>().Battery;
            var timer = manager->Combo.Timer;
            var previous = manager->Combo.Action;
            if (XaiverMachinistActionRows.WouldOverflowBattery(battery, id, timer, previous) ||
                XaiverMachinistActionRows.WouldOverflowBattery(battery, manager->GetAdjustedActionId(id), timer, previous))
                return Block(XaiverTimelineJournalState.InvalidCondition, "這一步會使機工士電量溢出，未送出。");
        }
        if (Plugin.TrainingBlocksSubmission(step.Row, step.Label, target))
            return Block(XaiverTimelineJournalState.InvalidCondition, "練習模式不會送出");
        if(type==ActionType.Action && id==XaiverTimelineProvokeTarget.Action &&
           (finalProvokeGuard is null || !finalProvokeGuard()))
            return Block(XaiverTimelineJournalState.InvalidCondition,"挑釁指定王／原生本場證據已失效，未送出。");
        if (type == ActionType.Action && XaiverDrkSaltStability.IsPlacement(id, manager->GetAdjustedActionId(id)) &&
            !saltStability.Observe(Plugin.ObjectTable.LocalPlayer, Plugin.TargetManager.Target as IBattleNpc, Environment.TickCount64))
            return Block(XaiverTimelineJournalState.WaitingForTime, "腐穢大地：送出前目標位置或距離已失效。");
        if (!manager->UseAction(type, id, target, extra))
        {
            sequence.BackoffNativeReject(Environment.TickCount64);
            return Block(XaiverTimelineJournalState.Rejected, "遊戲未接受這次送出");
        }
        Plugin.Trace.Accepted(step.Row, step.Label, Environment.TickCount64, isItem: type == ActionType.Item);
        return true;
    }

    internal readonly record struct PreflightFinding(XaiverOpenerAction Step, XaiverOpenerIssue Issue)
    {
        internal string Describe()
        {
            var position = Step.At < 0 ? $"倒數剩 {-Step.At / 1000d:0.###} 秒" : Step.BeforeFirstGcd ? "0GCD 爆發" : $"第 {Step.Slot} 個 GCD";
            var field = Step.Kind == XaiverOpenerActionKind.Item ? "itemId" : "actionId";
            var how = Issue switch
            {
                XaiverOpenerIssue.UnknownSkill => "查無此技能，請核對技能 ID。",
                XaiverOpenerIssue.PvpSkill => "這是 PvP 技能，不能用於 PvE 自動起手。",
                XaiverOpenerIssue.WrongJob => "不是此職業可使用的技能形態。",
                XaiverOpenerIssue.WrongKind => Step.Kind == XaiverOpenerActionKind.Gcd
                    ? "不是武器技或法術，請確認是否應放在插技欄。" : "不是 oGCD 能力，請確認是否應放在主技能欄。",
                XaiverOpenerIssue.GroundTarget => "地面指定技能不支援自動起手。",
                XaiverOpenerIssue.WrongTarget => Step.Self ? "此技能不能套用到自身，請核對 self。"
                    : "此技能不能對敵使用；自身技能請設 self: true。",
                XaiverOpenerIssue.UnknownItem => "查無此物品，請填未加 HQ 偏移的原始道具 ID。",
                XaiverOpenerIssue.NotBurstMedicine => "不是支援的爆發藥。",
                XaiverOpenerIssue.SkillDisabled => "這個技能已停用，起手會跳過。",
                XaiverOpenerIssue.ItemMissing => "背包中沒有指定品質的爆發藥，起手會跳過。",
                XaiverOpenerIssue.ExplicitProvokeTargetRequired => "起手格式沒有獨立挑釁目標，不能自動挑釁；請改用手動提示或原編輯器有指定目標的行為。",
                _ => ""
            };
            return $"{position}｜{Step.Label}（{field} {Step.Row}）：{how}";
        }
    }

    internal static List<PreflightFinding> Preflight(XaiverTimelinePlan plan)
    {
        var findings = new List<PreflightFinding>();
        var local = Plugin.ObjectTable.LocalPlayer;
        var hasMatchingActor = Plugin.ClientState.IsLoggedIn && local?.ClassJob.RowId == plan.Job;
        foreach (var step in plan.OpenerActions)
        {
            var issue = step.Kind == XaiverOpenerActionKind.Item ? ValidateItem(step) :
                step.Row==XaiverTimelineProvokeTarget.Action ? XaiverOpenerIssue.ExplicitProvokeTargetRequired :
                ValidateAction(step, plan.Job);
            if (issue == XaiverOpenerIssue.None && hasMatchingActor)
            {
                if (step.Kind == XaiverOpenerActionKind.Item && !HasItem(step)) issue = XaiverOpenerIssue.ItemMissing;
                if (step.Kind != XaiverOpenerActionKind.Item && !AllowsActionForm(step.Row, plan.Job)) issue = XaiverOpenerIssue.SkillDisabled;
            }
            if (issue != XaiverOpenerIssue.None) findings.Add(new(step, issue));
        }
        return findings;
    }

    private static unsafe bool HasItem(XaiverOpenerAction step)
    {
        var inventory = InventoryManager.Instance();
        return inventory != null && inventory->GetInventoryItemCount(step.Row, step.HighQuality) > 0;
    }

    private static XaiverOpenerIssue ValidateItem(XaiverOpenerAction step)
    {
        // Fixed language classification; never inspect localized client UI or the user-written label.
        if (!Plugin.DataManager.GetExcelSheet<GameItem>(ClientLanguage.English).TryGetRow(step.Row, out var item))
            return XaiverOpenerValidation.CheckItem(false, false);
        return XaiverOpenerValidation.CheckItem(true,
            Regex.IsMatch(item.Name.ToString(), @"^Grade [0-9]{1,2} (?:Gemdraught|Tincture) of (?:Strength|Dexterity|Intelligence|Mind|Vitality)$",
                RegexOptions.CultureInvariant));
    }

    internal static bool CanBindLiveRaidAction(GameAction row, uint job) =>
        row.ActionCategory.RowId is 2 or 3 or 4 && !row.IsPvP && !row.TargetArea &&
        BelongsTo(row, job) && (row.CanTargetSelf || row.CanTargetHostile);

    private static XaiverOpenerIssue ValidateAction(XaiverOpenerAction step, uint job)
    {
        if (!Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(step.Row, out var row))
            return XaiverOpenerValidation.CheckAction(step, default);
        return XaiverOpenerValidation.CheckAction(step, new(true, row.IsPvP,
            BelongsTo(row, job), row.ActionCategory.RowId, row.TargetArea, row.CanTargetSelf, row.CanTargetHostile));
    }

    private static bool AllowsActionForm(uint row, uint job)
    {
        var parent = XaiverOpenerValidation.RequiredActionParent(job, row);
        // Explicit timeline rows retain their existing individual skill gates; automatic burst hold is not a timeline veto.
        return parent == 0 ? Plugin.AllowsSkill(row, automaticBurst: false) :
            Plugin.AllowsSkill(parent, row, automaticBurst: false);
    }

    private static bool HasOwnStatus(IPlayerCharacter player, uint id)
    {
        foreach (var status in player.StatusList)
            if (status.StatusId == id && status.SourceId == player.EntityId &&
                float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                return true;
        return false;
    }

    private static bool BelongsTo(GameAction action, uint job)
    {
        uint baseClass = job switch
        {
            19 => 1, 20 => 2, 21 => 3, 22 => 4, 23 => 5, 24 => 6, 25 => 7, 27 or 28 => 26, 30 => 29, _ => job
        };
        var roleField = action.IsRoleAction && action.ClassJobCategory.IsValid ?
            typeof(ClassJobCategory).GetProperty(XaiverRoleLab.Find(job).Code) : null;
        return (action.IsPlayerAction && (action.ClassJob.RowId == job || action.ClassJob.RowId == baseClass)) ||
            roleField?.GetValue(action.ClassJobCategory.Value) is true ||
            (job == 31 && action.ClassJobCategory.RowId == 96 &&
             action.RowId is 2876 or 7414 or 36978 or 36979 or 36980 or 36981 or 36982);
    }
}
