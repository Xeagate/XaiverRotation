using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

// AF1-only transition proof. Does not authorize a cast, modify the common queue,
// borrow a protected instant charge, or change the existing Paradox MP policy.
internal static class XaiverBlackMageAf1
{
    internal const uint FireIII=152;
    internal enum Instant { None, Firestarter, ReplaceExistingCast }
    internal static bool Scope(uint level,bool area,bool downtime,bool inCombat,bool astral,int stacks) =>
        level>=90 && !area && !downtime && inCombat && astral && stacks==1;

    internal static bool Survives(float seconds,float beforeGcd) => float.IsFinite(seconds) && float.IsFinite(beforeGcd) &&
        beforeGcd>=0 && seconds>beforeGcd+.15f;

    internal static unsafe bool Eligible(ActionManager* m,IPlayerCharacter actor,IBattleNpc target,uint reference,
        bool area,bool downtime,Instant kind,uint replace=0)
    {
        if(m==null || kind is not (Instant.Firestarter or Instant.ReplaceExistingCast) || reference!=141 ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active ||
            !Plugin.Condition[ConditionFlag.InCombat] || m->ActionQueued || !float.IsFinite(m->AnimationLock) || m->AnimationLock!=0 ||
            Plugin.WaitingForActionConfirmation(m,Environment.TickCount64) ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp:>0 } local || local.GameObjectId!=actor.GameObjectId ||
            local.Address==0 || local.Address!=actor.Address || local.ClassJob.RowId!=25 || local.Level!=actor.Level || local.IsCasting ||
            local.IsDead || local.CurrentMp<800 || target.GameObjectId==0 || target.Address==0 || target.CurrentHp<=1 || !target.IsTargetable ||
            Plugin.TargetManager.Target is not IBattleNpc selected || selected.GameObjectId!=target.GameObjectId || selected.Address!=target.Address ||
            Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed || observed.Address!=target.Address ||
            !XaiverPveTarget.CanDamage(observed)) return false;
        var gauge=Plugin.JobGauges.Get<BLMGauge>();
        if(!Scope(local.Level,area,downtime,true,gauge.InAstralFire,gauge.AstralFireStacks)||gauge.InUmbralIce || !gauge.IsEnochianActive)
            return false;
        var queued=XaiverOrdinaryGcdQueue.Active;
        var active=m->IsRecastTimerActive(ActionType.Action,reference);
        if(queued!=active) return false;
        var deadline=0f;
        if(queued)
        {
            var cycle=m->GetRecastTime(ActionType.Action,reference);var elapsed=m->GetRecastTimeElapsed(ActionType.Action,reference);
            if(!XaiverGcdQueueTiming.InWindow(cycle,elapsed,Plugin.GcdQueueAheadSeconds))return false;
            deadline=cycle-elapsed;
        }
        float? Own(uint id)
        {
            var status=local.StatusList.Where(s=>s.StatusId==id&&s.SourceId==local.EntityId).Take(2).ToArray();
            return status.Length==1 && (float.IsFinite(status[0].RemainingTime) && status[0].RemainingTime>0 ||
                XaiverCasterLivePolicy.IsOwnUntimedBlackProc(id,status[0].SourceId,local.EntityId,status[0].RemainingTime))
                ? status[0].RemainingTime:null;
        }
        bool Durable(uint id)=>Own(id) is float seconds && (Survives(seconds,deadline) ||
            XaiverCasterLivePolicy.IsOwnUntimedBlackProc(id,local.EntityId,local.EntityId,seconds));
        if(kind==Instant.Firestarter)
        {
            if(replace!=0 || !Durable(165))return false;
        }
        else
        {
            // Only replace the already-selected, normally hardcast Fire/Fire IV
            // that would consume the very same native instant. No new charge use
            // when Paradox, an instant finisher or no legal prior spell is available.
            if(gauge.IsParadoxActive || local.StatusList.Any(s=>s.StatusId==165&&s.SourceId==local.EntityId) ||
                replace is not (141 or 3577) || (!Durable(167)&&!Durable(1211)) ||
                !ExactReady(replace,replace==141?"Fire":"Fire IV") ||
                ActionManager.GetAdjustedCastTime(ActionType.Action,replace,applyProcs:false)<=0) return false;
        }
        return ExactReady(FireIII,"Fire III");

        bool ExactReady(uint row,string name)
        {
            var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
            if(!sheet.TryGetRow(row,out var data)||XaiverLocalActionRows.Key(data)!=name||data.ClassJobLevel>local.Level||
                !XaiverOrdinaryHostileRangePolicy.ExactOrdinaryRow(row,25,data.ActionCategory.RowId,data.CastType,data.EffectRange,
                    data.IsPlayerAction,data.IsRoleAction,data.IsPvP,data.AffectsPosition,data.CanTargetHostile,
                    data.CanTargetSelf||data.CanTargetParty||data.CanTargetAlliance||data.CanTargetAlly,data.TargetArea,
                    true,m->GetAdjustedActionId(row)==row,true)||!Plugin.AllowsSkill(row))return false;
            var unlock=data.UnlockLink.RowId;
            if(unlock!=0&&(UIState.Instance()==null||!UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock)))return false;
            return XaiverNativeHostileRange.Allows(row,target.GameObjectId) && XaiverOffensiveAoeGuard.SubmissionAllowed(row,target.GameObjectId) &&
                ActionManager.GetAdjustedCastTime(ActionType.Action,row,applyProcs:true)==0 &&
                (queued?XaiverOrdinaryGcdQueue.Ready(m,row,target.GameObjectId):m->GetActionStatus(ActionType.Action,row,target.GameObjectId)==0);
        }
    }
}
