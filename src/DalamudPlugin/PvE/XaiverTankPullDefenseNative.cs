using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Lumina.Excel.Sheets;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Optional read-only sample for the independent normal-dungeon pull
/// trigger. No action effects, target writes, timers from unknown casts or BMR.</summary>
internal sealed class XaiverTankPullDefenseNative
{
    private readonly XaiverTankPullWitness witness=new();
    private long nextPoll;
    private XaiverTankPullProof? latest;
    private XaiverTankPullScope lastScope;
    private XaiverTankPullDefenseOptions lastOptions;
    internal void Reset() { witness.Reset();nextPoll=0;latest=null;lastScope=default;lastOptions=default; }

    internal XaiverTankPullProof? Read(IPlayerCharacter actor,IBattleNpc? selected,long now)
    {
        XaiverTankPullProof? Fail(){Reset();return null;}
        var cfg=Plugin.SavedJobOptionConfiguration;
        var job=actor.ClassJob.RowId;
        var options=cfg?.TankPullDefenseFor(job)??XaiverTankPullDefenseOptions.Disabled;
        if (!options.Enabled || !options.Valid || cfg?.AutoTankDefenseJobs?.Contains(job)!=true ||
            selected is null || Plugin.IsTraining || Plugin.IsTeachingProbe || Plugin.ClientState.IsPvP ||
            !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled ||
            Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending ||
            Plugin.ObjectTable.LocalPlayer is not {} local || local.GameObjectId!=actor.GameObjectId ||
            local.EntityId!=actor.EntityId || local.ClassJob.RowId!=job || actor.IsDead ||
            actor.CurrentHp==0 || actor.CurrentHp>actor.MaxHp || actor.Level==0)
            return Fail();
        var dutyId=Plugin.DutyState.ContentFinderCondition.RowId;
        var territory=(uint)Plugin.ClientState.TerritoryType;
        var context=new XaiverTankPullScope(actor.GameObjectId,job,territory,dutyId,selected.GameObjectId);
        if(context!=lastScope || options!=lastOptions) Reset();
        (lastScope,lastOptions)=(context,options);
        if(now<nextPoll && nextPoll-now<=100)
            return latest is {} sample && sample.Fresh(context,options,now,actor.CurrentHp,actor.MaxHp)?sample:null;
        try
        {
            var bound=Plugin.Condition[ConditionFlag.BoundByDuty] || Plugin.Condition[ConditionFlag.BoundByDuty56] ||
                Plugin.Condition[ConditionFlag.BoundByDuty95];
            if(!bound || !Plugin.DataManager.GetExcelSheet<ContentFinderCondition>().TryGetRow(dutyId,out var duty) ||
                duty.RowId!=dutyId || duty.ContentType.RowId!=2 ||
                !XaiverSamuraiConservePolicy.IsOrdinaryDuty(new(dutyId,duty.TerritoryType.RowId,territory,
                    duty.ContentType.RowId,bound,duty.HighEndDuty,duty.PvP,duty.IsInDutyFinder,
                    duty.LevelingRoulette||duty.HighLevelRoulette||duty.LevelCapRoulette||duty.ExpertRoulette||duty.MSQRoulette,
                    duty.TrialRoulette,duty.NormalRaidRoulette,duty.AllianceRoulette)) ||
                Plugin.PartyList.IsAlliance || Plugin.PartyList.Length!=4) return Fail();
            var members=new HashSet<ulong>();var entities=new HashSet<uint>();
            int tanks=0,healers=0,damage=0;
            for(var i=0;i<4;i++)
            {
                if(Plugin.PartyList[i] is not {} member ||
                    member.GameObject is not IPlayerCharacter {CurrentHp:>0,IsDead:false,GameObjectId:not 0,EntityId:not 0} ally ||
                    ally.GameObjectId==0xE0000000 || ally.EntityId!=member.EntityId ||
                    ally.CurrentHp>ally.MaxHp || (ally.StatusFlags&StatusFlags.Hostile)!=0 ||
                    !members.Add(ally.GameObjectId) || !entities.Add(ally.EntityId)) return Fail();
                var facts=XaiverRoleLab.Find(ally.ClassJob.RowId);
                if(facts.Role=="Tank")tanks++;
                else if(facts.Role=="Healer")healers++;
                else if(facts.Role is "Melee" or "Physical ranged" or "Caster")damage++;
                else return Fail();
            }
            if(tanks!=1 || healers!=1 || damage!=2 || !members.Contains(actor.GameObjectId))return Fail();
            var hp=actor.CurrentHp;var max=actor.MaxHp;
            var enemies=new List<XaiverTankPullEnemy>();
            foreach(var obj in Plugin.ObjectTable)
            {
                if(obj is not IBattleNpc enemy || !XaiverPveTarget.CanDamage(enemy) || enemy.IsDead ||
                    (enemy.StatusFlags&StatusFlags.InCombat)==0)continue;
                if(enemy.NameId==541)continue; // Never use striking dummies as pull evidence.
                var distance=Vector3.Distance(actor.Position,enemy.Position);
                if(!float.IsFinite(distance)||!float.IsFinite(enemy.HitboxRadius)||enemy.HitboxRadius<0) return Fail();
                distance=Math.Max(0,distance-enemy.HitboxRadius);
                if(distance>25)continue;
                if(enemy.NameId==0 || enemy.MaxHp==0 || enemy.CurrentHp>enemy.MaxHp || enemies.Count>=64) return Fail();
                enemies.Add(new(enemy.GameObjectId,enemy.BaseId,distance,enemy.TargetObjectId==actor.GameObjectId,
                    enemy.CurrentHp<enemy.MaxHp));
            }
            if(actor.CurrentHp!=hp || actor.MaxHp!=max || Plugin.ClientState.TerritoryType!=territory ||
                Plugin.DutyState.ContentFinderCondition.RowId!=dutyId || Plugin.ObjectTable.LocalPlayer?.GameObjectId!=actor.GameObjectId)
                return Fail();
            latest=witness.Observe(context,options,now,hp,max,enemies);
            nextPoll=now+100;return latest;
        }
        catch {return Fail();}
    }
}
