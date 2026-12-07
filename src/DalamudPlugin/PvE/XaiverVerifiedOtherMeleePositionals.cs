using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Native action validation for manual-mode movement, separate from visual forecasts.</summary>
internal static class XaiverVerifiedOtherMeleePositionals
{
    internal static string? Read(IPlayerCharacter actor, IBattleNpc target)
    {
        var job = actor.ClassJob.RowId;
        if (job == 22)
        {
            var skill = XaiverManualPositionalPreview.ReadVerifiedDragoonPositional(actor, target, out var exact);
            return exact != 0 && Plugin.AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(exact), exact)
                ? skill : null;
        }

        var candidate = XaiverManualPositionalPreview.Read(actor, target);
        return IsNativeUsable(job, candidate, target.GameObjectId) ? candidate : null;
    }

    internal static unsafe bool IsNativeUsable(uint job, string? candidate, ulong target)
    {
        var manager = ActionManager.Instance();
        if (manager == null || candidate is null || target == 0) return false;
        var (first, other) = XaiverOtherMeleePositionalPolicy.Roots(job, candidate);
        return Verify(manager, candidate, target, first) || Verify(manager, candidate, target, other);
    }

    private static unsafe bool Verify(ActionManager* manager, string candidate, ulong target, uint root)
    {
        if (root == 0) return false;
        var exact = manager->GetAdjustedActionId(root);
        return XaiverPveActionIdentity.Key(exact) == candidate && Plugin.AllowsSkill(root, exact) &&
            manager->GetActionStatus(ActionType.Action, exact, target,
                XaiverOtherMeleePositionalPolicy.RequiresOwnRecast(candidate)) == 0;
    }
}
