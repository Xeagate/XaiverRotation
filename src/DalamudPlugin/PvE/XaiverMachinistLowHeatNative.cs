using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverMachinistLowHeatNative
{
    internal const uint Row = XaiverMachinistLowHeatPolicy.Row;
    private const ulong Self = 0xE000_0000;

    internal static unsafe bool CanStart(ActionManager* manager, IReadOnlyDictionary<string,uint> skills,
        ulong playerId, ulong targetId, int level, bool area, int used, long now, long pendingUntil,
        Func<float,bool> hotShotReady)
    {
        if (manager == null || level is < 30 or >= 35 || area || now < pendingUntil ||
            Plugin.IsTraining || Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.WaitingForActionConfirmation(manager, now) ||
            !Plugin.AllowsSkill(Row, Row) ||
            !skills.TryGetValue("Hypercharge", out var hyper) || hyper != Row ||
            !skills.TryGetValue("Split Shot", out var clock) || clock != XaiverMachinistLowHeatPolicy.Split ||
            !Current(out var actor, out var enemy) || !Time(out var cycle, out var remaining))
            return false;

        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(Row, out var action) || !XaiverMachinistActionRows.Matches(Row,
            XaiverLocalActionRows.Key(action) ?? "", action.ClassJob.RowId, action.ClassJobCategory.RowId, action.IsPvP) ||
            action.ClassJob.RowId != 31 || action.ClassJobLevel != 30 || action.UnlockLink.RowId != XaiverMachinistLowHeatPolicy.Quest ||
            action.ActionCategory.RowId != 4 || action.AffectsPosition || action.IsRoleAction || !action.IsPlayerAction ||
            !action.CanTargetSelf || action.CanTargetHostile || action.Cast100ms != 0 || action.CastType != 1 ||
            action.PrimaryCostType != 61 || action.PrimaryCostValue != 50 || action.Recast100ms != 100 ||
            action.Range != 0 || action.EffectRange != 0 || action.CooldownGroup != 2 || action.AdditionalCooldownGroup != 0 ||
            UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(XaiverMachinistLowHeatPolicy.Quest))
            return false;
        if (!Gauge(actor, cycle, remaining) || !Next(actor, enemy, remaining) ||
            manager->GetAdjustedActionId(Row) != Row || manager->IsRecastTimerActive(ActionType.Action, Row) ||
            manager->GetActionStatus(ActionType.Action, Row, Self) != 0) return false;

        // A native status/recast read can race the next action or a manual cast.
        // Re-observe the next legal weaponskill, then the actual resource/target
        // and exact current Hypercharge identity, immediately before the caller submits.
        if (!Current(out actor, out enemy) || !Time(out cycle, out remaining) || !Next(actor, enemy, remaining) ||
            !Plugin.AllowsSkill(Row, Row) || Plugin.IsTraining || Plugin.TimelinePlayback.IsArmed ||
            Plugin.TimelineExecutor.Active || !Plugin.Condition[ConditionFlag.InCombat] ||
            manager->IsRecastTimerActive(ActionType.Action, Row) ||
            manager->GetActionStatus(ActionType.Action, Row, Self) != 0 ||
            !Current(out actor, out enemy) || !Time(out cycle, out remaining) ||
            !Next(actor, enemy, remaining) || !Gauge(actor, cycle, remaining) ||
            Plugin.IsTraining || Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active ||
            !Plugin.Condition[ConditionFlag.InCombat] || !Plugin.AllowsSkill(Row, Row) ||
            UIState.Instance() == null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(XaiverMachinistLowHeatPolicy.Quest) ||
            manager->IsRecastTimerActive(ActionType.Action, Row) || manager->GetAdjustedActionId(Row) != Row ||
            !Current(out actor, out enemy) || !Gauge(actor, cycle, remaining))
            return false;
        return true;

        bool Current(out IPlayerCharacter a, out IBattleNpc t)
        {
            a = null!; t = null!;
            if (Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
                player.GameObjectId != playerId || player.ClassJob.RowId != 31 || player.Level != level ||
                (player.StatusFlags & StatusFlags.IsCasting) != 0 ||
                Plugin.TargetManager.Target is not IBattleNpc target || target.GameObjectId != targetId ||
                targetId == 0 || (target.StatusFlags & StatusFlags.InCombat) == 0 || !XaiverPveTarget.CanDamage(target)) return false;
            var distance=Vector2.Distance(new(player.Position.X,player.Position.Z),new(target.Position.X,target.Position.Z)) -
                Math.Max(0,target.HitboxRadius);
            if (!float.IsFinite(distance) || distance > 25) return false;
            a=player;t=target;return true;
        }

        bool Time(out float actualCycle,out float left)
        {
            actualCycle=left=0;
            if (manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
                manager->GetAdjustedActionId(clock) != clock || !manager->IsRecastTimerActive(ActionType.Action,clock))
                return false;
            actualCycle=manager->GetRecastTime(ActionType.Action,clock);
            var elapsed=manager->GetRecastTimeElapsed(ActionType.Action,clock);
            left=actualCycle-elapsed;
            return float.IsFinite(elapsed) && elapsed >= 0;
        }

        bool Gauge(IPlayerCharacter player,float actualCycle,float left)
        {
            var g=Plugin.JobGauges.Get<MCHGauge>();
            bool Own(uint id)=>System.Linq.Enumerable.Any(player.StatusList,s=>s.SourceId==player.EntityId &&
                s.StatusId==id && (!float.IsFinite(s.RemainingTime) || s.RemainingTime>0));
            return XaiverMachinistLowHeatPolicy.Eligible(level,g.Heat,area,g.IsOverheated || Own(2688),
                Own(3864),Own(851),now<pendingUntil,actualCycle,left,used,manager->AnimationLock);
        }

        bool Next(IPlayerCharacter player,IBattleNpc target,float left)
        {
            // Only a real eligible, non-area weaponskill that can fit before
            // the buff expires. The existing GCD route remains the sole sender.
            if (skills.TryGetValue("Hot Shot",out var hot) && hot==XaiverMachinistLowHeatPolicy.Hot &&
                ExactWeaponskill(hot,target.GameObjectId) && hotShotReady(left)) return true;
            var next=XaiverMachinistLowHeatPolicy.NextCombo(level,manager->Combo.Timer,manager->Combo.Action,left);
            return next != 0 && ExactWeaponskill(next,target.GameObjectId);
        }

        bool ExactWeaponskill(uint candidate,ulong enemyId)
        {
            var (name, unlockLevel) = candidate switch
            {
                XaiverMachinistLowHeatPolicy.Split=>("Split Shot",1), XaiverMachinistLowHeatPolicy.Slug=>("Slug Shot",2),
                XaiverMachinistLowHeatPolicy.Clean=>("Clean Shot",26), XaiverMachinistLowHeatPolicy.Hot=>("Hot Shot",4), _=>("",0)
            };
            if (name.Length==0 || !skills.TryGetValue(name,out var verified) || verified!=candidate ||
                !sheet.TryGetRow(candidate,out var native) || !XaiverMachinistActionRows.Matches(candidate,
                    XaiverLocalActionRows.Key(native) ?? "",native.ClassJob.RowId,native.ClassJobCategory.RowId,native.IsPvP) ||
                native.ClassJob.RowId!=31 || native.ActionCategory.RowId!=3 || native.ClassJobLevel!=unlockLevel ||
                native.ClassJobLevel>level || native.UnlockLink.RowId!=0 || native.EffectRange!=0 ||
                native.AffectsPosition || !native.IsPlayerAction || native.IsRoleAction || !native.CanTargetHostile ||
                native.CanTargetSelf || native.Cast100ms!=0 || native.CastType!=1 || !Plugin.AllowsSkill(candidate,candidate) ||
                manager->GetAdjustedActionId(candidate)!=candidate || !XaiverOffensiveAoeGuard.SubmissionAllowed(candidate,enemyId))
                return false;
            var clockGroup=manager->GetRecastGroup((int)ActionType.Action,clock);
            var candidateGroup=manager->GetRecastGroup((int)ActionType.Action,candidate);
            if (clockGroup<0 || candidateGroup<0 || (candidate==XaiverMachinistLowHeatPolicy.Hot
                    ? native.CooldownGroup!=8 || native.AdditionalCooldownGroup!=58 || candidateGroup==clockGroup ||
                        manager->GetAdditionalRecastGroup(ActionType.Action,candidate)!=clockGroup
                    : native.CooldownGroup!=58 || native.AdditionalCooldownGroup!=0 || candidateGroup!=clockGroup)) return false;
            return manager->GetActionStatus(ActionType.Action,candidate,enemyId,false)==0;
        }
    }
}
