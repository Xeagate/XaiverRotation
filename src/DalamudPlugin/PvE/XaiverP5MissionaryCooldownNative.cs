using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Extra evidence only for a transient recast on the exact existing
/// P5 Dark Missionary ticket. Never submits, changes target or extends deadline.</summary>
internal static class XaiverP5MissionaryCooldownNative
{
    internal static unsafe bool Recheck(XaiverRaidMitigationTicket ticket,IPlayerCharacter actor,
        IBattleNpc caster,ActionManager* manager,GameAction row)
    {
        const uint aid=XaiverUcobDrkMitigation.DarkMissionary;
        if (!XaiverUcobDrkMitigation.IsP5Missionary(ticket.Assignment) ||
            !XaiverUcobDrkMitigation.Scope(actor.ClassJob.RowId,Plugin.ClientState.TerritoryType,actor.Level) ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.Condition[ConditionFlag.Unconscious] ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.DutyState.ContentFinderCondition.RowId!=280 ||
            actor.IsDead || actor.IsCasting || actor.CurrentHp==0 || actor.CurrentHp>actor.MaxHp ||
            actor.EntityId==0 || Plugin.ObjectTable.LocalPlayer?.GameObjectId!=actor.GameObjectId ||
            manager==null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager,Environment.TickCount64) ||
            row.RowId!=aid || row.ClassJobLevel!=66 || row.ClassJobCategory.RowId!=98 || row.ActionCategory.RowId!=4 ||
            row.Cast100ms!=0 || row.Recast100ms!=900 || row.Range!=0 || row.EffectRange!=30 || row.CastType!=2 ||
            row.IsPvP || !row.IsPlayerAction || row.IsRoleAction || !row.CanTargetSelf || row.CanTargetHostile || row.TargetArea ||
            !Plugin.AllowsSkill(aid,aid) || manager->GetAdjustedActionId(aid)!=aid ||
            caster.GameObjectId!=ticket.Boss || caster.BaseId!=ticket.BossOid || caster.BaseId!=XaiverUcobRaidPreview.Bahamut ||
            !XaiverPveTarget.IsAttackable(caster) || caster.IsDead || (caster.StatusFlags&StatusFlags.InCombat)==0 ||
            !caster.IsCasting || caster.IsCastInterruptible || caster.CastActionType!=(byte)ActionType.Action ||
            caster.CastActionId!=ticket.Assignment.Cast || !XaiverUcobDrkMitigation.HasKnownTarget(ticket.Recipient) ||
            caster.CastTargetObjectId!=ticket.Recipient || !XaiverTankDefensePolicy.CastImminent(caster.CurrentCastTime,caster.TotalCastTime,5) ||
            Math.Abs(caster.TotalCastTime-6f)>.15f || Plugin.PartyList.IsAlliance || Plugin.PartyList.Length!=8)
            return false;
        var unlock=row.UnlockLink.RowId;
        if(unlock!=0 && (UIState.Instance()==null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock)))return false;
        var ids=new HashSet<ulong>();var entities=new HashSet<uint>();
        for(int i=0;i<8;i++)
        {
            if(Plugin.PartyList[i] is not { } member || member.GameObject is not IPlayerCharacter p ||
                !XaiverUcobDrkMitigation.HasKnownTarget(p.GameObjectId) || p.EntityId==0 || member.EntityId!=p.EntityId ||
                p.ClassJob.RowId==0 || p.IsDead || p.CurrentHp==0 || p.CurrentHp>p.MaxHp ||
                (p.StatusFlags&StatusFlags.Hostile)!=0 || !ids.Add(p.GameObjectId) || !entities.Add(p.EntityId))return false;
            var distance=Vector3.Distance(p.Position,actor.Position);
            if(!float.IsFinite(distance)||distance>30)return false;
        }
        return ids.Contains(actor.GameObjectId)&&ids.Contains(ticket.Recipient);
    }

    internal static unsafe bool MayWait(XaiverRaidMitigationTicket ticket,IPlayerCharacter actor,
        IBattleNpc caster,ActionManager* manager,GameAction row,float remaining)
    {
        if(!Recheck(ticket,actor,caster,manager,row))return false;
        const uint aid=XaiverUcobDrkMitigation.DarkMissionary;
        // Read readiness excluding only recast; never use this option to send.
        // Native status with recast included is still required by existing Submit.
        return manager->GetActionStatus(ActionType.Action,aid,actor.GameObjectId,false)==0 &&
            XaiverUcobDrkMitigation.MayWaitP5MissionaryCooldown(ticket.Assignment,
                manager->IsRecastTimerActive(ActionType.Action,aid),manager->GetRecastTime(ActionType.Action,aid),
                manager->GetRecastTimeElapsed(ActionType.Action,aid),remaining);
    }
}
