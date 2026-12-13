using System;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Opt-in, in-memory, same encounter/actor/target pilot for the two limited jobs only.</summary>
internal sealed class LimitedJobCombatPilot
{
    private XaiverAutoRun run;
    private long nextAttempt;
    internal bool IsArmed => run.IsValid;

    internal bool TryArm()
    {
        Stop();
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out _, out var target) ||
            Plugin.TargetManager.Target?.GameObjectId != target?.GameObjectId ||
            XaiverLimitedJobs.Find(current.Job) is null ||
            !XaiverLimitedJobPilot.AllowsTerritory(current.Territory)) return false;
        run = current;
        return true;
    }

    internal void Stop()
    {
        run = default;
        nextAttempt = 0;
    }

    private static bool CanRun() => !Plugin.Transitioning && !Plugin.ViewingCutscene && !Plugin.IsTraining &&
        !Plugin.Condition[ConditionFlag.Unconscious];

    internal unsafe void Update(long now)
    {
        if (!IsArmed) return;
        if (!CanRun() || !XaiverPveTarget.TryObserve(out var current, out var actor, out var target) ||
            current != run || actor is null || target is null ||
            Plugin.TargetManager.Target?.GameObjectId != run.Target)
        {
            Stop();
            return;
        }
        if (now < nextAttempt || actor.Address == nint.Zero || target.Address == nint.Zero) return;
        nextAttempt = now + 100;
        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0 ||
            (actor.StatusFlags & StatusFlags.IsCasting) != 0) return;

        var actions = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        bool Ready(uint row) =>
            actions.TryGetRow(row, out var action) && action.ClassJob.RowId == current.Job &&
            action.CanTargetHostile && !action.IsPvP && action.ClassJobLevel <= actor.Level &&
            manager->GetAdjustedActionId(row) == row && Plugin.AllowsSkill(row) &&
            ActionManager.GetActionInRangeOrLoS(row, (NativeGameObject*)actor.Address, (NativeGameObject*)target.Address) == 0 &&
            manager->GetActionStatus(ActionType.Action, row, run.Target) == 0;

        uint choice;
        if (current.Job == XaiverLimitedJobs.BlueMageRow)
        {
            Span<uint> equipped = stackalloc uint[XaiverLimitedJobPilot.BlueMageSlotCount];
            for (var slot = 0; slot < equipped.Length; slot++)
                equipped[slot] = manager->GetActiveBlueMageActionInSlot(slot);
            var waning = actor.StatusList.Any(status => status.StatusId == XaiverLimitedJobPilot.WaningNocturne);
            choice = XaiverLimitedJobPilot.BlueMage(equipped, waning, Ready);
        }
        else if (current.Job == XaiverLimitedJobs.BeastmasterRow)
        {
            // Check the typed host gauge is actually initialized for this job even though the
            // basic combo does not spend or need to infer either owner's or familiar's TP.
            var gauges = JobGaugeManager.Instance();
            if (gauges == null || gauges->CurrentGauge == null || gauges->ClassJobId != current.Job) return;
            choice = XaiverLimitedJobPilot.Beastmaster(actor.Level, manager->Combo.Action, manager->Combo.Timer, Ready);
        }
        else
            return;

        if (choice == 0 || !actions.TryGetRow(choice, out var selected)) return;
        var name = selected.Name.ToString();
        if (Plugin.TrainingBlocksSubmission(choice, name, run.Target)) return;
        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, choice, run.Target), choice)) return;
        nextAttempt = now + 250;
        Plugin.Trace.Accepted(choice, name, now);
    }
}
