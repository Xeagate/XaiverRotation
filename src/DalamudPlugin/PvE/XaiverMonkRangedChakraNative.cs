using System;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;
using Dalamud.Game.ClientState.JobGauge.Types;

namespace Xaiver.Dalamud;

internal static class XaiverMonkRangedChakraNative
{
    // A fresh exact native row and same current engaged enemy is required each
    // time. Neither the user preference nor a historical Chakra receipt is readiness.
    internal static unsafe bool ValidNow(IPlayerCharacter actor, IBattleNpc target, uint row)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.IsTraining ||
            Plugin.IsTeachingProbe || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Unconscious] || !Plugin.Condition[ConditionFlag.InCombat] ||
            actor.CurrentHp == 0 || actor.ClassJob.RowId != XaiverMonkRangedChakra.Job ||
            actor.GameObjectId != Plugin.ObjectTable.LocalPlayer?.GameObjectId ||
            Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed ||
            observed.Address != target.Address || !XaiverTargetSelector.CanContinueAuto(actor, target)) return false;
        var distance = Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(target.Position.X, target.Position.Z))
            - Math.Max(0, target.HitboxRadius);
        var chakra = Plugin.JobGauges.Get<MNKGauge>().Chakra;
        if (!XaiverMonkRangedChakra.MaySpend(true, true, true, true, false, false, actor.Level, chakra, distance)) return false;
        var manager = ActionManager.Instance();
        var ui = UIState.Instance();
        if (manager == null || manager->ActionQueued || !float.IsFinite(manager->AnimationLock) ||
            manager->AnimationLock != 0 || actor.IsCasting || ui == null || !ui->IsUnlockLinkUnlockedOrQuestCompleted(XaiverMonkRangedChakra.HowlingQuest)) return false;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var data) || !sheet.TryGetRow(XaiverMonkRangedChakra.HowlingFist, out var root)) return false;
        bool Unlocked(GameAction a) => a.UnlockLink.RowId == 0 || ui->IsUnlockLinkUnlockedOrQuestCompleted(a.UnlockLink.RowId);
        return XaiverMonkRangedChakra.ExactAction(row, manager->GetAdjustedActionId(XaiverMonkRangedChakra.HowlingFist),
            actor.Level, data.ActionCategory.RowId, data.ClassJobCategory.RowId, data.ClassJobLevel,
            data.Cast100ms, data.Range, data.EffectRange, data.IsPlayerAction, data.IsPvP,
            data.CanTargetHostile, data.CanTargetSelf, data.TargetArea, data.AffectsPosition,
            XaiverLocalActionRows.Key(data) == (row == XaiverMonkRangedChakra.HowlingFist ? "Howling Fist" : "Enlightenment"),
            Unlocked(root) && Unlocked(data)) &&
            XaiverNativeHostileRange.Allows(row, target.GameObjectId) &&
            !manager->IsRecastTimerActive(ActionType.Action, row) &&
            manager->GetActionStatus(ActionType.Action, row, target.GameObjectId) == 0;
    }
}
