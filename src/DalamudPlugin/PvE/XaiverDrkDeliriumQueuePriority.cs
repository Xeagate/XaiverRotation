using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Protect native-ready DRK free morphs from the ordinary GCD early lane.
/// Never submits, relaxes a queue check, changes target, or grants a disabled row.</summary>
internal static class XaiverDrkDeliriumQueuePriority
{
    internal static unsafe bool ShouldWait(ActionManager* manager,IPlayerCharacter actor,IBattleNpc? target,
        bool near,bool area,uint reference,Func<string,uint> known)
    {
        if (manager==null || actor.ClassJob.RowId!=32 || actor.Level<96 || !near || target is null ||
            actor.CurrentHp==0 || actor.Address==0 || actor.IsCasting || manager->ActionQueued ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0 ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn ||
            Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active ||
            !XaiverPveTarget.CanDamage(target) || reference==0 ||
            !manager->IsRecastTimerActive(ActionType.Action,reference) ||
            !XaiverGcdQueueTiming.InWindow(manager->GetRecastTime(ActionType.Action,reference),
                manager->GetRecastTimeElapsed(ActionType.Action,reference),Plugin.GcdQueueAheadSeconds)) return false;
        // This is just a bounded defer of an early ordinary GCD. Confirm the
        // current exact native morph and its readiness without the shared recast;
        // the actual sender still waits for and checks the real ready GCD.
        return (area && Candidate(7391,0xE0000000,true)) || Candidate(7392,target.GameObjectId,false);

        bool Candidate(uint parent,ulong on,bool self)
        {
            var row=manager->GetAdjustedActionId(parent);
            var name=XaiverDarkKnightPolicy.EnhancedFreeSpenderName(parent,row);
            if (name is null || known(self?"Quietus":"Bloodspiller")!=parent || known(name)!=row ||
                !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row,out var data) ||
                data.RowId!=row || data.ClassJob.RowId!=0 || data.ClassJobCategory.RowId!=98 ||
                data.ClassJobLevel>actor.Level || data.ClassJobLevel!=96 || data.ActionCategory.RowId!=3 ||
                // Exact source-pinned transformed rows are non-hotbar, ClassJob=0
                // and IsPlayerAction=false; do not generalize this to other rows.
                data.IsPvP || data.IsPlayerAction || data.IsRoleAction || data.AffectsPosition ||
                data.TargetArea || data.Cast100ms!=0 || data.CanTargetParty || data.CanTargetAlliance || data.CanTargetAlly ||
                data.CastType!=(self?2:1) || data.EffectRange!=(self?5:0) || data.Range!=(self?0:-1) ||
                XaiverLocalActionRows.Key(data)!=name ||
                !Plugin.AllowsSkill(parent,row) ||
                (self ? !data.CanTargetSelf || data.CanTargetHostile :
                    !data.CanTargetHostile || !XaiverNativeHostileRange.Allows(row,on))) return false;
            var shared=manager->GetRecastGroup((int)ActionType.Action,reference);
            var primary=manager->GetRecastGroup((int)ActionType.Action,row);
            var additional=manager->GetAdditionalRecastGroup(ActionType.Action,row);
            if (shared<0 || primary!=shared && additional!=shared) return false;
            var separate=primary==shared?additional:primary;
            if (separate>=0 && separate!=shared)
            {
                var cooldown=manager->GetRecastGroupDetail(separate);
                if (cooldown==null || cooldown->IsActive) return false;
            }
            return manager->GetActionStatus(ActionType.Action,row,on,false)==0;
        }
    }
}
