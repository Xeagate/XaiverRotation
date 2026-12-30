using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

// RSR #1466: a real combo finisher can receive Reassemble before Drill is learned.
// This only proves preparation; the unchanged native GCD route owns the finisher.
internal static class XaiverMachinistCleanReassembleNative
{
    internal static unsafe bool Eligible(ActionManager* manager, IReadOnlyDictionary<string,uint> skills,
        ulong targetId, int level, bool area, float remaining, long now, int used, bool shortCycle,
        Func<bool> toolReady, Func<bool> cleanReady)
    {
        if (manager == null || level < 26 || area || !float.IsFinite(remaining) || remaining is <= 0 or > 3.5f ||
            Plugin.IsTraining || Plugin.TimelinePlayback.IsArmed || Plugin.TimelineExecutor.Active ||
            !Plugin.Condition[ConditionFlag.InCombat] || manager->ActionQueued ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            Plugin.WaitingForActionConfirmation(manager, now) || !Plugin.AllowsSkill(2876,2876) ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || actor.ClassJob.RowId != 31 || actor.Level != level ||
            actor.Address == 0 || (actor.StatusFlags & StatusFlags.IsCasting) != 0 || targetId == 0 ||
            Plugin.TargetManager.Target is not IBattleNpc target || target.GameObjectId != targetId || target.Address == 0 ||
            Plugin.ObjectTable.SearchById(targetId) is not IBattleNpc observed || observed.Address != target.Address ||
            target.CurrentHp <= 1 || !target.IsTargetable || !XaiverPveTarget.CanDamage(target) ||
            !skills.TryGetValue("Split Shot",out var split) || split != 2866 ||
            !skills.TryGetValue("Heated Split Shot",out var heatedSplit) || heatedSplit != 7411 ||
            !skills.TryGetValue("Drill",out var drill) || drill != 16498 ||
            !skills.TryGetValue("Clean Shot",out var clean) || clean != 2873 ||
            !skills.TryGetValue("Heated Clean Shot",out var heated) || heated != 7413)
            return false;
        var clock=manager->GetAdjustedActionId(split);
        if(!XaiverMachinistActionRows.IsAdjustedFamily(split,heatedSplit,clock) ||
            !manager->IsRecastTimerActive(ActionType.Action,clock)) return false;
        var cycle=manager->GetRecastTime(ActionType.Action,clock);
        var elapsed=manager->GetRecastTimeElapsed(ActionType.Action,clock);
        var actualLeft=cycle-elapsed;
        if(!float.IsFinite(cycle)||cycle is <1.5f or >3.5f || !float.IsFinite(elapsed)||elapsed<0 ||
            Math.Abs(actualLeft-remaining)>.25f || !XaiverWeaveBudget.CanWeave(used,actualLeft,shortCycle||XaiverWeaveBudget.IsShortCycle(cycle),manager->AnimationLock))
            return false;
        var gauge=Plugin.JobGauges.Get<MCHGauge>();
        bool Own(uint id)=>actor.StatusList.Any(s=>s.SourceId==actor.EntityId && s.StatusId==id &&
            (!float.IsFinite(s.RemainingTime)||s.RemainingTime>0));
        if(gauge.IsOverheated || gauge.Battery>90 || Own(2688) || Own(851) || Own(3866)) return false;
        var sheet=Plugin.DataManager.GetExcelSheet<GameAction>();
        bool Row(uint row,string name,int minLevel,uint unlock) => sheet.TryGetRow(row,out var a) &&
            XaiverMachinistActionRows.Matches(row, XaiverLocalActionRows.Key(a) ?? "",a.ClassJob.RowId,a.ClassJobCategory.RowId,a.IsPvP) &&
            XaiverLocalActionRows.Key(a)==name && a.ClassJob.RowId==31 && a.ActionCategory.RowId==3 &&
            a.ClassJobLevel==minLevel && a.UnlockLink.RowId==unlock && !a.IsRoleAction && a.IsPlayerAction &&
            !a.AffectsPosition && a.CanTargetHostile && !a.CanTargetSelf && a.Cast100ms==0 && a.CastType==1 && a.EffectRange==0;
        // Drill's actual sheet identifies Lv58 and job quest 67246. Unknown quest
        // state is not proof of locking; a native usable Drill also vetoes fallback.
        if(!Row(drill,"Drill",58,67246) || manager->GetAdjustedActionId(drill)!=drill ||
            manager->GetActionStatus(ActionType.Action,drill,targetId,false)==0) return false;
        if(level>=58)
        {
            var ui=UIState.Instance();
            if(ui==null || ui->IsUnlockLinkUnlockedOrQuestCompleted(67246)) return false;
        }
        if(toolReady() || !cleanReady() || !float.IsFinite(manager->Combo.Timer) || manager->Combo.Timer<=remaining ||
            XaiverMachinistFiller.Next(level,manager->Combo.Timer,manager->Combo.Action,2866,7411,2868,7412)!=XaiverMachinistFillerStep.Clean)
            return false;
        var row=manager->GetAdjustedActionId(clean);
        if(row!=clean && row!=heated) return false;
        if(row==clean ? !Row(clean,"Clean Shot",26,0) : level<64 || !Row(heated,"Heated Clean Shot",64,0)) return false;
        return Plugin.AllowsSkill(clean,row) && XaiverOffensiveAoeGuard.SubmissionAllowed(row,targetId) &&
            XaiverNativeHostileRange.Allows(row,targetId) && manager->GetActionStatus(ActionType.Action,row,targetId,false)==0;
    }
}
