using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
namespace Xaiver.Dalamud;

/// <summary>Purely reads the current party scope; does not retain names, select
/// targets, restart rotation, or issue any game action.</summary>
internal static class XaiverDrkContinuousNative
{
    internal static XaiverDrkLoadContext ReadLoadContext()=>new(
        Plugin.PlayerState.IsLoaded ? Plugin.PlayerState.ContentId : 0,
        Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0,Plugin.ClientState.TerritoryType,
        Plugin.DutyState.ContentFinderCondition.RowId,Plugin.ClientState.IsLoggedIn,
        Plugin.ClientState.IsPvP||Plugin.IsTraining||Plugin.IsTeachingProbe||!Plugin.RotationEnabledFor(32),
        Plugin.Transitioning,Plugin.ObjectTable.LocalPlayer?.Level ?? 0);
    internal static XaiverDrkContinuousScope? Read(bool controlsVisible,bool recognizedIntermission=false)
    {
        if(!controlsVisible||!Plugin.ClientState.IsLoggedIn||Plugin.ClientState.IsPvP||Plugin.IsTraining||
            Plugin.IsTeachingProbe||!Plugin.RotationEnabledFor(32)||Plugin.Transitioning||Plugin.ViewingCutscene&&!recognizedIntermission||
            Plugin.DutyState.ContentFinderCondition.RowId!=280||Plugin.ClientState.TerritoryType!=733||
            Plugin.ObjectTable.LocalPlayer is not { } actor||!XaiverUcobDrkMitigation.Scope(actor.ClassJob.RowId,
                Plugin.ClientState.TerritoryType,actor.Level)||actor.EntityId==0||
            !XaiverUcobDrkMitigation.HasKnownTarget(actor.GameObjectId)||Plugin.PartyList.IsAlliance||Plugin.PartyList.Length!=8)return null;
        var key=ReadRoster(actor);
        if(key is null)return null;
        return new(new(actor.GameObjectId,actor.ClassJob.RowId,733),actor.EntityId,actor.Level,280,key);
    }

    // Shared native UCoB identity reader. Ordinary controller gets no DRK
    // grant from this method; the caller must own its existing active mode.
    internal static XaiverUcobRotationScope? ReadOrdinary(bool controlsVisible,bool recognizedIntermission)
    {
        if(!controlsVisible||!Plugin.ClientState.IsLoggedIn||Plugin.ClientState.IsPvP||Plugin.IsTraining||
            Plugin.IsTeachingProbe||Plugin.Transitioning||Plugin.ViewingCutscene&&!recognizedIntermission||
            !Plugin.PlayerState.IsLoaded||Plugin.PlayerState.ContentId==0||
            Plugin.DutyState.ContentFinderCondition.RowId!=280||Plugin.ClientState.TerritoryType!=733||
            Plugin.ObjectTable.LocalPlayer is not {CurrentHp:>0,IsDead:false} actor||actor.Level!=70||
            XaiverRoleLab.Find(actor.ClassJob.RowId).Capability!=XaiverJobCapability.ManualStart||
            !Plugin.RotationEnabledFor(actor.ClassJob.RowId)||actor.EntityId==0||
            !XaiverUcobDrkMitigation.HasKnownTarget(actor.GameObjectId)||Plugin.PartyList.IsAlliance||Plugin.PartyList.Length!=8)return null;
        var key=ReadRoster(actor,requireSupportedJobs:true);
        if(key is null)return null;
        return new(new(actor.GameObjectId,actor.ClassJob.RowId,733),actor.EntityId,actor.Level,280,
            Plugin.PlayerState.ContentId,key);
    }

    // Only an already visible and eligible Golden target can release a hold.
    // Accept a native selector predicate so the host keeps its existing
    // distance/hostility rules; this reader never writes a target.
    internal static ulong VerifyOrdinaryReturn(XaiverUcobRotationScope scope,XaiverUcobRotationWitness witness,
        IPlayerCharacter actor,IBattleNpc? selected,Func<IBattleNpc,bool> eligible,long now)
    {
        if(!scope.Valid||!witness.Fresh(now)||witness.Transition is not {Phase:5,AddsDead:true,GoldenConfirmed:true} gold||
            !Plugin.ClientState.IsLoggedIn||Plugin.ClientState.IsPvP||Plugin.Transitioning||Plugin.ViewingCutscene||
            Plugin.IsTraining||Plugin.IsTeachingProbe||!Plugin.PlayerState.IsLoaded||Plugin.PlayerState.ContentId!=scope.Character||
            Plugin.ClientState.TerritoryType!=scope.Context.Territory||Plugin.DutyState.ContentFinderCondition.RowId!=scope.Duty||
            !Plugin.RotationEnabledFor(scope.Context.Job)||actor.Level!=scope.Level||actor.CurrentHp==0||actor.IsDead||
            !Plugin.Condition[ConditionFlag.InCombat]||Plugin.Condition[ConditionFlag.Unconscious]||
            Plugin.ObjectTable.LocalPlayer?.GameObjectId!=actor.GameObjectId||actor.GameObjectId!=scope.Context.Actor||
            actor.EntityId!=scope.Entity||actor.ClassJob.RowId!=scope.Context.Job||
            selected is null||selected.GameObjectId!=gold.Bahamut||selected.BaseId!=XaiverUcobRaidPreview.Bahamut||
            !eligible(selected))return 0;
        int matches=0;bool exact=false;
        foreach(var obj in Plugin.ObjectTable)
            if(obj is IBattleNpc npc&&npc.BaseId==XaiverUcobRaidPreview.Bahamut)
            {
                matches++;
                if(npc.GameObjectId==selected.GameObjectId&&eligible(npc))exact=true;
            }
        return matches==1&&exact?selected.GameObjectId:0;
    }

    private static string? ReadRoster(IPlayerCharacter actor,bool requireSupportedJobs=false)
    {
        var ids=new HashSet<ulong>();var entities=new HashSet<uint>();var roster=new List<(ulong Actor,uint Entity,uint Job)>(8);
        int tanks=0;
        for(int i=0;i<8;i++)
        {
            if(Plugin.PartyList[i] is not { } member||member.GameObject is not IPlayerCharacter p||
                !XaiverUcobDrkMitigation.HasKnownTarget(p.GameObjectId)||p.EntityId==0||member.EntityId!=p.EntityId||
                p.ClassJob.RowId==0||requireSupportedJobs&&XaiverRoleLab.Find(p.ClassJob.RowId).Capability!=XaiverJobCapability.ManualStart||(p.StatusFlags&StatusFlags.Hostile)!=0||!ids.Add(p.GameObjectId)||!entities.Add(p.EntityId))return null;
            if(p.GameObjectId==actor.GameObjectId&&(p.EntityId!=actor.EntityId||p.ClassJob.RowId!=actor.ClassJob.RowId))return null;
            roster.Add((p.GameObjectId,p.EntityId,p.ClassJob.RowId));
            if(XaiverTankDefensePolicy.Supported(p.ClassJob.RowId))tanks++;
        }
        if(tanks!=2||!ids.Contains(actor.GameObjectId))return null;
        // Sort the exact identity tuple: party list display order alone is not a roster change.
        return string.Join("|",roster.OrderBy(p=>p.Actor).Select(p=>$"{p.Actor:X}:{p.Entity:X}:{p.Job}"));
    }
}
