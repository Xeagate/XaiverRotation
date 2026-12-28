using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Opt-in observer sampled from framework UpdateRuntime, even if the original
/// reference plan cannot arm. No action sender, target selection or network hooks.</summary>
internal static class XaiverHighEndCalibrationObservation
{
    internal static XaiverHighEndNativeCalibration Model { get; } = new();
    private static long nextPoll;
    private static readonly List<XaiverHighEndNativeCalibration.Actor> samples=new(16);
    private static bool Safe => Plugin.ClientState.IsLoggedIn&&!Plugin.ClientState.IsPvP&&!Plugin.Transitioning&&
        !Plugin.ViewingCutscene&&!Plugin.Condition[ConditionFlag.Unconscious]&&
        Plugin.ObjectTable.LocalPlayer is {CurrentHp:>0,GameObjectId:not 0,EntityId:not 0}&&
        !Plugin.PartyList.IsAlliance&&Plugin.PartyList.Length==8;
    internal static bool CanPrepare(uint territory)=>Safe&&!Plugin.Condition[ConditionFlag.InCombat]&&
        Plugin.ClientState.TerritoryType==territory&&XaiverHighEndNativeCalibration.For(territory) is { } s&&
        Plugin.DutyState.ContentFinderCondition.RowId==s.ContentFinder;
    internal static bool Prepare(uint territory)
    {
        nextPoll=0;
        return Model.Prepare(territory,Plugin.DutyState.ContentFinderCondition.RowId,
            Plugin.ObjectTable.LocalPlayer?.GameObjectId??0,CanPrepare(territory),Plugin.Condition[ConditionFlag.InCombat]);
    }
    internal static void Reset(){Model.Reset();nextPoll=0;samples.Clear();}
    internal static void Observe(long now,bool dutyReset)
    {
        if(dutyReset||Model.Selected is not { } spec)
        {Reset();return;}
        // Scope changes/reset are consumed on the same framework tick (not next polling slot).
        if(!Safe||Plugin.ClientState.TerritoryType!=spec.Territory||Plugin.DutyState.ContentFinderCondition.RowId!=spec.ContentFinder)
        {Reset();return;}
        ulong player=Plugin.ObjectTable.LocalPlayer!.GameObjectId;
        bool combat=Plugin.Condition[ConditionFlag.InCombat];
        if(now<nextPoll&&now>=nextPoll-80)return;
        nextPoll=now+80;
        samples.Clear();bool competitor=false,boundary=false;
        var next=XaiverHighEndNativeCalibration.ForNext(spec.Territory);
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj is not IBattleNpc n||n.CurrentHp==0||n.IsDead)continue;
            var flags=n.StatusFlags;
            bool enemy= XaiverPveTarget.IsTeachingTarget(n);
            bool active=(flags&StatusFlags.InCombat)!=0;
            bool casting=n.IsCasting;
            bool sameOid=n.BaseId==spec.BossOid;
            var aid=casting?n.CastActionId:0;
            if(next is { } nextSpec&&nextSpec.IsBoundary(n.BaseId,n.IsTargetable,aid))boundary=true;
            if(!sameOid&&enemy&&active)competitor=true;
            // Include a non-eligible/foreign duplicate or competing same-AID caster
            // in the evidence set; never silently pick the first valid caster.
            if(!sameOid&&!enemy&&aid!=spec.Aid&&aid!=next?.Aid)continue;
            var progress=casting&&float.IsFinite(n.CurrentCastTime)&&n.CurrentCastTime>=0&&n.CurrentCastTime<=60
                ? (long)Math.Round(n.CurrentCastTime*1000):-1;
            var total=casting&&float.IsFinite(n.TotalCastTime)&&n.TotalCastTime>0&&n.TotalCastTime<=60
                ? (long)Math.Round(n.TotalCastTime*1000):0;
            bool action=casting&&n.CastActionType==(byte)ActionType.Action;
            bool shape=false;
            if(action&&(aid==spec.Aid||next is { NativeVisualVerified:true } visual&&aid==visual.Aid)&&
                Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(aid,out var row))
                shape=aid==spec.Aid?XaiverNativeDamageEvidence.MatchShape(spec.Shape,spec.Territory,n,row):
                    next!.Value.MatchVisual(spec.Territory,n.BaseId,aid,n.TotalCastTime,row.RowId,
                        row.IsPvP,row.IsPlayerAction,row.TargetArea,row.ActionCategory.RowId,row.Cast100ms,row.CastType,
                        row.Range,row.EffectRange,row.AttackType.RowId,row.CanTargetSelf,row.CanTargetHostile);
            bool eligible=enemy&&n.GameObjectId!=0&&n.GameObjectId!=0xE0000000&&
                n.EntityId!=0&&n.EntityId!=0xE0000000&&!XaiverPveTarget.HasConfirmedInvulnerability(n);
            samples.Add(new(n.GameObjectId,n.BaseId,eligible,active,casting,aid,action,shape,n.IsCastInterruptible,
                casting?n.CastTargetObjectId:0,progress,total));
        }
        Model.Observe(new(now,spec.Territory,spec.ContentFinder,player,true,combat,samples,competitor,boundary));
    }
}
