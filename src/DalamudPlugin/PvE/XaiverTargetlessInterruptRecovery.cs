using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>One legal hard interrupt if no offensive target can be resolved.
/// The caller already excludes active timeline ownership and manual channels;
/// this does not select targets, enter combat, or start a job executor.</summary>
internal sealed class XaiverTargetlessInterruptRecovery
{
    private long nextAttempt;
    private ulong lastActor;
    private uint lastJob;

    internal unsafe bool TryUse(IPlayerCharacter actor, long now)
    {
        var job = actor.ClassJob.RowId;
        if (actor.GameObjectId != lastActor || lastJob != job)
        {
            lastActor = actor.GameObjectId;
            lastJob = job;
            nextAttempt = 0;
        }
        var role = XaiverJobCombatOptions.InterruptFor(job);
        if (now < nextAttempt || actor.GameObjectId == 0 || actor.CurrentHp == 0 ||
            actor.IsCasting || Plugin.ClientState.IsPvP || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.TimelineExecutor.Active ||
            role.Row is not (7538 or 7551) || actor.Level < role.MinimumLevel ||
            (Plugin.CombatOptionsFor(job) & XaiverJobCombatOption.AllowInterrupt) == 0)
            return false;

        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0)
            return false;
        // If an offensive GCD is available, the caller's adapter retains priority.
        // While targetless, a hard interrupt may use a native ready window; keep all
        // target/role/readiness/status/BMR/queued-action checks at the actual send.
        if (XaiverJobUtilityWeave.FindInterrupt(manager, actor, null) is not { } candidate ||
            Plugin.ObjectTable.SearchById(candidate.Target) is not IBattleNpc enemy ||
            !XaiverTargetSelector.CanContinueAuto(actor, enemy) ||
            !XaiverNativeHostileRange.Allows(candidate.Row, candidate.Target) ||
            candidate.CastAction != enemy.CastActionId ||
            !XaiverJobUtilityWeave.CanInterrupt(enemy, role) ||
            !Plugin.AllowsSkill(candidate.Row) ||
            manager->GetAdjustedActionId(candidate.Row) != candidate.Row ||
            manager->GetActionStatus(ActionType.Action, candidate.Row, candidate.Target) != 0 ||
            Plugin.TrainingBlocksSubmission(candidate.Row, candidate.Name, candidate.Target) ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            candidate.CastAction != enemy.CastActionId || !XaiverJobUtilityWeave.CanInterrupt(enemy, role))
            return false;

        nextAttempt = now + 100;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, candidate.Row, candidate.Target),
                candidate.Row))
            return false;
        nextAttempt = now + 500;
        Plugin.Trace.Accepted(candidate.Row, candidate.Name, now);
        return true;
    }
}
