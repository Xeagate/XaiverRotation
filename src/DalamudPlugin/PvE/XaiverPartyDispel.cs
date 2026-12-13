using System;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Explicit recipient IDs only; neither branch changes the player's target.
// Called from the existing healer GCD or bard weave, never a new update loop.
internal sealed class XaiverPartyDispel
{
    private readonly XaiverDispelPolicy policy = new();

    internal void Reset() => policy.Reset();

    internal unsafe XaiverDispelCandidate Find(ActionManager* manager, uint expectedJob)
    {
        if (manager == null || !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0, IsCasting: false } actor ||
            actor.ClassJob.RowId != expectedJob || !Plugin.RotationEnabledFor(expectedJob))
            return default;
        var enabled = expectedJob == 23
            ? Plugin.BardQuickOptions.Has(XaiverBardQuickOption.AutoPaean)
            : XaiverDispelPolicy.Enabled(expectedJob, Plugin.SavedJobOptionConfiguration?.AutoEsunaJobs);
        var row = XaiverDispelPolicy.ActionFor(expectedJob, actor.Level, enabled,
            Plugin.Condition[ConditionFlag.InCombat], Plugin.ClientState.IsPvP);
        var now = Environment.TickCount64;
        if (row == 0 || !Plugin.AllowsSkill(row) ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock > 0 || Plugin.WaitingForActionConfirmation(manager, now) ||
            manager->GetAdjustedActionId(row) != row || manager->IsRecastTimerActive(ActionType.Action, row) ||
            !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(row, out var action) ||
            XaiverLocalActionRows.Key(action) is null || action.ClassJobLevel > actor.Level ||
            ActionManager.GetAdjustedCastTime(ActionType.Action, row) != 0)
            return default;
        if (row == XaiverDispelPolicy.Esuna &&
            (actor.StatusList.Any(s => s.StatusId == 167) ||
                (expectedJob == 40 && Plugin.JobGauges.Get<SGEGauge>().Eukrasia)))
            return default;

        var statuses = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Status>();
        var best = default(XaiverDispelCandidate);
        Inspect(actor);
        for (var i = 0; i < Math.Min(8, Plugin.PartyList.Length); ++i)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId != actor.GameObjectId)
                Inspect(ally);
        return best;

        void Inspect(IPlayerCharacter member)
        {
            var distance = Vector3.Distance(actor.Position, member.Position);
            if (!XaiverDispelPolicy.Eligible(member.GameObjectId, member.CurrentHp, member.MaxHp, distance,
                    member.IsTargetable, (member.StatusFlags & StatusFlags.Hostile) != 0)) return;
            foreach (var status in member.StatusList)
            {
                if (status.StatusId == 0 || !statuses.TryGetRow(status.StatusId, out var data) ||
                    !XaiverDispelPolicy.Removable(data.CanDispel, status.RemainingTime)) continue;
                var candidate = new XaiverDispelCandidate(expectedJob, actor.GameObjectId, Plugin.ClientState.TerritoryType,
                    member.GameObjectId, status.StatusId, status.SourceId, status.RemainingTime, distance,
                    XaiverDispelPolicy.Priority(data.Icon, status.RemainingTime), now);
                if (policy.Allows(candidate) && XaiverDispelPolicy.Prefer(candidate, best) &&
                    manager->GetActionStatus(ActionType.Action, row, candidate.Target) == 0)
                    best = candidate;
            }
        }
    }

    internal unsafe bool Confirm(ActionManager* manager, XaiverDispelCandidate plan, uint row, ulong target) =>
        target != 0 && target == plan.Target &&
        row == (plan.Job == 23 ? XaiverDispelPolicy.Paean : XaiverDispelPolicy.Esuna) &&
        policy.Confirm(plan, Find(manager, plan.Job));

    internal void Accepted(XaiverDispelCandidate plan, long now) => policy.Accepted(plan, now);
}
