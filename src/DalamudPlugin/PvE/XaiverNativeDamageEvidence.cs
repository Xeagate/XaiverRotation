using System;
using System.Numerics;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;
using Reason=XaiverRotation.Engine.XaiverMitigationJournal.Diagnostic;

namespace Xaiver.Dalamud;

/// <summary>Read-only source/shape matcher. No job policy, action sender, BMR,
/// timeline or target selection. Callers retain their existing decisions.</summary>
internal static class XaiverNativeDamageEvidence
{
    internal static bool MatchShape(XaiverNativeDamageEventSpec spec,uint territory,IBattleNpc enemy,GameAction row)=>
        spec.Matches(territory,enemy.BaseId,enemy.CastActionId,enemy.TotalCastTime,row.RowId,
            row.IsPvP,row.IsPlayerAction,row.TargetArea,row.ActionCategory.RowId,row.Cast100ms,row.CastType,
            row.Range,row.EffectRange,row.AttackType.RowId,row.CanTargetSelf,row.CanTargetHostile);

    internal static bool UniqueLivingBoss(uint boss)
    {
        int count=0;
        foreach(var obj in Plugin.ObjectTable)
            if(obj is IBattleNpc n && n.BaseId==boss && !n.IsDead && n.CurrentHp>0)
                count++;
        return count==1;
    }

