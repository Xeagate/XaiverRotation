using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Self-only preparation, separate from the combat session and its GCD tracking.</summary>
internal sealed class MonkPreparation
{
    internal enum Result { None, Rejected, Meditation, FormShift }
    private const ulong Self = 0xE000_0000;
    private long nextPoll;

    internal unsafe Result TryPrepare(IPlayerCharacter actor, long now, bool formShiftEnabled, bool meditationEnabled)
    {
        if (now < nextPoll || actor.ClassJob.RowId != XaiverMonkFormShift.JobRow ||
            Plugin.Condition[ConditionFlag.InCombat] || actor.IsCasting ||
            Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent]) return Result.None;
        nextPoll = now + 150;
        var countdown = XaiverTimelineExecutor.ReadCountdown();
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock != 0) return Result.None;

        // Explicit selected-hostile Form Shift is prioritized. If already active
        // or temporarily unavailable, ordinary self-only Chakra preparation still runs.
        if (formShiftEnabled)
        {
            var hasFormlessFist = false;
            var hasPerfectBalance = false;
            foreach (var status in actor.StatusList)
            {
                if (status.StatusId == XaiverMonkFormShift.FormlessFist) hasFormlessFist = true;
                if (status.StatusId == XaiverMonkFormShift.PerfectBalance) hasPerfectBalance = true;
            }
            if (XaiverMonkFormShift.MayPrepare(actor.ClassJob.RowId, actor.Level,
                    Plugin.Condition[ConditionFlag.InCombat], hasFormlessFist, hasPerfectBalance, countdown))
            {
                const uint form = XaiverMonkFormShift.ActionRow;
                if (manager->GetAdjustedActionId(form) == form)
                {
                    var result=TrySelf(manager,actor,form,"Form Shift",now,Result.FormShift);
                    if(result!=Result.None)return result;
                }
            }
        }

        // Chakra is filled to five outside combat without selecting a hostile. The
        // same opt-out as the existing distant combat Meditation is respected.
        var chakra = Plugin.JobGauges.Get<MNKGauge>().Chakra;
        if (XaiverMonkMeditation.CanPrepare(meditationEnabled, actor.ClassJob.RowId,
                Plugin.Condition[ConditionFlag.InCombat], actor.Level, chakra, countdown))
        {
            var root = XaiverMonkMeditation.Steeled;
            var adjusted = manager->GetAdjustedActionId(root);
            var name = adjusted switch
            {
                XaiverMonkMeditation.Steeled => "Steeled Meditation",
                XaiverMonkMeditation.Forbidden => "Forbidden Meditation",
                _ => null,
            };
            if (name is not null && Plugin.AllowsSkill(root, adjusted, automaticBurst: false))
            {
                var result = TrySelf(manager, actor, adjusted, name, now, Result.Meditation);
                if (result != Result.None) return result;
            }
        }

        return Result.None;
    }

    private unsafe Result TrySelf(ActionManager* manager, IPlayerCharacter actor, uint row, string name, long now, Result accepted)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var action) || action.IsPvP || !action.CanTargetSelf || action.CanTargetHostile ||
            action.TargetArea || XaiverLocalActionRows.Key(action) != name ||
            !Plugin.AllowsSkill(row, automaticBurst: false) ||
            manager->IsRecastTimerActive(ActionType.Action, row) ||
            XaiverLiveDiagnostics.Readiness(manager->GetActionStatus(ActionType.Action, row, Self), row) != 0 ||
            Plugin.TrainingBlocksSubmission(row, name, actor.GameObjectId)) return Result.None;
        // Rejecting one native action does not permit a second sender this frame.
        nextPoll = now + (accepted == Result.FormShift ? 2200 : 350);
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, row, Self), row))
            return Result.Rejected;
        Plugin.Trace.Accepted(row, name, now);
        return accepted;
    }
}
