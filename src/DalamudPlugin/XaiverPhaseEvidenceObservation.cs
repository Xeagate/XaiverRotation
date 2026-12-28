using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using Capture=XaiverRotation.Engine.XaiverPhaseEvidenceCapture;
using GameAction=Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Existing framework polling only, opt-in in the original editor.
/// No hooks, data upload, action logic, clipboard or file writing.</summary>
internal static class XaiverPhaseEvidenceObservation
{
    internal static Capture Model {get;}=new();
    private static long nextPoll;
    private static bool Safe=>Plugin.ClientState.IsLoggedIn&&!Plugin.ClientState.IsPvP&&!Plugin.Transitioning&&
        !Plugin.ViewingCutscene&&!Plugin.Condition[ConditionFlag.Unconscious]&&
        Plugin.ObjectTable.LocalPlayer is {CurrentHp:>0,GameObjectId:not 0,EntityId:not 0}&&
        !Plugin.PartyList.IsAlliance&&Plugin.PartyList.Length==8;
    internal static bool CanPrepare(uint territory)=>!Model.Active&&Safe&&!Plugin.Condition[ConditionFlag.InCombat]&&
        Plugin.ClientState.TerritoryType==territory&&Capture.Supports(territory,Plugin.DutyState.ContentFinderCondition.RowId);
    internal static bool Prepare(uint territory)
    {
        if(!CanPrepare(territory))return false;
        nextPoll=0;
        return Model.Prepare(territory,Plugin.DutyState.ContentFinderCondition.RowId,
            Plugin.ObjectTable.LocalPlayer!.GameObjectId,true,false,Environment.TickCount64);
    }
    internal static void Stop(Capture.StopReason reason=Capture.StopReason.Manual)=>Model.Stop(reason);
    private static Capture.Status[] Statuses(IBattleChara a,uint territory,uint oid)
        =>a.StatusList.Where(s=>Capture.StatusAllowed(territory,oid,s.StatusId))
        .Select(s=>new Capture.Status(s.StatusId,s.Param)).ToArray();
    internal static void Observe(long now,bool dutyReset,XaiverActLiveSession.Snapshot? act=null)
    {
        if(!Model.Active)return;
        if(dutyReset){Stop(Capture.StopReason.Wipe);return;}
        var territory=Plugin.ClientState.TerritoryType;var finder=Plugin.DutyState.ContentFinderCondition.RowId;
        if(!Safe||!Capture.Supports(territory,finder)||Model.Territory!=territory||Model.ContentFinder!=finder)
        {Stop(Capture.StopReason.Scope);return;}
        if(now<nextPoll&&now>=nextPoll-80)return;
        nextPoll=now+80;
        var roster=new List<Capture.Party>(8);
        for(int i=0;i<8;i++)
        {
            if(Plugin.PartyList[i] is not { } m||m.GameObject is not IPlayerCharacter p)
            {Stop(Capture.StopReason.Roster);return;}
            roster.Add(new(p.GameObjectId,p.EntityId,m.EntityId,p.ClassJob.RowId,!p.IsDead&&p.CurrentHp>0&&p.CurrentHp<=p.MaxHp,
                (p.StatusFlags&StatusFlags.Hostile)==0,Statuses(p,territory,0)));
        }
        var actors=new List<Capture.Actor>(24);
        bool other=false;
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj is not IBattleNpc a)continue;
            var flags=a.StatusFlags;
            bool alive=!a.IsDead&&a.CurrentHp>0;
            bool combat=(flags&StatusFlags.InCombat)!=0;
            bool unfriendly=(flags&(StatusFlags.PartyMember|StatusFlags.AllianceMember|StatusFlags.Friend))==0;
            bool identity=unfriendly&&((flags&StatusFlags.Hostile)!=0||XaiverPveTarget.IsTeachingTarget(a));
            if(!Capture.ActorAllowed(territory,a.BaseId))
            {
                // Never collect identifiers or arbitrary skills from unrelated objects.
                if(alive&&identity&&combat)other=true;
                continue;
            }
            if(a.GameObjectId==0||a.GameObjectId==0xE0000000||a.EntityId==0||a.EntityId==0xE0000000)
            {Stop(Capture.StopReason.Ambiguous);return;}
            if(actors.Count>=96){Stop(Capture.StopReason.Capacity);return;}
            bool casting=a.IsCasting;uint aid=casting?a.CastActionId:0;
            bool native=casting&&a.CastActionType==(byte)ActionType.Action;
            bool shape=territory==1323&&native&&aid==46518&&
                Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(aid,out var row)&&
                Capture.HotImpactShape(a.BaseId,aid,row.RowId,a.TotalCastTime,native,a.IsCastInterruptible,
                    row.IsPvP,row.IsPlayerAction,row.TargetArea,row.ActionCategory.RowId,row.Cast100ms,row.CastType,
                    row.Range,row.EffectRange,row.AttackType.RowId,row.CanTargetSelf,row.CanTargetHostile);
            long progress=casting&&float.IsFinite(a.CurrentCastTime)&&a.CurrentCastTime>=0&&a.CurrentCastTime<=60?
                (long)Math.Round(a.CurrentCastTime*1000):-1;
            long duration=casting&&float.IsFinite(a.TotalCastTime)&&a.TotalCastTime>0&&a.TotalCastTime<=60?
                (long)Math.Round(a.TotalCastTime*1000):0;
            actors.Add(new(a.GameObjectId,a.EntityId,a.BaseId,identity,alive,combat,a.IsTargetable,
                casting,aid,native,shape,a.IsCastInterruptible,casting?a.CastTargetObjectId:0,progress,duration,
                identity&&alive?Statuses(a,territory,a.BaseId):[]));
            if(territory==1323&&a.BaseId!=0x4B57&&alive&&identity&&combat&&a.BaseId!=0x233C&&(a.IsTargetable||casting))other=true;
        }
        Model.Observe(new(now,territory,finder,Plugin.ObjectTable.LocalPlayer!.GameObjectId,true,
            Plugin.Condition[ConditionFlag.InCombat],false,roster,actors,other));
        try { Model.ObserveAct(now,DateTimeOffset.UtcNow,act); }
        catch (Exception) { Model.InvalidateAct(); }
    }
}