    // A previously cleared boss may remain in the object table. Only an
    // active observed registered OID/AID pair can be a competing cast.
    // Even a competing pair with unproven metadata/recipient is ambiguous.
    // The existing single-boss consumers keep their old predicate.
    internal static bool UniqueRegisteredCast(XaiverNativeDamageEventSpec spec,IBattleNpc enemy)
    {
        if(!XaiverNativeDamageEventSpec.HasMultipleBosses(spec.Territory))return true;
        int count=0;
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj is not IBattleNpc n || n.IsDead || n.CurrentHp==0 || !n.IsCasting ||
                (n.StatusFlags&StatusFlags.InCombat)==0 ||
                XaiverNativeDamageEventSpec.Find(spec.Territory,n.CastActionId) is not { } known ||
                known.BossOid!=n.BaseId)continue;
            // Do not infer which of two registered active casts is reliable.
            // The selected member still crosses exact row/timing/identity.
            if(++count!=1 || n.GameObjectId!=enemy.GameObjectId ||
                n.BaseId!=spec.BossOid || n.CastActionId!=spec.Aid)return false;
        }
        return count==1;
    }

    // New ordinary tuples alone use this additional exact party/snapshot gate.
    // No generic classification, no change to the existing Stigma consumer rules.
    internal static bool ExactOrdinaryEvent(XaiverNativeDamageEventSpec spec,IPlayerCharacter actor,IBattleNpc enemy,GameAction row)
    {
        if (spec.ContentFinder==0 || Plugin.DutyState.ContentFinderCondition.RowId!=spec.ContentFinder ||
            Plugin.ClientState.TerritoryType!=spec.Territory ||
            actor.GameObjectId==0 || actor.EntityId==0 || actor.IsDead || actor.CurrentHp==0 || actor.Level==0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId!=actor.GameObjectId ||
            local.EntityId!=actor.EntityId || local.ClassJob.RowId!=actor.ClassJob.RowId ||
            enemy.IsDead || enemy.CurrentHp==0 || enemy.GameObjectId==0 || enemy.GameObjectId==0xE0000000 ||
            !XaiverPveTarget.IsAttackable(enemy) || (enemy.StatusFlags&StatusFlags.InCombat)==0 ||
            !enemy.IsCasting || enemy.IsCastInterruptible || enemy.CastActionType!=(byte)ActionType.Action ||
            !XaiverTankDefensePolicy.CastImminent(enemy.CurrentCastTime,enemy.TotalCastTime,5) ||
            !UniqueLivingBoss(spec.BossOid) || !UniqueRegisteredCast(spec,enemy) || !MatchShape(spec,spec.Territory,enemy,row) ||
            Plugin.PartyList.IsAlliance || Plugin.PartyList.Length!=spec.PartySize) return false;
        int observed=0,identities=0;
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj.GameObjectId==enemy.GameObjectId) identities++;
            if(obj is IBattleNpc n && n.GameObjectId==enemy.GameObjectId &&
                n.BaseId==enemy.BaseId && !n.IsDead && n.CurrentHp>0 && n.CastActionId==enemy.CastActionId &&
                n.CastTargetObjectId==enemy.CastTargetObjectId && n.TotalCastTime==enemy.TotalCastTime &&
                n.CurrentCastTime==enemy.CurrentCastTime && n.IsCasting && !n.IsCastInterruptible &&
                n.CastActionType==(byte)ActionType.Action && XaiverPveTarget.IsAttackable(n) &&
                (n.StatusFlags&StatusFlags.InCombat)!=0) observed++;
        }
        if(observed!=1||identities!=1)return false;
        var ids=new HashSet<ulong>();var entities=new HashSet<uint>();
        IPlayerCharacter? tank=null;int tanks=0;
        for(int i=0;i<spec.PartySize;i++)
        {
            if(Plugin.PartyList[i] is not { } member ||
                member.GameObject is not IPlayerCharacter {IsDead:false,CurrentHp:>0,GameObjectId:not 0,EntityId:not 0} ally ||
                ally.GameObjectId==0xE0000000 || ally.EntityId!=member.EntityId || ally.ClassJob.RowId==0 ||
                ally.CurrentHp>ally.MaxHp || (ally.StatusFlags&StatusFlags.Hostile)!=0 ||
                !ids.Add(ally.GameObjectId)||!entities.Add(ally.EntityId)) return false;
            if(XaiverTankDefensePolicy.Supported(ally.ClassJob.RowId)){tank=ally;tanks++;}
            if(spec.Kind==XaiverNativeDamageKind.Raidwide)
            {
                var d=Vector3.DistanceSquared(ally.Position,enemy.Position);
                if(!float.IsFinite(d)||d>spec.Radius*spec.Radius)return false;
            }
        }
        if(!ids.Contains(actor.GameObjectId)||tanks!=1)return false;
        return spec.Kind==XaiverNativeDamageKind.Raidwide
            ? spec.MatchesRecipient(enemy.CastTargetObjectId,enemy.GameObjectId,0)
            : tank!=null && spec.MatchesRecipient(enemy.CastTargetObjectId,enemy.GameObjectId,tank.GameObjectId) &&
                WithinHitbox(tank,enemy,spec.Range);
    }

    internal static bool RaidwideCandidate(IPlayerCharacter actor,IBattleNpc enemy,GameAction row)
    {
        if(XaiverNativeDamageEventSpec.IsExactRange100Raidwide(enemy.CastActionId))
            return XaiverNativeDamageEventSpec.Find(Plugin.ClientState.TerritoryType,enemy.CastActionId) is {Kind:XaiverNativeDamageKind.Raidwide} spec &&
                XaiverDefensiveActionIds.IsRaidwideCandidate(spec.Aid) && !XaiverDefensiveActionIds.IsAmbiguous(spec.Aid) &&
                ExactOrdinaryEvent(spec,actor,enemy,row);
        return XaiverTankDefensePolicy.RaidwideCast(enemy.CastActionId,
            enemy.CastTargetObjectId==0||enemy.CastTargetObjectId==0xE0000000||enemy.CastTargetObjectId==enemy.GameObjectId,
            row.IsPlayerAction,row.IsPvP,row.TargetArea,row.Range,row.EffectRange);
    }

    internal static bool WithinHitbox(IGameObject actor,IBattleNpc boss,int range)
    {
        var d=Vector3.Distance(actor.Position,boss.Position);
        return float.IsFinite(d) && float.IsFinite(boss.HitboxRadius) &&
            boss.HitboxRadius>=0 && d-boss.HitboxRadius<=range;
    }
}
