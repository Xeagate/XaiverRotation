using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Self-only preparation, separate from the combat session and its GCD tracking.</summary>
internal sealed class MonkPreparation
{
    private const ulong Self = 0xE000_0000;
    private long nextPoll;

    internal unsafe bool TryFormShift(IPlayerCharacter actor, long now)
    {
        if (now < nextPoll) return false;
        nextPoll = now + 200;
        var hasFormlessFist = false;
        var hasPerfectBalance = false;
        foreach (var status in actor.StatusList)
        {
            if (status.StatusId == XaiverMonkFormShift.FormlessFist) hasFormlessFist = true;
            if (status.StatusId == XaiverMonkFormShift.PerfectBalance) hasPerfectBalance = true;
        }
        if (!XaiverMonkFormShift.MayPrepare(actor.ClassJob.RowId, actor.Level,
                Plugin.Condition[ConditionFlag.InCombat], hasFormlessFist, hasPerfectBalance,
                XaiverTimelineExecutor.ReadCountdown()) ||
            actor.IsCasting || Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent])
            return false;

        const uint row = XaiverMonkFormShift.ActionRow;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var action) || !action.CanTargetSelf || action.CanTargetHostile ||
            action.TargetArea || XaiverLocalActionRows.Key(action) != "Form Shift")
            return false;

        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || !float.IsFinite(manager->AnimationLock) ||
            manager->AnimationLock != 0 || manager->GetAdjustedActionId(row) != row ||
            !Plugin.AllowsSkill(row, automaticBurst: false) ||
            manager->IsRecastTimerActive(ActionType.Action, row) ||
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, row, Self), row) != 0 ||
            Plugin.TrainingBlocksSubmission(row, "Form Shift", actor.GameObjectId))
            return false;

        // Allow the native acknowledgement and status observation to catch up.
        nextPoll = now + 2200;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, row, Self), row))
            return false;
        Plugin.Trace.Accepted(row, "Form Shift", now);
        return true;
    }
}
