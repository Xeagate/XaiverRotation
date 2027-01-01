using System;
using System.Linq;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using GameAction=Lumina.Excel.Sheets.Action;
using JournalType=XaiverRotation.Engine.XaiverMitigationJournal;

namespace Xaiver.Dalamud;

/// <summary>Read-only observation. Diagnostic helpers never authorize, submit or change any action.</summary>
internal static class XaiverMitigationObservation
{
    internal static readonly XaiverMitigationJournal Journal=new();
    private static long nextScan,nextGate,nextSpecGate;
    private static bool fighting;
    // At most one sample per reason per 3s; no player/target identity, HP,
    // raw statuses, positions or arbitrary strings enter the anonymous stream.
    private static readonly Dictionary<XaiverDecisionReason,long> nextTankGate=[];
    internal static void TankGate(IPlayerCharacter actor,long now,XaiverDecisionReason reason,uint row=0)
    {
        try
        {
            if(!XaiverTankDefensePolicy.Supported(actor.ClassJob.RowId) ||
                Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(actor.ClassJob.RowId)!=true ||
                now<0 || nextTankGate.TryGetValue(reason,out var next)&&now<next)return;
            nextTankGate[reason]=now+3000;
            XaiverLiveDiagnostics.Record(actor.ClassJob.RowId,XaiverDecisionStage.RotationGate,reason,row:row);
        }
        catch { /* diagnostics must not change the adapter */ }
    }
    private static JournalType.Scope Scope(IPlayerCharacter p) => new(Plugin.ClientState.TerritoryType,p.ClassJob.RowId,p.GameObjectId);
    internal static void Reset(){Journal.Reset();nextScan=nextGate=nextSpecGate=0;fighting=false;nextTankGate.Clear();}
    private static bool NativeCast(IBattleNpc enemy, out float remaining)
    {
        remaining=enemy.TotalCastTime-enemy.CurrentCastTime;
        return enemy.IsCasting && enemy.CastActionType==(byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action &&
            enemy.CastActionId!=0 && enemy.GameObjectId!=0 && enemy.GameObjectId!=0xE0000000 &&
            (enemy.StatusFlags & StatusFlags.InCombat)!=0 && XaiverPveTarget.IsAttackable(enemy) &&
            float.IsFinite(remaining)&&float.IsFinite(enemy.CurrentCastTime)&&float.IsFinite(enemy.TotalCastTime)&&
            enemy.CurrentCastTime>=0&&enemy.TotalCastTime>0&&remaining is >=0 and <=10;
    }
    private static string? SkillName(uint row)
    {
        if(row==0)return null;
        return Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row,out var action)?Clean(action.Name.ToString()):null;
    }
    private static string? Clean(string? name) => string.IsNullOrWhiteSpace(name)?null:name.Length<=120?name:name[..120];
    private static JournalType.Evidence Native(IPlayerCharacter actor,IBattleNpc enemy,string? name)
    {
        ulong target=enemy.CastTargetObjectId;
        bool known=target!=0&&target!=0xE0000000;
        // Player names are never resolved. Only the already-observed hostile NPC name.
        return new(enemy.BaseId,enemy.NameId,Clean(enemy.Name.ToString()),known?target:0,
            !known?JournalType.TargetEvidence.Unknown:target==actor.GameObjectId?JournalType.TargetEvidence.LocalPlayer:
            target==enemy.GameObjectId?JournalType.TargetEvidence.Caster:JournalType.TargetEvidence.Other,name);
    }
    private static JournalType.Evidence Evidence(IPlayerCharacter actor,ulong source,uint aid,ulong recipient,uint row,long end,long now)
    {
        var name=SkillName(aid);var skill=SkillName(row);
        if(source==0)
            return new(Target:recipient==actor.GameObjectId?recipient:0,TargetKind:recipient==actor.GameObjectId?
                JournalType.TargetEvidence.LocalPlayer:JournalType.TargetEvidence.Unknown,SkillName:skill);
        // Exact current native cast only; never assign the target of a later cast.
        var matches=Plugin.ObjectTable.OfType<IBattleNpc>().Where(e=>e.GameObjectId==source).Take(2).ToArray();
        if(matches.Length==1&&matches[0].CastActionId==aid&&NativeCast(matches[0],out var remaining)&&
            Math.Abs(now+(long)(remaining*1000)-end)<=250)
            return Native(actor,matches[0],name) with {SkillName=skill};
        return new(ActionName:name,SkillName:skill);
    }
    internal static void Observe(long now,bool reset)
    {
        if(!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || Plugin.DutyState.ContentFinderCondition.RowId==0 ||
            Plugin.ObjectTable.LocalPlayer is not { } actor)
        {Reset();return;}
        var scope=Scope(actor);Journal.Begin(scope);
        if(reset || !Plugin.Condition[ConditionFlag.InCombat])
        {fighting=false;nextScan=nextGate=nextSpecGate=0;nextTankGate.Clear();return;}
        if(actor.CurrentHp==0 || Plugin.Condition[ConditionFlag.Unconscious])return;
        if(!fighting){Journal.Reset();Journal.Begin(scope);fighting=true;nextGate=nextSpecGate=0;}
        if(now<nextScan)return;
        nextScan=now+250;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        foreach(var obj in Plugin.ObjectTable)
        {
            if(obj is not IBattleNpc enemy || !NativeCast(enemy,out var remaining))continue;
            var aid=enemy.CastActionId;var ends=now+(long)(remaining*1000);
            if(!sheet.TryGetRow(aid,out var cast))
            {
                Journal.Record(scope,"缺少敵方技能資料",enemy.GameObjectId,aid,ends,now,JournalType.Decision.Observed,
                    "已觀察合法原生敵方讀條；找不到 Action 資料列，不能判定種類或自動減傷。",
                    native:Native(actor,enemy,null),reason:JournalType.Diagnostic.MissingAction);
                continue;
            }
            if(cast.IsPlayerAction||cast.IsPvP)continue;
            var self=enemy.CastTargetObjectId==actor.GameObjectId;
            string kind,detail;var reason=JournalType.Diagnostic.None;
            if(XaiverDefensiveActionIds.IsAmbiguous(aid))
            {kind="不確定";detail="來源分類互相衝突；不當成減傷觸發。";reason=JournalType.Diagnostic.Ambiguous;}
            else if(XaiverDefensiveActionIds.IsTankbuster(aid))
            {
                kind=self?"本人死刑":"其他／未知受擊死刑";
                if(!self){detail="受擊不是已確認本人；不觸發本人死刑減傷。";reason=JournalType.Diagnostic.OtherTarget;}
                else if(!XaiverTankDefensePolicy.Supported(scope.Job)){detail="本人受擊，但本職非坦克；不執行坦克個人減傷。";reason=JournalType.Diagnostic.Unsupported;}
                else if(Plugin.SavedJobOptionConfiguration?.AutoTankDefenseJobs?.Contains(scope.Job)!=true){detail="本人死刑已辨識；本職自動坦克減傷未開。";reason=JournalType.Diagnostic.NotEnabled;}
                else detail="已辨識本人受擊；實際施放仍依職業、合法時機與已開減傷。";
            }
            else if(XaiverDefensiveActionIds.IsRaidwideCandidate(aid))
            {
                var known=XaiverNativeDamageEvidence.RaidwideCandidate(actor,enemy,cast);
                kind=known?"團傷候選":"範圍傷害";
                var cfg=Plugin.SavedJobOptionConfiguration;
                var enabled=XaiverTankDefensePolicy.Supported(scope.Job)
                    ? cfg?.AutoTankRaidwideFor(scope.Job)==true || cfg?.AutoReprisalFor(scope.Job)==true
                    : XaiverPartyMitigationPolicy.Enabled(scope.Job,cfg?.AutoNonTankPartyMitigationJobs);
                if(!known){detail="已列範圍候選，但非已確認全隊傷害。";reason=JournalType.Diagnostic.Shape;}
                else if(!enabled){detail="符合原生團傷型態；本職自動團減未開。";reason=JournalType.Diagnostic.NotEnabled;}
                else detail="符合原生團傷型態，仍須確認隊伍覆蓋及合法技能。";
            }
            else {kind="未分類敵方技能";detail="已讀到讀條，未列入受控減傷資料。";reason=JournalType.Diagnostic.Unclassified;}
            if(enemy.IsCastInterruptible){detail+=" 可打斷讀條不作自動減傷依據。";if(reason==JournalType.Diagnostic.None)reason=JournalType.Diagnostic.Interruptible;}
            Journal.Record(scope,kind,enemy.GameObjectId,aid,ends,now,JournalType.Decision.Observed,detail,
                native:Native(actor,enemy,Clean(cast.Name.ToString())),reason:reason);
        }
    }
    // Record only on an actual adapter gate; no new BMR reads or synthetic timings.
    // Existing passive row must still match the exact current native caster and cast.
    internal static void Gate(IPlayerCharacter actor,long now,JournalType.Diagnostic reason,bool tank=false)
    {
        try
        {
            if(now<nextGate)return;
            nextGate=now+100; // bounded diagnostic sampling, never a scheduler throttle
            var scope=Scope(actor);
            foreach(var row in Journal.Snapshot())
            {
                if(row.Source==0||row.EndsAt<now||row.Reason is JournalType.Diagnostic.NotEnabled or JournalType.Diagnostic.Unsupported or JournalType.Diagnostic.Interruptible||
                    row.State is not (JournalType.Decision.Observed or JournalType.Decision.Deferred)||
                    row.Kind!="團傷候選"&&!(tank&&row.Kind=="本人死刑"))continue;
                var matches=Plugin.ObjectTable.OfType<IBattleNpc>().Where(e=>e.GameObjectId==row.Source).Take(2).ToArray();
                if(matches.Length!=1||matches[0].CastActionId!=row.Aid||matches[0].IsCastInterruptible||
                    !NativeCast(matches[0],out var remaining)||Math.Abs(now+(long)(remaining*1000)-row.EndsAt)>250||
                    row.Kind=="本人死刑"&&matches[0].CastTargetObjectId!=actor.GameObjectId)continue;
                Journal.Record(scope,row.Kind,row.Source,row.Aid,row.EndsAt,now,JournalType.Decision.Deferred,
                    $"本次選招前門檻：{JournalType.DiagnosticText(reason)}；不是已選招或提交結果。",
                    native:Native(actor,matches[0],row.Native.ActionName),reason:reason);
            }
        }
        catch { /* diagnostic must not change the adapter */ }
    }
    // Diagnostic only: only an existing registered cast can explain a
    // targetless native rejection. No extra BMR read and no generic AID
    // promotion. Journal merges a current cast, preserves accepted/evaluated
    // terminal rows, and limits all displayed observations to 64 entries.
    internal static void TargetlessSpecRejected(IPlayerCharacter actor,IBattleNpc enemy,long now,JournalType.Diagnostic reason)
    {
        try
        {
            if(now<nextSpecGate || reason==JournalType.Diagnostic.None ||
                XaiverNativeDamageEventSpec.Find(Plugin.ClientState.TerritoryType,enemy.CastActionId) is not { } spec ||
                !NativeCast(enemy,out var remaining) || enemy.IsCastInterruptible)return;
            var job=actor.ClassJob.RowId;
            var config=Plugin.SavedJobOptionConfiguration;
            var buster=spec.Kind==XaiverNativeDamageKind.Tankbuster;
            if(buster ? config?.AutoTankDefenseJobs?.Contains(job)!=true :
                config?.AutoTankRaidwideFor(job)!=true && config?.AutoReprisalFor(job)!=true)
                reason=JournalType.Diagnostic.NotEnabled;
            nextSpecGate=now+250;
            var kind=buster?(enemy.CastTargetObjectId==actor.GameObjectId?"本人死刑":"其他／未知受擊死刑"):"團傷候選";
            Journal.Record(Scope(actor),kind,enemy.GameObjectId,enemy.CastActionId,now+(long)(remaining*1000),now,
                JournalType.Decision.Deferred,$"無目標原生規格門檻未滿：{JournalType.DiagnosticText(reason)}；未選招或提交。",
                native:Native(actor,enemy,SkillName(enemy.CastActionId)),reason:reason);
        }
        catch {} // diagnostics never influence a sender
    }
    internal static void Tank(IPlayerCharacter actor,XaiverTankDefenseEvent e,long now,
        JournalType.Decision state,string detail,uint row=0,JournalType.Diagnostic reason=JournalType.Diagnostic.None)
    {
        try {var end=e.CastEndsAt>0?e.CastEndsAt:now;Journal.Record(Scope(actor),e.Recipient!=0?"本人死刑":"團傷候選",e.Source,e.Action,end,now,state,detail,row,
            Evidence(actor,e.Source,e.Action,e.Recipient,row,end,now),reason);}catch{}
    }
    internal static void Party(IPlayerCharacter actor,XaiverPartyMitigationEvent e,long now,
        JournalType.Decision state,string detail,uint row=0,JournalType.Diagnostic reason=JournalType.Diagnostic.None)
    {
        try {Journal.Record(Scope(actor),"團傷候選",e.Caster,e.Action,e.Impact,now,state,detail,row,
            Evidence(actor,e.Caster,e.Action,0,row,e.Impact,now),reason);}catch{}
    }
}
