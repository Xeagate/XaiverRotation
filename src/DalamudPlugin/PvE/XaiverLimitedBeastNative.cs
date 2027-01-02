using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAffinity = FFXIVClientStructs.FFXIV.Client.Game.Gauge.BeastmasterAffinity;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverLimitedFamiliar;
using static XaiverRotation.Engine.XaiverLimitedJobResources;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Dedicated limited-job native proof. Never adds global area permission, movement, or target selection.</summary>
internal static partial class XaiverLimitedBeastNative
{
    internal static bool ExplicitArea => Plugin.SavedJobOptionConfiguration?.AutomaticAreaEnabled == true;

    internal static float OwnTimedStatus(IPlayerCharacter actor, uint row)
    {
        var statuses = actor.StatusList.Where(s => s.StatusId == row && s.SourceId == actor.EntityId).Take(2).ToArray();
        return statuses.Length == 1 && float.IsFinite(statuses[0].RemainingTime) && statuses[0].RemainingTime > 0
            ? statuses[0].RemainingTime : float.NaN;
    }

    private static Vector2 Plane(Vector3 v) => new(v.X, v.Z);
    private static bool SameTarget(IPlayerCharacter actor, IBattleNpc target) =>
        Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.Transitioning &&
        !Plugin.ViewingCutscene && !Plugin.IsTraining && Plugin.Condition[ConditionFlag.InCombat] &&
        XaiverLimitedJobPilot.AllowsTerritory(Plugin.ClientState.TerritoryType) &&
        Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0, Address: not 0 } local &&
        local.Address == actor.Address && local.GameObjectId == actor.GameObjectId &&
        local.ClassJob.RowId == XaiverLimitedJobs.BeastmasterRow && local.Level == actor.Level &&
        target.Address != 0 && !XaiverTargetRanking.IsNoTarget(target.GameObjectId) &&
        Plugin.TargetManager.Target is IBattleNpc visible && visible.Address == target.Address &&
        visible.GameObjectId == target.GameObjectId &&
        Plugin.ObjectTable.SearchById(target.GameObjectId) is IBattleNpc fresh && fresh.Address == target.Address &&
        fresh.GameObjectId == target.GameObjectId && XaiverPveTarget.CanDamage(fresh) &&
        XaiverTargetSelector.CanContinueAuto(local, fresh);

    private static bool AreaSafe(IPlayerCharacter actor, IBattleNpc target, uint row)
    {
        if (!ExplicitArea || !SameTarget(actor, target)) return false;
        var victims = new List<XaiverBeastmasterCapstone.Victim>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc npc || npc.CurrentHp == 0) continue;
            // Known friendly entities and our own pet cannot be hit by an enemy-targeted attack.
            // Unknown/unengaged potentially hittable objects remain in the collateral veto.
            if ((npc.StatusFlags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0 ||
                npc.OwnerId == actor.EntityId && npc.SubKind == (byte)BattleNpcSubKind.Pet)
                continue;
            victims.Add(new(npc.GameObjectId, Plane(npc.Position), npc.HitboxRadius,
                npc.Address != 0 && XaiverPveTarget.CanDamage(npc) && XaiverTargetSelector.CanContinueAuto(actor, npc)));
        }
        return XaiverBeastmasterCapstone.AreaSafe(row, target.GameObjectId, Plane(actor.Position), Plane(target.Position),
            CollectionsMarshal.AsSpan(victims));
    }

    private static bool ParentRow(GameAction a, uint row) =>
        a.RowId == row && a.ClassJob.RowId == XaiverLimitedJobs.BeastmasterRow && a.ClassJobCategory.RowId == 203 &&
        a.IsPlayerAction && !a.IsPvP && !a.IsRoleAction && !a.AffectsPosition && !a.TargetArea &&
        a.ActionCategory.RowId == 3 && a.CastType == 1 && a.EffectRange == 0 && a.CanTargetHostile &&
        !a.CanTargetSelf && a.CooldownGroup == 16 && a.AdditionalCooldownGroup == 0 &&
        a.Recast100ms == 50 && a.PrimaryCostType == 111 && a.PrimaryCostValue == 100 && a.UnlockLink.RowId == 0;

    private static bool FinisherRow(GameAction a, uint row) =>
        a.RowId == row && a.ClassJob.RowId == 0 && a.ClassJobCategory.RowId == 203 &&
        a.ClassJobLevel == 50 && a.IsPlayerAction && !a.IsPvP && !a.IsRoleAction &&
        !a.AffectsPosition && !a.TargetArea && a.ActionCategory.RowId == 3 && a.CanTargetHostile &&
        !a.CanTargetSelf && a.CooldownGroup == 16 && a.AdditionalCooldownGroup == 0 &&
        a.Recast100ms == 50 && a.PrimaryCostType == 111 && a.PrimaryCostValue == 250 && a.UnlockLink.RowId == 0 &&
        (row == XaiverBeastmasterCapstone.RisenFall && a.CastType == 2 && a.EffectRange == 6 && a.Range == 25 && a.XAxisModifier == 0 ||
         row == XaiverBeastmasterCapstone.Calamity && a.CastType == 4 && a.EffectRange == 10 && a.Range == 10 && a.XAxisModifier == 3);

    private static unsafe bool FinisherScope(ActionManager* manager, IPlayerCharacter actor, IBattleNpc target,
        uint row, bool forecast, out int group)
    {
        group = -1;
        if (manager == null || actor.Level != 50 || !SameTarget(actor,target) || !ExplicitArea) return false;
        var parent = XaiverBeastmasterCapstone.Parent(row);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (parent == 0 || !sheet.TryGetRow(parent,out var root) || !ParentRow(root,parent) ||
            root.ClassJobLevel != (parent == SpinningAxe ? 14 : 16) ||
            !sheet.TryGetRow(row,out var action) || !FinisherRow(action,row) ||
            !Plugin.AllowsSkill(parent,row) || manager->GetAdjustedActionId(parent) != (forecast ? parent : row) ||
            ActionManager.GetActionInRangeOrLoS(row,(NativeGameObject*)actor.Address,(NativeGameObject*)target.Address) != 0 ||
            !AreaSafe(actor,target,row)) return false;
        group = manager->GetRecastGroup((int)ActionType.Action,parent);
        return group == 15 && manager->GetRecastGroup((int)ActionType.Action,row) == group &&
            manager->GetAdditionalRecastGroup(ActionType.Action,parent) < 0 &&
            manager->GetAdditionalRecastGroup(ActionType.Action,row) < 0;
    }

    internal static unsafe float? ProspectiveFinisher(ActionManager* manager, IPlayerCharacter actor, IBattleNpc target,uint row)
    {
        if (!FinisherScope(manager,actor,target,row,true,out var group)) return null;
        var timer = manager->GetRecastGroupDetail(group);
        if(timer == null) return null;
        if(!timer->IsActive) return 0;
        var remaining = timer->Total - timer->Elapsed;
        return float.IsFinite(timer->Total) && float.IsFinite(timer->Elapsed) && timer->Total is > 0 and <= 5.5f &&
            timer->Elapsed >= 0 && remaining is >= 0 and <= 5.5f ? remaining : null;
    }

    internal static unsafe bool ReadyFinisher(ActionManager* manager, IPlayerCharacter actor, IBattleNpc target,uint row)
    {
        if (!FinisherScope(manager,actor,target,row,false,out _)) return false;
        var gauges = JobGaugeManager.Instance();
        if(gauges == null || gauges->CurrentGauge == null || gauges->ClassJobId != XaiverLimitedJobs.BeastmasterRow)
            return false;
        var gauge = gauges->Beastmaster;
        if(gauge.TPGauge != Cap || gauge.ActiveBattlehorn is 0 or > 3) return false;
        var other = gauge.CurrentAffinity switch
        {
            NativeAffinity.Sunstrider => row == XaiverBeastmasterCapstone.Calamity && XaiverBeastmasterCapstone.HalfLive(OwnTimedStatus(actor,Sunstrider)) &&
                !actor.StatusList.Any(s=>s.StatusId is Moonstalker or VolantHeart or RampantHeart or DurantHeart or EldritchHeart or 4643),
            NativeAffinity.Moonstalker => row == XaiverBeastmasterCapstone.RisenFall && XaiverBeastmasterCapstone.HalfLive(OwnTimedStatus(actor,Moonstalker)) &&
                !actor.StatusList.Any(s=>s.StatusId is Sunstrider or VolantHeart or RampantHeart or DurantHeart or EldritchHeart or 4643),
            NativeAffinity.None => !actor.StatusList.Any(s => s.StatusId is Sunstrider or Moonstalker or VolantHeart or RampantHeart or DurantHeart or EldritchHeart or 4643),
            _ => false
        };
        return other && manager->GetActionStatus(ActionType.Action,row,target.GameObjectId) == 0;
    }

    internal static unsafe bool ReadyClockwiseTrick(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target,
        IBattleNpc pet,BeastState state)
    {
        if(manager==null || !SameTarget(actor,target) || pet.Address==0 || pet.CurrentHp==0 ||
            pet.OwnerId!=actor.EntityId || pet.SubKind!=(byte)BattleNpcSubKind.Pet ||
            pet.TargetObjectId!=target.GameObjectId || Plugin.ObjectTable.SearchById(pet.GameObjectId) is not IBattleNpc freshPet ||
            freshPet.Address!=pet.Address || freshPet.GameObjectId!=pet.GameObjectId || freshPet.CurrentHp==0 ||
            freshPet.OwnerId!=actor.EntityId || freshPet.SubKind!=(byte)BattleNpcSubKind.Pet ||
            freshPet.TargetObjectId!=target.GameObjectId)return false;
        var status=state.Heart switch
        {
            Affinity.Volant=>VolantHeart,Affinity.Rampant=>RampantHeart,
            Affinity.Durant=>DurantHeart,Affinity.Eldritch=>EldritchHeart,_=>0u
        };
        var gauges=JobGaugeManager.Instance();var configured=manager->BeastmasterPets;
        if(status==0 || gauges==null || gauges->CurrentGauge==null || gauges->ClassJobId!=XaiverLimitedJobs.BeastmasterRow ||
            state.Battlehorn is <1 or >3 || configured.Length!=3 || configured[state.Battlehorn-1]!=state.PetRow ||
            gauges->Beastmaster.ActiveBattlehorn!=state.Battlehorn ||
            gauges->Beastmaster.CurrentAffinity!=(state.Heart switch
            {
                Affinity.Volant=>NativeAffinity.Volant,Affinity.Rampant=>NativeAffinity.Rampant,
                Affinity.Durant=>NativeAffinity.Durant,Affinity.Eldritch=>NativeAffinity.Eldritch,_=>NativeAffinity.None
            }) || actor.StatusList.Any(s=>s.StatusId!=status && s.StatusId is VolantHeart or RampantHeart or DurantHeart or EldritchHeart or Sunstrider or Moonstalker or 4643) ||
            !ClockwisePetContinuation(state with { FamiliarTp=gauges->Beastmaster.PetTPGauge },actor.Level,true,OwnTimedStatus(actor,status)) ||
            manager->GetAdjustedActionId(Trick)!=Trick || !Plugin.AllowsSkill(Trick))return false;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        var routes=DirectRows(state.PetRow);
        bool Direct(uint row,uint category) => row!=0 && sheet.TryGetRow(row,out var a) && a.RowId==row &&
            !a.IsPlayerAction && a.ActionCategory.RowId==category && !a.IsPvP && !a.AffectsPosition && !a.TargetArea && a.CanTargetHostile && !a.CanTargetSelf &&
            a.EffectRange==0 && a.CastType==1 &&
            ActionManager.GetActionInRangeOrLoS(row,(NativeGameObject*)freshPet.Address,(NativeGameObject*)target.Address)==0;
        return sheet.TryGetRow(Trick,out var command) && command.RowId==Trick && command.ClassJob.RowId==XaiverLimitedJobs.BeastmasterRow &&
            command.ClassJobCategory.RowId==203 && command.ClassJobLevel==8 && command.IsPlayerAction && !command.IsPvP &&
            !command.IsRoleAction && !command.AffectsPosition && !command.TargetArea && command.ActionCategory.RowId==4 &&
            command.CastType==1 && command.EffectRange==0 && command.CanTargetHostile && !command.CanTargetSelf &&
            command.CooldownGroup==19 && command.AdditionalCooldownGroup==0 && command.PrimaryCostType==112 && command.PrimaryCostValue==100 &&
            Direct(routes.Trick,1) && Direct(routes.Named,3) &&
            ActionManager.GetActionInRangeOrLoS(Trick,(NativeGameObject*)actor.Address,(NativeGameObject*)target.Address)==0 &&
            manager->GetActionStatus(ActionType.Action,Trick,target.GameObjectId)==0;
    }

    internal static unsafe bool ReadyRelease(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target,IBattleNpc pet,
        int configuredPet,int horn)
    {
        if(manager==null || actor.Level<18 || horn is <1 or >3 || !SameTarget(actor,target) ||
            !float.IsFinite(OwnTimedStatus(actor,OneWithNature)) ||
            actor.StatusList.Any(s=>s.StatusId==LingeringVantage && s.RemainingTime>0) ||
            pet.Address==0 || pet.CurrentHp==0 || pet.OwnerId!=actor.EntityId ||
            pet.SubKind!=(byte)BattleNpcSubKind.Pet || pet.TargetObjectId!=target.GameObjectId ||
            Plugin.ObjectTable.SearchById(pet.GameObjectId) is not IBattleNpc freshPet || freshPet.Address!=pet.Address ||
            freshPet.GameObjectId!=pet.GameObjectId || freshPet.CurrentHp==0 || freshPet.OwnerId!=actor.EntityId ||
            freshPet.TargetObjectId!=target.GameObjectId || freshPet.SubKind!=(byte)BattleNpcSubKind.Pet)
            return false;
        var named=DirectReleaseRow(configuredPet);
        var gauges=JobGaugeManager.Instance(); var pets=manager->BeastmasterPets;
        if(named==0 || gauges==null || gauges->CurrentGauge==null || gauges->ClassJobId!=XaiverLimitedJobs.BeastmasterRow ||
            gauges->Beastmaster.ActiveBattlehorn!=horn || pets.Length!=3 || pets[horn-1]!=configuredPet ||
            manager->GetAdjustedActionId(TemperedRelease)!=TargetedRelease ||
            !Plugin.AllowsSkill(TemperedRelease,TargetedRelease) || !Plugin.AllowsSkill(named))return false;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        return sheet.TryGetRow(TemperedRelease,out var root) && root.RowId==TemperedRelease &&
            root.ClassJob.RowId==XaiverLimitedJobs.BeastmasterRow && root.ClassJobCategory.RowId==203 &&
            root.IsPlayerAction && !root.IsPvP && !root.IsRoleAction && !root.AffectsPosition && !root.TargetArea &&
            root.ActionCategory.RowId==4 && root.CastType==1 && root.EffectRange==0 && root.CanTargetSelf &&
            root.CooldownGroup==7 && root.AdditionalCooldownGroup==0 && root.PrimaryCostType==10 && root.PrimaryCostValue==OneWithNature &&
            root.ClassJobLevel==18 &&
            sheet.TryGetRow(TargetedRelease,out var action) && action.RowId==TargetedRelease && action.ClassJob.RowId==0 &&
            action.ClassJobCategory.RowId==203 && action.ClassJobLevel==18 && action.IsPlayerAction && !action.IsPvP &&
            !action.IsRoleAction && !action.AffectsPosition && !action.TargetArea && action.ActionCategory.RowId==4 &&
            action.CastType==1 && action.EffectRange==0 && action.CanTargetHostile && !action.CanTargetSelf &&
            action.CooldownGroup==7 && action.AdditionalCooldownGroup==0 && action.PrimaryCostType==10 && action.PrimaryCostValue==OneWithNature &&
            sheet.TryGetRow(named,out var petAction) && petAction.RowId==named && !petAction.IsPlayerAction &&
            !petAction.IsPvP && !petAction.AffectsPosition && !petAction.TargetArea && petAction.ActionCategory.RowId==4 &&
            petAction.CastType==1 && petAction.EffectRange==0 && petAction.CanTargetHostile && !petAction.CanTargetSelf &&
            ActionManager.GetActionInRangeOrLoS(TargetedRelease,(NativeGameObject*)actor.Address,(NativeGameObject*)target.Address)==0 &&
            ActionManager.GetActionInRangeOrLoS(named,(NativeGameObject*)freshPet.Address,(NativeGameObject*)target.Address)==0 &&
            manager->GetActionStatus(ActionType.Action,TargetedRelease,target.GameObjectId)==0;
    }
}
