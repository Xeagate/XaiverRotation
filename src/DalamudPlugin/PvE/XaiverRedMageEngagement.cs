using System;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverRedMageEngagement
{
    internal static unsafe bool CanUse(ActionManager* manager, IPlayerCharacter original, ulong targetId, bool weave, uint gcdReference, int used, int localGcdMs)
    {
        const uint row = XaiverRedMageEngagementPolicy.Row;
        const uint manual = XaiverRedMageEngagementPolicy.ManualBackstepRow;
        if (manager == null || !weave || Plugin.IsTraining || Plugin.TimelineExecutor.Active ||
            Plugin.TimelinePlayback.IsArmed || !Plugin.Condition[ConditionFlag.InCombat] ||
            !Plugin.RedMageQuickOptions.Has(XaiverRedMageQuickOption.Engagement) ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor ||
            actor.GameObjectId != original.GameObjectId || actor.ClassJob.RowId != 35 || actor.Level < 40 ||
            (actor.StatusFlags & StatusFlags.IsCasting) != 0 ||
            Plugin.TargetManager.Target is not IBattleNpc target || target.GameObjectId != targetId ||
            targetId == 0 || (target.StatusFlags & StatusFlags.InCombat) == 0 || !XaiverPveTarget.CanDamage(target) ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0 ||
            !Plugin.AllowsSkill(row, row) || !LiveWeave()) return false;

        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var attack) || !sheet.TryGetRow(manual, out var backstep) ||
            !Exact(attack, false) || !Exact(backstep, true) ||
            attack.CooldownGroup != 10 || backstep.CooldownGroup != attack.CooldownGroup) return false;

        // Native recast status is read before the final shared-charge and exact-ID checks.
        if (manager->GetActionStatus(ActionType.Action, row, targetId) != 0) return false;
        var group = manager->GetRecastGroup((int)ActionType.Action, row);
        var manualGroup = manager->GetRecastGroup((int)ActionType.Action, manual);
        var max = ActionManager.GetMaxCharges(row, actor.Level);
        var manualMax = ActionManager.GetMaxCharges(manual, actor.Level);
        var charges = manager->GetCurrentCharges(row);
        var manualCharges = manager->GetCurrentCharges(manual);
        var adjusted = manager->GetAdjustedActionId(row);
        if (manager->GetAdjustedActionId(manual) != manual) return false;
        // Recheck dynamic native gates before taking the final actor/target sample.
        if (!LiveWeave() || Plugin.IsTraining || Plugin.TimelineExecutor.Active || Plugin.TimelinePlayback.IsArmed ||
            !Plugin.RedMageQuickOptions.Has(XaiverRedMageQuickOption.Engagement) ||
            !Plugin.Condition[ConditionFlag.InCombat] || !Plugin.AllowsSkill(row, row) ||
            manager->GetRecastGroup((int)ActionType.Action, row) != group ||
            manager->GetRecastGroup((int)ActionType.Action, manual) != manualGroup ||
            manager->GetCurrentCharges(row) != charges || manager->GetCurrentCharges(manual) != manualCharges ||
            manager->GetAdjustedActionId(manual) != manual ||
            manager->GetAdjustedActionId(row) != adjusted) return false;

        if (Plugin.TargetManager.Target is not IBattleNpc current || current.GameObjectId != targetId ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } currentActor ||
            currentActor.GameObjectId != actor.GameObjectId || currentActor.Level != actor.Level ||
            currentActor.ClassJob.RowId != 35 || (currentActor.StatusFlags & StatusFlags.IsCasting) != 0 ||
            !XaiverPveTarget.CanDamage(current) || (current.StatusFlags & StatusFlags.InCombat) == 0)
            return false;
        var distance = Vector2.Distance(new(currentActor.Position.X, currentActor.Position.Z),
            new(current.Position.X, current.Position.Z)) - Math.Max(0, current.HitboxRadius);
        return XaiverRedMageEngagementPolicy.MaySpend(35, currentActor.Level, true, weave, true,
            distance, adjusted, group, manualGroup, max, manualMax, charges, manualCharges);

        bool LiveWeave()
        {
            if (gcdReference == 0 || manager->ActionQueued || !float.IsFinite(manager->AnimationLock) ||
                manager->AnimationLock > 0 || !manager->IsRecastTimerActive(ActionType.Action, gcdReference)) return false;
            var recast = manager->GetRecastTime(ActionType.Action, gcdReference);
            var elapsed = manager->GetRecastTimeElapsed(ActionType.Action, gcdReference);
            return float.IsFinite(recast) && float.IsFinite(elapsed) && elapsed >= 0 &&
                XaiverWeaveBudget.CanWeave(used, recast - elapsed,
                    recast < 2.2f || localGcdMs is > 0 and < 2200, manager->AnimationLock);
        }

        static bool Exact(GameAction a, bool movement) =>
            a.ClassJob.RowId == 35 && a.ClassJobCategory.RowId == 112 && !a.IsPvP && !a.IsRoleAction &&
            a.ClassJobLevel == 40 && a.UnlockLink.RowId == 0 && a.ActionCategory.RowId == 4 &&
            a.AffectsPosition == movement && a.MaxCharges == 2 && a.Recast100ms == 350;
    }
}
