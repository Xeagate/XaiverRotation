using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Lumina.Excel.Sheets;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Only selects a candidate. The active adapter owns its native submission and weave accounting.</summary>
internal static class XaiverJobUtilityWeave
{
    internal readonly record struct Candidate(uint Row, string Name, ulong Target, uint CastAction = 0);
    private const ulong Self = 0xE000_0000;

    // The interrupt target is an independent casting enemy, not necessarily the
    // current damage target. All non-selected candidates must belong to the already
    // observed engagement; never write the player's visible target.
    internal static unsafe Candidate? FindInterrupt(ActionManager* manager, IPlayerCharacter actor, IBattleNpc? preferred)
    {
        var job = actor.ClassJob.RowId;
        if (manager == null || actor.IsCasting || Plugin.ClientState.IsPvP ||
            !Plugin.Condition[ConditionFlag.InCombat] ||
            (Plugin.CombatOptionsFor(job) & XaiverJobCombatOption.AllowInterrupt) == 0)
            return null;
        var action = XaiverJobCombatOptions.InterruptFor(job);
        if (action.Row == 0 || actor.Level < action.MinimumLevel) return null;

        Candidate? best = null;
        var bestRemaining = float.PositiveInfinity;
        Consider(preferred);
        // Teaching remains a preview of its explicitly selected encounter.
        if (!Plugin.IsTraining)
            foreach (var obj in Plugin.ObjectTable)
                if (obj is IBattleNpc enemy && enemy.GameObjectId != preferred?.GameObjectId &&
                    XaiverTargetSelector.CanContinueAuto(actor, enemy))
                    Consider(enemy);
        return best;

        void Consider(IBattleNpc? enemy)
        {
            if (enemy is null || !CanInterrupt(enemy, action)) return;
            var remaining = enemy.TotalCastTime - enemy.CurrentCastTime;
            if (remaining > bestRemaining ||
                (remaining == bestRemaining && best is not null &&
                 (best.Value.Target == preferred?.GameObjectId || enemy.GameObjectId >= best.Value.Target)))
                return;
            if (!XaiverNativeHostileRange.Allows(action.Row, enemy.GameObjectId) ||
                Ready(manager, action, actor.Level, enemy.GameObjectId) is not { } candidate)
                return;
            // The native readiness check can consume time; reject a disappeared cast.
            if (!CanInterrupt(enemy, action)) return;
            best = candidate with { CastAction = enemy.CastActionId };
            bestRemaining = remaining;
        }
    }

    // Reuse the same cast/susceptibility predicate immediately before targetless
    // recovery sends a hard interrupt, so a changed or ended cast cannot be queued.
    internal static bool CanInterrupt(IBattleNpc enemy, XaiverJobUtilityAction action)
    {
        if (enemy.GameObjectId == 0 || enemy.CastActionId == 0 ||
            !XaiverJobCombatOptions.CanInterrupt(enemy.IsCasting, enemy.IsCastInterruptible) ||
            !XaiverJobCombatOptions.HasInterruptSubmissionWindow(enemy.CurrentCastTime, enemy.TotalCastTime) ||
            !XaiverPveTarget.IsAttackable(enemy))
            return false;
        if (action.Row == XaiverJobCombatOptions.LegSweepRow)
        {
            // Leg Sweep is a stun, not a hard interrupt. Refuse known bosses and recent
            // stun/immune states; do not infer susceptibility from the red cast alone.
            var knownNonBoss = enemy.BaseId != 0 &&
                Plugin.DataManager.GetExcelSheet<BNpcBase>().TryGetRow(enemy.BaseId, out var npc) &&
                npc.Rank is not (2 or 6);
            var protectedFromStun = enemy.StatusList.Any(status => status.StatusId is 2 or 39 or 1349 &&
                float.IsFinite(status.RemainingTime) && status.RemainingTime != 0);
            if (!XaiverJobCombatOptions.MaySweepCast(enemy.IsCasting, enemy.IsCastInterruptible, knownNonBoss,
                    protectedFromStun, enemy.TotalCastTime - enemy.CurrentCastTime))
                return false;
        }
        return true;
    }

    internal static unsafe Candidate? Find(ActionManager* manager, IPlayerCharacter actor, IBattleNpc enemy,
        bool considerInterrupt = true)
    {
        if (actor.IsCasting || Plugin.ClientState.IsPvP) return null;
        var job = actor.ClassJob.RowId;
        var options = Plugin.CombatOptionsFor(job);
        if (considerInterrupt && FindInterrupt(manager, actor, enemy) is { } interrupt)
            return interrupt;

        if ((options & XaiverJobCombatOption.AllowSelfProtection) != 0 &&
            XaiverJobCombatOptions.NeedsSelfProtection(actor.CurrentHp, actor.MaxHp))
            return Ready(manager, XaiverJobCombatOptions.ProtectionFor(job), actor.Level, Self);

        return null;
    }

    private static unsafe Candidate? Ready(ActionManager* manager, XaiverJobUtilityAction action, uint level, ulong target)
    {
        if (action.Row == 0 || level < action.MinimumLevel || !Plugin.AllowsSkill(action.Row) ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(action.Row, out var row) ||
            !row.IsRoleAction || row.IsPvP || (target != Self && (!row.CanTargetHostile || row.CanTargetSelf || row.TargetArea)) ||
            manager->GetAdjustedActionId(action.Row) != action.Row ||
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action.Row, target), action.Row) != 0)
            return null;

        return new Candidate(action.Row, action.Key, target);
    }
}
