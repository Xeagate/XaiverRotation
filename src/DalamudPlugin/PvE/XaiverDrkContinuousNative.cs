using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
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
        var ids=new HashSet<ulong>();var entities=new HashSet<uint>();var roster=new List<(ulong Actor,uint Entity,uint Job)>(8);
        int tanks=0;
        for(int i=0;i<8;i++)
        {
            if(Plugin.PartyList[i] is not { } member||member.GameObject is not IPlayerCharacter p||
                !XaiverUcobDrkMitigation.HasKnownTarget(p.GameObjectId)||p.EntityId==0||member.EntityId!=p.EntityId||
                p.ClassJob.RowId==0||(p.StatusFlags&StatusFlags.Hostile)!=0||!ids.Add(p.GameObjectId)||!entities.Add(p.EntityId))return null;
            if(p.GameObjectId==actor.GameObjectId&&(p.EntityId!=actor.EntityId||p.ClassJob.RowId!=actor.ClassJob.RowId))return null;
            roster.Add((p.GameObjectId,p.EntityId,p.ClassJob.RowId));
            if(XaiverTankDefensePolicy.Supported(p.ClassJob.RowId))tanks++;
        }
        if(tanks!=2||!ids.Contains(actor.GameObjectId))return null;
        // Sort the exact identity tuple: party list display order alone is not a roster change.
        string key=string.Join("|",roster.OrderBy(p=>p.Actor).Select(p=>$"{p.Actor:X}:{p.Entity:X}:{p.Job}"));
        return new(new(actor.GameObjectId,actor.ClassJob.RowId,733),actor.EntityId,actor.Level,280,key);
    }
}
