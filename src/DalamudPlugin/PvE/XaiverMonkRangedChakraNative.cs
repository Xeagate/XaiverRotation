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
        bool Reject(XaiverDecisionReason reason, uint status = 0)
        {
            XaiverLiveDiagnostics.Candidate(reason, row, status);
            return false;
        }
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.IsTraining ||
            Plugin.IsTeachingProbe || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Unconscious] || !Plugin.Condition[ConditionFlag.InCombat] ||
            actor.CurrentHp == 0 || actor.ClassJob.RowId != XaiverMonkRangedChakra.Job ||
            actor.GameObjectId != Plugin.ObjectTable.LocalPlayer?.GameObjectId)
            return Reject(XaiverDecisionReason.ClientBusy);
        if (Plugin.ObjectTable.SearchById(target.GameObjectId) is not IBattleNpc observed ||
            observed.Address != target.Address ||
            !(XaiverTargetSelector.CanContinueAuto(actor, target) ||
              (XaiverVisibleRangedEngagement.Active && XaiverVisibleRangedEngagement.RangedEngaged(actor,target))))
            return Reject(XaiverDecisionReason.MonkRangedTargetUnconfirmed);
        var distance = Vector2.Distance(new(actor.Position.X, actor.Position.Z), new(target.Position.X, target.Position.Z))
            - Math.Max(0, target.HitboxRadius);
        var chakra = Plugin.JobGauges.Get<MNKGauge>().Chakra;
        if (!XaiverMonkRangedChakra.MaySpend(true, true, true, true, false, false, actor.Level, chakra, distance))
            return Reject(chakra is < 5 or > 10 ? XaiverDecisionReason.MonkRangedGaugeUnavailable :
                XaiverMonkRangedChakra.ExpectedRow(actor.Level) == 0 ? XaiverDecisionReason.MonkRangedSkillUnverified :
                XaiverDecisionReason.PlannerRangeGate);
        var manager = ActionManager.Instance();
        var ui = UIState.Instance();
        if (manager == null) return Reject(XaiverDecisionReason.HostUnavailable);
        if (manager->ActionQueued) return Reject(XaiverDecisionReason.NativeQueuePending);
        if (!float.IsFinite(manager->AnimationLock)) return Reject(XaiverDecisionReason.NativeInvalidAnimationLock);
        if (manager->AnimationLock != 0) return Reject(XaiverDecisionReason.AnimationLock);
        if (actor.IsCasting) return Reject(XaiverDecisionReason.NativeCasting);
        if (ui == null || !ui->IsUnlockLinkUnlockedOrQuestCompleted(XaiverMonkRangedChakra.HowlingQuest))
            return Reject(XaiverDecisionReason.MonkRangedQuestUnverified);
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var data) || !sheet.TryGetRow(XaiverMonkRangedChakra.HowlingFist, out var root))
            return Reject(XaiverDecisionReason.MonkRangedSkillUnverified);
        bool Unlocked(GameAction a) => a.UnlockLink.RowId == 0 || ui->IsUnlockLinkUnlockedOrQuestCompleted(a.UnlockLink.RowId);
        if (!XaiverMonkRangedChakra.ExactAction(row, manager->GetAdjustedActionId(XaiverMonkRangedChakra.HowlingFist),
            actor.Level, data.ActionCategory.RowId, data.ClassJobCategory.RowId, data.ClassJobLevel,
            data.Cast100ms, data.Range, data.EffectRange, data.IsPlayerAction, data.IsPvP,
            data.CanTargetHostile, data.CanTargetSelf, data.TargetArea, data.AffectsPosition,
            XaiverLocalActionRows.Key(data) == (row == XaiverMonkRangedChakra.HowlingFist ? "Howling Fist" : "Enlightenment"),
            Unlocked(root) && Unlocked(data))) return Reject(XaiverDecisionReason.MonkRangedSkillUnverified);
        if (!XaiverNativeHostileRange.Allows(row, target.GameObjectId)) return false; // Existing native range/LoS code is recorded by that guard.
        if (manager->IsRecastTimerActive(ActionType.Action, row)) return Reject(XaiverDecisionReason.Recast);
        var status = manager->GetActionStatus(ActionType.Action, row, target.GameObjectId);
        return status == 0 || Reject(XaiverDecisionReason.NativeNotReady, status);
    }
}
