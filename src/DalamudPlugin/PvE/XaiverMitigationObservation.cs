using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>General duties, all jobs. Passive native evidence plus exact actual mitigation scheduler receipts.</summary>
internal static class XaiverMitigationObservation
{
    internal static readonly XaiverMitigationJournal Journal=new();
    private static long nextScan;
    private static bool fighting;
    private static XaiverMitigationJournal.Scope Scope(IPlayerCharacter p) =>
        new(Plugin.ClientState.TerritoryType,p.ClassJob.RowId,p.GameObjectId);
    internal static void Reset(){Journal.Reset();nextScan=0;fighting=false;}
    internal static void Observe(long now,bool reset)
    {
        if(!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.DutyState.ContentFinderCondition.RowId==0 ||
            Plugin.ObjectTable.LocalPlayer is not { } actor)
        {Reset();return;}
        var scope=Scope(actor);
        Journal.Begin(scope);
        if(reset || !Plugin.Condition[ConditionFlag.InCombat])
        {fighting=false;nextScan=0;return;} // retain the last fight until the next combat within the same scope
        if(actor.CurrentHp==0 || Plugin.Condition[ConditionFlag.Unconscious])return;
        if(!fighting){Journal.Reset();Journal.Begin(scope);fighting=true;}
        if(now<nextScan)return;
        nextScan=now+250;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj is not IBattleNpc enemy || !enemy.IsCasting || enemy.CastActionId==0 ||
                enemy.GameObjectId==0 || (enemy.StatusFlags & StatusFlags.InCombat)==0 ||
                !XaiverPveTarget.IsAttackable(enemy) ||
                !sheet.TryGetRow(enemy.CastActionId,out var cast) || cast.IsPlayerAction || cast.IsPvP) continue;
            var remaining=enemy.TotalCastTime-enemy.CurrentCastTime;
            if(!float.IsFinite(remaining) || remaining<0 || remaining>10) continue;
            var aid=enemy.CastActionId;
            var ends=now+(long)(remaining*1000);
            var self=enemy.CastTargetObjectId==actor.GameObjectId;
            var centered=enemy.CastTargetObjectId==0 || enemy.CastTargetObjectId==0xE000_0000 ||
                enemy.CastTargetObjectId==enemy.GameObjectId;
            string kind,detail;
            if(XaiverDefensiveActionIds.IsAmbiguous(aid))
            {kind="不確定";detail="來源分類互相衝突；不當成減傷觸發。";}
            else if(XaiverDefensiveActionIds.IsTankbuster(aid))
            {
                kind=self?"本人死刑":"其他／未知受擊死刑";
                detail=!self?"受擊不是已確認本人；不觸發本人死刑減傷。":
                    !XaiverTankDefensePolicy.Supported(scope.Job)?"本人受擊，但本職非坦克；不執行坦克個人減傷。":
                    Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(scope.Job)!=true?"本人死刑已辨識；本職自動坦克減傷未開。":
                    "已辨識本人受擊；實際施放仍依職業、合法時機與已開減傷。";
            }
            else if(XaiverDefensiveActionIds.IsRaidwideCandidate(aid))
            {
                var known=XaiverTankDefensePolicy.RaidwideCast(aid,centered,cast.IsPlayerAction,
                    cast.IsPvP,cast.TargetArea,cast.Range,cast.EffectRange);
                kind=known?"團傷候選":"範圍傷害";
                var cfg=Plugin.SavedJobOptionConfiguration;
                var enabled=XaiverTankDefensePolicy.Supported(scope.Job)
                    ? cfg?.AutoTankRaidwideFor(scope.Job)==true || cfg?.AutoReprisalFor(scope.Job)==true
                    : XaiverPartyMitigationPolicy.Enabled(scope.Job,cfg?.AutoNonTankPartyMitigationJobs);
                detail=!known?"已列範圍候選，但非已確認全隊傷害。":
                    !enabled?"符合原生團傷型態；本職自動團減未開。":
                    "符合原生團傷型態，仍須確認隊伍覆蓋及合法技能。";
            }
            else {kind="未分類敵方技能";detail="已讀到讀條，未列入受控減傷資料。";}
            if(enemy.IsCastInterruptible)detail+=" 可打斷讀條不作自動減傷依據。";
            Journal.Record(scope,kind,enemy.GameObjectId,aid,ends,now,XaiverMitigationJournal.Decision.Observed,detail);
        }
    }
    internal static void Tank(IPlayerCharacter actor,XaiverTankDefenseEvent e,long now,
        XaiverMitigationJournal.Decision state,string detail,uint row=0) =>
        Journal.Record(Scope(actor),e.Recipient!=0?"本人死刑":"團傷候選",e.Source,e.Action,
            e.CastEndsAt>0?e.CastEndsAt:now,now,state,detail,row);
    internal static void Party(IPlayerCharacter actor,XaiverPartyMitigationEvent e,long now,
        XaiverMitigationJournal.Decision state,string detail,uint row=0) =>
        Journal.Record(Scope(actor),"團傷候選",e.Caster,e.Action,e.Impact,now,state,detail,row);
}
