using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only final observation of the explicitly authored NPC. Never changes selection.</summary>
internal static class XaiverTimelineProvokeNative
{
    internal static XaiverProvokePermit Verify(XaiverTimelinePlayback playback,XaiverTimelineCue cue,
        IPlayerCharacter player,XaiverProvokeReceipt? previous,out XaiverProvokeReceipt receipt)
    {
        receipt=default;
        if(cue.ProvokeTargetNpcNameId==0)return XaiverProvokePermit.MissingExplicitTarget;
        try
        {
            if(!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.IsTraining ||
               Plugin.Transitioning || Plugin.ViewingCutscene ||
               !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
               Plugin.ObjectTable.LocalPlayer is not { CurrentHp:>0 } current ||
               current.GameObjectId!=player.GameObjectId || current.ClassJob.RowId!=player.ClassJob.RowId)
                return XaiverProvokePermit.InvalidScope;
            var checkedAt=Environment.TickCount64;
            var context=new XaiverTimelineContext(current.GameObjectId,current.ClassJob.RowId,Plugin.ClientState.TerritoryType);
            if(!playback.TryProvokeScope(cue,context,checkedAt,out var scope))
                return XaiverProvokePermit.InvalidScope;
            var sheet=Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.BNpcName>();
            if(!sheet.TryGetRow(scope.NpcNameId,out _))return XaiverProvokePermit.UnknownNpc;
            var observed=new List<XaiverProvokeEnemy>();
            foreach(var obj in Plugin.ObjectTable)
            {
                // Count every living matching name, even one currently not targetable.
                // A second matching NPC is ambiguity, never a target ranking opportunity.
                if(obj is not IBattleNpc npc || npc.NameId!=scope.NpcNameId || npc.CurrentHp==0)continue;
                observed.Add(new(npc.GameObjectId,npc.NameId,npc.BaseId,
                    npc.Address!=nint.Zero && npc.IsTargetable && npc.MaxHp>0 &&
                    (npc.StatusFlags&StatusFlags.InCombat)!=0 && XaiverPveTarget.CanDamage(npc)));
                if(observed.Count>1)return XaiverProvokePermit.AmbiguousTarget;
            }
            var selected=Plugin.TargetManager.Target as IBattleNpc;
            var result=XaiverTimelineProvokeTarget.Check(scope,Environment.TickCount64,true,
                selected?.GameObjectId??0,observed,previous,out receipt);
            if(result!=XaiverProvokePermit.Permit)return result;
            // Re-read the exact client object; no substitution through the selection or actor table.
            if(Plugin.TargetManager.Target is not IBattleNpc again || again.GameObjectId!=receipt.Instance ||
               again.NameId!=scope.NpcNameId || again.BaseId!=receipt.BaseId ||
               Plugin.ObjectTable.SearchById(receipt.Instance) is not IBattleNpc verified ||
               verified.GameObjectId!=receipt.Instance || verified.BaseId!=receipt.BaseId ||
               verified.NameId!=scope.NpcNameId || verified.Address==nint.Zero || !verified.IsTargetable ||
               verified.CurrentHp==0 || (verified.StatusFlags&StatusFlags.InCombat)==0 ||
               !XaiverPveTarget.CanDamage(verified))
                return XaiverProvokePermit.InstanceChanged;
            if(!playback.TryProvokeScope(cue,context,Environment.TickCount64,out var finalScope) ||
               !scope.SameCue(finalScope))
                return XaiverProvokePermit.StaleObservation;
            return XaiverProvokePermit.Permit;
        }
        catch {return XaiverProvokePermit.InvalidScope;}
    }
}
