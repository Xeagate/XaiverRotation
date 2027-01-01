using System;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only alternate starter proof for an explicitly selected out-of-combat tank target.
/// The controller retains the sole selected-pull sender and all of its opt-in, timeline and countdown gates.</summary>
internal static class XaiverSelectedPullRanged
{
    private static (uint Starter, uint Row, string Key, uint Category) Rows(uint job) => job switch
    {
        19 => (9,24,"Shield Lob",3),
        21 => (31,46,"Tomahawk",3),
        32 => (3617,3624,"Unmend",2),
        37 => (16137,16143,"Lightning Shot",3),
        _ => (0,0,"",0),
    };

    internal static unsafe uint Ready(ActionManager* manager, IPlayerCharacter actor, IBattleNpc enemy,
        uint starter, uint adjustedStarter, uint starterRange, long now)
    {
        var rows = Rows(actor.ClassJob.RowId);
        if (manager == null || rows.Row == 0 || starter != rows.Starter || adjustedStarter != starter ||
            !XaiverOrdinaryHostileRangePolicy.IsConfirmedNativeVeto(starterRange) || actor.Level < 15 ||
            Plugin.IsTraining || Plugin.IsTeachingProbe || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.Condition[ConditionFlag.Unconscious] || actor.CurrentHp == 0 || actor.Address == 0 || actor.IsCasting ||
            Plugin.ObjectTable.LocalPlayer is not { } local || local.GameObjectId != actor.GameObjectId ||
            local.Address != actor.Address || local.Level != actor.Level || local.ClassJob.RowId != actor.ClassJob.RowId || local.CurrentHp == 0 ||
            enemy.GameObjectId is 0 or 0xE0000000 || enemy.Address == 0 ||
            Plugin.TargetManager.Target is not IBattleNpc selected || selected.GameObjectId != enemy.GameObjectId || selected.Address != enemy.Address ||
            Plugin.ObjectTable.SearchById(enemy.GameObjectId) is not IBattleNpc fresh || fresh.Address != enemy.Address ||
            !XaiverPveTarget.IsTeachingTarget(fresh) || XaiverPveTarget.HasConfirmedInvulnerability(fresh) ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0 ||
            Plugin.WaitingForActionConfirmation(manager,now) || !float.IsFinite(fresh.HitboxRadius) || fresh.HitboxRadius < 0)
            return 0;
        // The affirmative native melee veto is authoritative, even if a UI or geometric reading says 1.7–2.63y. No scanning, retargeting or movement.
        var planar=Vector2.Distance(new(local.Position.X,local.Position.Z),new(fresh.Position.X,fresh.Position.Z))-fresh.HitboxRadius;
        var full=Vector3.Distance(local.Position,fresh.Position)-fresh.HitboxRadius;
        if (!float.IsFinite(planar) || !float.IsFinite(full) || planar < 0 || full > 20) return 0;
        if (!Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>().TryGetRow(rows.Row,out var data) ||
            data.RowId!=rows.Row || data.ClassJobLevel != 15 || data.ActionCategory.RowId!=rows.Category ||
            data.IsPvP || !data.IsPlayerAction || data.IsRoleAction || data.AffectsPosition || data.TargetArea ||
            !data.CanTargetHostile || data.CanTargetSelf || data.CanTargetParty || data.CanTargetAlliance || data.CanTargetAlly ||
            data.Cast100ms != 0 || data.CastType!=1 || data.EffectRange!=0 || data.Range!=20 || XaiverLocalActionRows.Key(data)!=rows.Key ||
            manager->GetAdjustedActionId(rows.Row)!=rows.Row || !Plugin.AllowsSkill(rows.Row)) return 0;
        if(data.UnlockLink.RowId != 0 && (UIState.Instance()==null || !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(data.UnlockLink.RowId))) return 0;
        return !manager->IsRecastTimerActive(ActionType.Action,rows.Row) &&
            manager->GetActionStatus(ActionType.Action,rows.Row,fresh.GameObjectId)==0 &&
            XaiverNativeHostileRange.SelectedPullAllows(rows.Row,local,fresh,
                (uint)ActionManager.GetActionInRangeOrLoS(rows.Row,(NativeGameObject*)local.Address,(NativeGameObject*)fresh.Address))
            ? rows.Row : 0;
    }
}
