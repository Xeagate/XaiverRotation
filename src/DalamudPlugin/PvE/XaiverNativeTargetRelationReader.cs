using System;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Ephemeral native identity comparisons only. Return coarse relationships;
/// never persist or expose the raw identity fields or influence targeting.</summary>
internal static class XaiverNativeTargetRelationReader
{
    internal static XaiverTargetRelationSnapshot Read(IPlayerCharacter actor,IGameObject? visible,bool? autoEligible)
    {
        if(visible is IBattleNpc enemy)
        {
            XaiverObservedTargetRelation Relation(ulong observed)
            {
                if(XaiverTargetRanking.IsNoTarget(observed))return XaiverObservedTargetRelation.Absent;
                if(observed==enemy.GameObjectId)return XaiverObservedTargetRelation.EnemySelf;
                if(observed==actor.GameObjectId)return XaiverObservedTargetRelation.LocalPlayer;
                for(int i=0;i<Math.Min(Plugin.PartyList.Length,8);i++)
                    if(Plugin.PartyList[i]?.GameObject is IPlayerCharacter member && observed==member.GameObjectId)
                        return member.CurrentHp>0?XaiverObservedTargetRelation.PartyLiving:XaiverObservedTargetRelation.PartyUnavailable;
                return XaiverObservedTargetRelation.Other;
            }

            // Current hard target and cast target are independent native
            // fields. Never infer one from the other, including self-casts.
            var casting = enemy.IsCasting;
            var nativeCast = casting && enemy.CastActionType==(byte)ActionType.Action &&
                float.IsFinite(enemy.CurrentCastTime) && float.IsFinite(enemy.TotalCastTime) &&
                enemy.CurrentCastTime>=0 && enemy.CurrentCastTime<enemy.TotalCastTime &&
                enemy.TotalCastTime is >0 and <=60;
            var castState = !casting ? XaiverObservedCastRelation.NoActiveCast :
                nativeCast ? XaiverObservedCastRelation.ActiveActionCast : XaiverObservedCastRelation.InvalidOrUnknown;
            return new(XaiverVisibleSelectionKind.BattleNpc,enemy.IsTargetable,enemy.CurrentHp>0,
                (enemy.StatusFlags&StatusFlags.InCombat)!=0,autoEligible,Relation(enemy.TargetObjectId),
                castState,nativeCast?Relation(enemy.CastTargetObjectId):XaiverObservedTargetRelation.Unobserved);
        }
        return new(visible is null?XaiverVisibleSelectionKind.None:XaiverVisibleSelectionKind.Other,
            null,null,null,autoEligible,XaiverObservedTargetRelation.Unobserved,
            XaiverObservedCastRelation.Unobserved,XaiverObservedTargetRelation.Unobserved);
    }
}
