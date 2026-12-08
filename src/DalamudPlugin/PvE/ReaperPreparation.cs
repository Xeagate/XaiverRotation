using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed class ReaperPreparation
{
    private const ulong Self = 0xE000_0000;
    private readonly XaiverReaperSoulsowReset reset = new();
    private long nextPoll;

    private static bool Enabled(IPlayerCharacter? actor, bool controlsVisible) =>
        controlsVisible && actor?.ClassJob.RowId == XaiverReaperSoulsowReset.Job &&
        !Plugin.ClientState.IsPvP && Plugin.ClientState.IsLoggedIn && !Plugin.IsTraining &&
        !Plugin.Transitioning && !Plugin.ViewingCutscene &&
        Plugin.MeleeQuickOptions(XaiverReaperSoulsowReset.Job).Has(XaiverMeleeQuickOption.SoulsowReset);

    internal void Observe(IPlayerCharacter? actor, bool controlsVisible, bool wiped, long now)
    {
        var allowed = Enabled(actor, controlsVisible);
        reset.Observe(actor?.GameObjectId ?? 0, Plugin.ClientState.TerritoryType, allowed, wiped, now);
        if (!allowed) nextPoll = 0;
    }

    internal unsafe void TryPrepare(bool controlsVisible, long now)
    {
        if (now < nextPoll || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor ||
            !Enabled(actor, controlsVisible) || actor.IsCasting ||
            Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.TimelineExecutor.Active || Plugin.TimelinePlayback.IsArmed ||
            XaiverTimelineExecutor.ReadCountdown() is <= 3000)
            return;

        nextPoll = now + 180;
        const uint row = XaiverReaperSoulsowReset.Action;
        var hasSoulsow = false;
        // Read the player's own status list; the indefinite buff does not need a positive timer.
        foreach (var status in actor.StatusList)
            if (status.StatusId == XaiverReaperSoulsowReset.Status)
            {
                hasSoulsow = true;
                break;
            }
        if (!reset.CanPrepare(actor.GameObjectId, Plugin.ClientState.TerritoryType, actor.Level,
                alive: true, inCombat: false, hasSoulsow, now)) return;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        if (!sheet.TryGetRow(row, out var action) || action.IsPvP || !action.CanTargetSelf ||
            action.CanTargetHostile || action.TargetArea || XaiverLocalActionRows.Key(action) != "Soulsow")
            return;

        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued || Plugin.WaitingForActionConfirmation(manager, now) ||
            !float.IsFinite(manager->AnimationLock) ||
            manager->AnimationLock != 0 || manager->GetAdjustedActionId(row) != row ||
            !Plugin.AllowsSkill(row, automaticBurst: false) || manager->IsRecastTimerActive(ActionType.Action, row) ||
            manager->GetActionStatus(ActionType.Action, row, Self) != 0 ||
            Plugin.TrainingBlocksSubmission(row, "Soulsow", actor.GameObjectId))
            return;

        if (!XaiverLiveDiagnostics.SubmissionResult(manager->UseAction(ActionType.Action, row, Self), row))
            return;
        reset.Accepted(now);
        Plugin.Trace.Accepted(row, "Soulsow", now);
    }
}
