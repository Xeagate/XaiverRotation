using System;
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
        if ((uint)native == 565 && IndependentlyLegal565(row, actor, enemy)) return true;
        XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRangeOrSightRejected,row,(uint)native);
        return false;
    }

    // RSR's verified hostile-target path uses native action reach, both hitboxes,
    // and CanUseActionOnTarget rather than the broad GetActionInRangeOrLoS veto.
    // Reconcile only code 565 (range, NOT LoS) when those independent proofs
    // agree for an exact, pinned, non-movement hostile action. Final submission
    // and all existing queue, target, safety, AOE and native readiness gates remain.
    private static unsafe bool IndependentlyLegal565(uint row, IPlayerCharacter actor, IBattleNpc enemy,
        bool selectedPull = false)
    {
        bool Eligible(IBattleNpc npc) => selectedPull
            ? XaiverPveTarget.IsTeachingTarget(npc) && !XaiverPveTarget.HasConfirmedInvulnerability(npc)
            : XaiverPveTarget.CanDamage(npc);
        if (Plugin.IsTraining || Plugin.IsTeachingProbe || actor.Address == 0 || enemy.Address == 0 ||
            actor.CurrentHp == 0 || actor.GameObjectId == 0 || enemy.GameObjectId == 0 ||
            actor.GameObjectId == enemy.GameObjectId || !Eligible(enemy) ||
            Plugin.ObjectTable.LocalPlayer is not { } freshActor || freshActor.Address != actor.Address ||
            freshActor.GameObjectId != actor.GameObjectId || freshActor.ClassJob.RowId != actor.ClassJob.RowId ||
            freshActor.Level != actor.Level || freshActor.CurrentHp == 0 ||
            Plugin.ObjectTable.SearchById(enemy.GameObjectId) is not IBattleNpc freshEnemy ||
            freshEnemy.Address != enemy.Address || freshEnemy.GameObjectId != enemy.GameObjectId ||
            !Eligible(freshEnemy) ||
            !Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(row, out var action) ||
            action.RowId != row || action.ClassJobLevel > freshActor.Level ||
            action.ActionCategory.RowId is not (2 or 3 or 4) || !action.IsPlayerAction || action.IsPvP ||
            action.IsRoleAction || action.AffectsPosition || action.TargetArea || !action.CanTargetHostile ||
            action.CanTargetSelf || action.CanTargetParty || action.CanTargetAlliance || action.CanTargetAlly ||
            XaiverLocalActionRows.Key(action) is null) return false;
        var manager = ActionManager.Instance();
        if (manager == null || manager->GetAdjustedActionId(row) != row) return false;
        var range = ActionManager.GetActionRange(row);
        var a = freshActor.Position;
        var e = freshEnemy.Position;
        var ar = freshActor.HitboxRadius;
        var er = freshEnemy.HitboxRadius;
        if (!float.IsFinite(range) || range is <= 0 or > 30 ||
            !float.IsFinite(a.X) || !float.IsFinite(a.Y) || !float.IsFinite(a.Z) ||
            !float.IsFinite(e.X) || !float.IsFinite(e.Y) || !float.IsFinite(e.Z) ||
            !float.IsFinite(ar) || ar < 0 || !float.IsFinite(er) || er < 0 ||
            MathF.Abs(a.Y - e.Y) > MathF.Min(3f, range)) return false;
        var dx = a.X - e.X;
        var dz = a.Z - e.Z;
        var edge = MathF.Max(0, MathF.Sqrt(dx * dx + dz * dz) - ar - er);
        return float.IsFinite(edge) && edge <= range &&
            ActionManager.CanUseActionOnTarget(row, (NativeGameObject*)freshEnemy.Address) &&
            manager->GetActionStatus(ActionType.Action, row, freshEnemy.GameObjectId, false) == 0;
    }

    // This read-only entry is confined to the explicitly selected opener. The caller
    // already owns the per-job opt-in, duty, timeline and countdown gates. No scan,
    // movement, retargeting or native sender is added. Combat-only CanDamage cannot
    // establish a precombat range proof, so use the same positive hostile classifier
    // and confirmed invulnerability guard as the explicit selected-pull path.
    internal static unsafe bool SelectedPullAllows(uint row, IPlayerCharacter actor, IBattleNpc enemy, uint nativeCode)
    {
        if (row == 0 || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            Plugin.Condition[global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat] ||
            actor.Address == 0 || enemy.Address == 0 || actor.CurrentHp == 0 ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.Address != actor.Address ||
            local.GameObjectId != actor.GameObjectId || local.ClassJob.RowId != actor.ClassJob.RowId ||
            local.Level != actor.Level || local.CurrentHp == 0 ||
            Plugin.TargetManager.Target is not IBattleNpc selected ||
            selected.GameObjectId != enemy.GameObjectId || selected.Address != enemy.Address ||
            Plugin.ObjectTable.SearchById(enemy.GameObjectId) is not IBattleNpc fresh ||
            fresh.Address != enemy.Address || fresh.GameObjectId != enemy.GameObjectId ||
            !XaiverPveTarget.IsTeachingTarget(fresh) || XaiverPveTarget.HasConfirmedInvulnerability(fresh)) return false;
        return nativeCode == 0 || nativeCode == 565 && IndependentlyLegal565(row, actor, fresh, selectedPull:true);
    }

    internal static unsafe bool ConfirmedVeto(uint row, ulong target)
    {
        if (row == 0 || target == 0 || target == 0xE000_0000 ||
            Plugin.IsTraining || Plugin.IsTeachingProbe) return false;
        var actor = Plugin.ObjectTable.LocalPlayer;
        if (actor is null || actor.Address == 0 || target == actor.GameObjectId ||
            Plugin.ObjectTable.SearchById(target) is not IBattleNpc enemy || enemy.Address == 0 ||
            !enemy.IsTargetable || enemy.CurrentHp == 0) return false;
        var native = ActionManager.GetActionInRangeOrLoS(row,(NativeGameObject*)actor.Address,(NativeGameObject*)enemy.Address);
        if (!XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto((uint)native)) return false;
        if ((uint)native == 565 && IndependentlyLegal565(row, actor, enemy)) return false;
        XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRangeOrSightRejected,row,(uint)native);
        return true;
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
        if ((uint)nativeRange == 565 && IndependentlyLegal565(row, actor, enemy)) return true;
        if (nativeRange != 0)
            XaiverLiveDiagnostics.Candidate(XaiverDecisionReason.NativeRangeOrSightRejected, row, (uint)nativeRange);
        return nativeRange == 0;
    }
}
