using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only native range / line-of-sight proof for the actual hostile action row.</summary>
internal static class XaiverNativeHostileRange
{
    // Only verified abilities can be skipped in candidate selection. A rejected spell/
    // weaponskill retains its original planner ownership and is gated at submission instead.
    internal static bool IsAbility(uint row) =>
        Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var action) &&
        !action.IsPvP && action.ActionCategory.RowId == 4;

    // Ranged/caster/healer ordinary direct-damage GCDs previously depended
    // entirely on native readiness/submission. For a strictly verified row,
    // reject ONLY affirmative native out-of-range/LoS codes so a falsely
    // ready higher-priority candidate need not hide another legal action.
    internal static unsafe bool OrdinaryGcdAllows(uint row, ulong target)
    {
        if (XaiverOrdinaryHostileRangePolicy.JobFor(row)==0 || target==0 || target==0xE000_0000 ||
            Plugin.IsTraining || Plugin.IsTeachingProbe) return true;
        var actor=Plugin.ObjectTable.LocalPlayer;
        if(actor is null || actor.Address==0 || target==actor.GameObjectId ||
            Plugin.ObjectTable.SearchById(target) is not IBattleNpc enemy || enemy.Address==0 ||
            !XaiverPveTarget.IsAttackable(enemy))return true;
        var sheet=Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>();
        if(!sheet.TryGetRow(row,out var action))return true;
        var manager=ActionManager.Instance();
        if(manager==null || !XaiverOrdinaryHostileRangePolicy.ExactOrdinaryRow(row,actor.ClassJob.RowId,
            action.ActionCategory.RowId,action.CastType,action.EffectRange,action.IsPlayerAction,action.IsRoleAction,
            action.IsPvP,action.AffectsPosition,action.CanTargetHostile,
            action.CanTargetSelf||action.CanTargetParty||action.CanTargetAlliance||action.CanTargetAlly,action.TargetArea,
            XaiverLocalActionRows.Key(action) is not null,manager->GetAdjustedActionId(row)==row,
            action.ClassJobLevel<=actor.Level))return true;
        var native=ActionManager.GetActionInRangeOrLoS(row,(NativeGameObject*)actor.Address,(NativeGameObject*)enemy.Address);
        if(!XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto((uint)native))return true;
        XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRangeOrSightRejected,row,(uint)native);
        return false;
    }

    internal static unsafe bool Allows(uint row, ulong target)
    {
        bool Missing()
        {
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeTargetMissing, row);
            return false;
        }
        if (row == 0 || target == 0) return Missing();
        if (target == 0xE000_0000) return true; // Existing self-centred actions keep their own footprint checks.
        var actor = Plugin.ObjectTable.LocalPlayer;
        if (actor is null || actor.Address == 0) return Missing();
        if (target == actor.GameObjectId) return true;
        var obj = Plugin.ObjectTable.SearchById(target);
        if (obj is null || obj.Address == 0) return Missing();
        if (obj is not IBattleNpc enemy) return true; // Keep existing friendly/self utility route.
        if (!enemy.IsTargetable || enemy.CurrentHp == 0) return Missing();
        var nativeRange = ActionManager.GetActionInRangeOrLoS(row, (NativeGameObject*)actor.Address,
            (NativeGameObject*)enemy.Address);
        if (nativeRange != 0)
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRangeOrSightRejected, row, (uint)nativeRange);
        return nativeRange == 0;
    }
}
