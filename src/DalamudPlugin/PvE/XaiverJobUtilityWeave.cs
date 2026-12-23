using System.Linq;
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
    internal readonly record struct Candidate(uint Row, string Name, ulong Target);
    private const ulong Self = 0xE000_0000;

    internal static unsafe Candidate? FindInterrupt(ActionManager* manager, IPlayerCharacter actor, IBattleNpc enemy)
    {
        var job = actor.ClassJob.RowId;
        if (actor.IsCasting || Plugin.ClientState.IsPvP || enemy.GameObjectId == 0 || enemy.CastActionId == 0 ||
            (Plugin.CombatOptionsFor(job) & XaiverJobCombatOption.AllowInterrupt) == 0 ||
            !XaiverJobCombatOptions.CanInterrupt(enemy.IsCasting, enemy.IsCastInterruptible) ||
            !XaiverJobCombatOptions.HasInterruptSubmissionWindow(enemy.CurrentCastTime, enemy.TotalCastTime) ||
            !XaiverPveTarget.IsAttackable(enemy))
            return null;

        var action = XaiverJobCombatOptions.InterruptFor(job);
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
                return null;
        }
        return Ready(manager, action, actor.Level, enemy.GameObjectId);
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
            !row.IsRoleAction || row.IsPvP || manager->GetAdjustedActionId(action.Row) != action.Row ||
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, action.Row, target), action.Row) != 0)
            return null;

        return new Candidate(action.Row, action.Key, target);
    }
}
