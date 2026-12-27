using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverDragoonLowLifeSurgeNative
{
    private const uint Life=XaiverDragoonLowLifeSurgePolicy.LifeSurge;
    private const uint Vorpal=XaiverDragoonLowLifeSurgePolicy.Vorpal;
    private const uint Starter=XaiverDragoonLowLifeSurgePolicy.TrueThrust;
    private const ulong Self=0xE000_0000;

    internal static unsafe bool CanUse(ActionManager* manager,IReadOnlyDictionary<string,uint> rows,
        ulong playerId,ulong enemyId,int level,uint selected,uint referenceId,bool area,int used,long now)
    {
        if (manager==null || level is <6 or >=26 || selected!=Vorpal || referenceId!=Starter || area ||
            !Enabled() || Plugin.WaitingForActionConfirmation(manager,now) ||
            !rows.TryGetValue("Life Surge",out var life) || life!=Life ||
            !rows.TryGetValue("Vorpal Thrust",out var vorpal) || vorpal!=Vorpal ||
            !rows.TryGetValue("True Thrust",out var starter) || starter!=Starter || !Current(out var actor))
            return false;

        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(Life,out var ability) || !Exact(ability,"Life Surge",6,4,true,15,71,0,400,1) ||
            !sheet.TryGetRow(Vorpal,out var finisher) || !Exact(finisher,"Vorpal Thrust",4,3,false,58,0,Starter,25,0) ||
            !sheet.TryGetRow(Starter,out var root) || !Exact(root,"True Thrust",1,3,false,58,0,0,25,0))
            return false;

        if (!Window(actor) || !Native() || !Current(out actor) || !Window(actor) ||
            !Enabled() || !Native() || !Current(out actor) || !Window(actor) || !Enabled())
            return false;
        return manager->GetAdjustedActionId(Life)==Life && manager->GetAdjustedActionId(Vorpal)==Vorpal &&
            Current(out actor) && Window(actor) && Enabled();

        bool Enabled()=>!Plugin.IsTraining && !Plugin.TimelineExecutor.Active && !Plugin.TimelinePlayback.IsArmed &&
            Plugin.Condition[ConditionFlag.InCombat] && Plugin.AllowsSkill(Life,Life) && Plugin.AllowsSkill(Vorpal,Vorpal);

        bool Current(out IPlayerCharacter a)
        {
            a=null!;
            if (Plugin.ObjectTable.LocalPlayer is not {CurrentHp:>0} player || player.GameObjectId!=playerId ||
                player.ClassJob.RowId!=22 || player.Level!=level || (player.StatusFlags&StatusFlags.IsCasting)!=0 ||
                Plugin.TargetManager.Target is not IBattleNpc target || target.GameObjectId!=enemyId || enemyId==0 ||
                (target.StatusFlags&StatusFlags.InCombat)==0 || !XaiverPveTarget.CanDamage(target)) return false;
            var distance=Vector2.Distance(new(player.Position.X,player.Position.Z),new(target.Position.X,target.Position.Z))-
                Math.Max(0,target.HitboxRadius);
            if (!float.IsFinite(distance) || distance>3) return false;
            a=player;return true;
        }

        bool Window(IPlayerCharacter player)
        {
            if (manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0 ||
                manager->GetAdjustedActionId(Starter)!=Starter ||
                !manager->IsRecastTimerActive(ActionType.Action,Starter)) return false;
            var cycle=manager->GetRecastTime(ActionType.Action,Starter);
            var elapsed=manager->GetRecastTimeElapsed(ActionType.Action,Starter);
            if (!float.IsFinite(elapsed) || elapsed<0) return false;
            var buff=player.StatusList.Any(s=>s.SourceId==player.EntityId && s.StatusId==XaiverDragoonPolicy.LifeSurge &&
                (!float.IsFinite(s.RemainingTime)||s.RemainingTime>0));
            return XaiverDragoonLowLifeSurgePolicy.IsEligible(22,level,selected,manager->Combo.Action,
                manager->Combo.Timer,cycle,cycle-elapsed,used,manager->AnimationLock,area,buff,
                ActionManager.GetMaxCharges(Life,(uint)level),manager->GetCurrentCharges(Life));
        }

        bool Native()
        {
            var clockGroup=manager->GetRecastGroup((int)ActionType.Action,Starter);
            var lifeGroup=manager->GetRecastGroup((int)ActionType.Action,Life);
            return clockGroup>=0 && lifeGroup>=0 && lifeGroup!=clockGroup &&
                manager->GetRecastGroup((int)ActionType.Action,Vorpal)==clockGroup &&
                manager->GetAdjustedActionId(Life)==Life && manager->GetAdjustedActionId(Vorpal)==Vorpal &&
                !manager->IsRecastTimerActive(ActionType.Action,Life) &&
                XaiverNativeHostileRange.Allows(Vorpal,enemyId) &&
                manager->GetActionStatus(ActionType.Action,Vorpal,enemyId,false)==0 &&
                manager->GetActionStatus(ActionType.Action,Life,Self)==0;
        }

        static bool Exact(GameAction a,string name,int unlock,uint category,bool self,int group,int extra,uint predecessor,int recast,int charge)=>
            a.ClassJob.RowId==4 && a.ClassJobCategory.RowId==47 && XaiverLocalActionRows.Key(a)==name &&
            a.ClassJobLevel==unlock && a.UnlockLink.RowId==0 && a.ActionCategory.RowId==category &&
            !a.IsPvP && !a.IsRoleAction && a.IsPlayerAction && !a.AffectsPosition && a.CanTargetSelf==self &&
            a.CanTargetHostile!=self && a.Range==(self?0:-1) && a.Cast100ms==0 && a.CastType==1 && a.EffectRange==0 &&
            a.CooldownGroup==group && a.AdditionalCooldownGroup==extra && a.ActionCombo.RowId==predecessor &&
            a.Recast100ms==recast && a.MaxCharges==charge && a.PrimaryCostValue==0;
    }
}
