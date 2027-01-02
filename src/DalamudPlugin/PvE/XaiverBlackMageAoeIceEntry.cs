using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

// Only optimize a verified level-100 group Fire exhaustion in an ordinary legal weave.
// This is not a new AoE threshold, a two-target cleave grant, or a new sender.
internal sealed class XaiverBlackMageAoeIceEntry
{
    internal const uint Transpose=149, Freeze=159;
    internal const ulong Self=0xE0000000;
    internal const long GraceMs=1200, RejectMs=500;
    internal readonly record struct Scope(ulong Actor,nint ActorAddress,ulong Target,nint TargetAddress,uint Territory,uint Duty,uint Level)
    {
        internal bool Valid => Actor is not (0 or Self) && ActorAddress!=0 &&
            Target is not (0 or Self) && TargetAddress!=0 && Actor!=Target && Territory!=0 && Level==100;
    }
    private Scope scope;
    private long pending=-1, rejected=-1;

    internal void Reset(){scope=default;pending=rejected=-1;}

    internal bool Hold(Scope context,long now,bool relevant)
    {
        if(!context.Valid || !relevant || now<0) {Reset();return false;}
        if(scope!=context){Reset();scope=context;return false;}
        if((pending>=0 && now<pending) || (rejected>=0 && now<rejected)){Reset();return false;}
        if(pending>=0 && now-pending<GraceMs)return true;
        pending=-1;
        return false;
    }

    internal bool CanAttempt(Scope context,long now) =>
        context.Valid && scope==context && now>=0 && pending<0 &&
        (rejected<0 || (now>=rejected && now-rejected>=RejectMs));

    internal void Accepted(Scope context,long now)
    {
        if(!CanAttempt(context,now))return;
        pending=now;rejected=-1;
    }
    internal void Rejected(Scope context,long now)
    {
        if(!CanAttempt(context,now))return;
        rejected=now;
    }

    internal static bool FireExhausted(uint level,bool area,bool downtime,bool inCombat,bool stationary,
        bool astral,bool umbral,bool enochian,int mp,int hearts,int soul) =>
        level==100 && area && !downtime && inCombat && stationary && astral && !umbral && enochian &&
        mp is >=0 and <800 && hearts is >=0 and <=3 && soul is >=0 and <6;

    internal static bool Relevant(IPlayerCharacter actor,IBattleNpc target,bool area,bool downtime,bool stationary)
    {
        if(actor.Level!=100 || !area || downtime || !stationary || Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active ||
            actor.GameObjectId is 0 or Self || actor.Address==0 || actor.IsDead || actor.CurrentHp==0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId!=actor.GameObjectId ||
            local.Address!=actor.Address || local.ClassJob.RowId!=25 || local.Level!=actor.Level ||
            local.IsDead || local.IsCasting || local.CurrentHp==0 ||
            target.GameObjectId is 0 or Self || target.Address==0 || !target.IsTargetable || target.CurrentHp<=1 ||
            Plugin.TargetManager.Target is not IBattleNpc selected || selected.GameObjectId!=target.GameObjectId ||
            selected.Address!=target.Address || Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed ||
            observed.GameObjectId!=target.GameObjectId || observed.Address!=target.Address || !XaiverPveTarget.CanDamage(observed))
            return false;
        var gauge=Plugin.JobGauges.Get<BLMGauge>();
        return FireExhausted(local.Level,area,downtime,Plugin.Condition[ConditionFlag.InCombat],stationary,gauge.InAstralFire,
            gauge.InUmbralIce,gauge.IsEnochianActive,(int)local.CurrentMp,gauge.UmbralHearts,gauge.AstralSoulStacks);
    }

    internal static unsafe bool Eligible(ActionManager* manager,IPlayerCharacter actor,IBattleNpc target,
        bool area,bool downtime,bool stationary,bool weave,bool manafontPending)
    {
        if(manager==null || !weave || manafontPending || XaiverOrdinaryGcdQueue.Active ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0 ||
            Plugin.WaitingForActionConfirmation(manager,Environment.TickCount64) ||
            !Relevant(actor,target,area,downtime,stationary))return false;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        if(!sheet.TryGetRow(Transpose,out var transpose) || !Exact(transpose,"Transpose",4) ||
            !transpose.CanTargetSelf || transpose.CanTargetHostile || transpose.TargetArea ||
            !sheet.TryGetRow(Freeze,out var freeze) || !Exact(freeze,"Freeze",2) ||
            !freeze.CanTargetHostile || freeze.CanTargetSelf || freeze.TargetArea || freeze.EffectRange!=5 ||
            ActionManager.GetAdjustedCastTime(ActionType.Action,Transpose,applyProcs:true)!=0 ||
            manager->IsRecastTimerActive(ActionType.Action,Transpose) ||
            manager->GetActionStatus(ActionType.Action,Transpose,Self)!=0)return false;
        // Freeze cannot be cast before the Ice gauge changes. Verify its exact learned/enabled
        // row and a fresh existing three-target footprint + native range, not a fabricated readiness.
        // If the existing smart-aim frame selected a better legal group aim, reuse it read-only.
        var aim=XaiverOffensiveAoeGuard.ResolveTarget(Freeze,target.GameObjectId);
        return XaiverOffensiveAoeGuard.SubmissionAllowed(Freeze,aim) && XaiverNativeHostileRange.Allows(Freeze,aim);

        bool Exact(GameAction row,string key,uint category)
        {
            if(XaiverLocalActionRows.Key(row)!=key || row.ClassJobLevel>actor.Level ||
                row.ActionCategory.RowId!=category || !row.IsPlayerAction || row.IsRoleAction ||
                row.IsPvP || row.AffectsPosition || manager->GetAdjustedActionId(row.RowId)!=row.RowId ||
                !Plugin.AllowsSkill(row.RowId))return false;
            var unlock=row.UnlockLink.RowId;
            return unlock==0 || UIState.Instance()!=null && UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock);
        }
    }
}
