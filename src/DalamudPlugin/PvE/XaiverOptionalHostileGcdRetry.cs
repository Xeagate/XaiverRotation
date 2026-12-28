using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Only reviewed optional damage GCDs that have an existing, ready
/// ordinary combo alternative. This does not modify generic readiness, combo
/// ownership, submission, targeting, or the existing receipt lifetime.</summary>
internal static class XaiverOptionalHostileGcdRetry
{
    internal static unsafe bool ShouldYield(ActionManager* manager, XaiverActionRejectionBackoff receipt,
        uint row, ulong target, uint alternative, ulong alternativeTarget, long now,
        int gauge, int maximumAlternativeGain, bool protectedSequence)
    {
        if (Plugin.IsTraining || Plugin.IsTeachingProbe || manager == null ||
            protectedSequence || gauge is < 0 or > 100 || maximumAlternativeGain is < 0 or > 30 ||
            gauge + maximumAlternativeGain > 100 || target is 0 or 0xE000_0000 ||
            alternativeTarget != target || row == alternative ||
            !receipt.IsBlocked(row,target,now) || receipt.IsBlocked(alternative,target,now)) return false;
        if (Plugin.ObjectTable.LocalPlayer is not { } actor || actor.GameObjectId == target ||
            actor.Address == 0 || Plugin.ObjectTable.SearchById(target) is not IBattleNpc enemy ||
            enemy.Address == 0 || !XaiverPveTarget.CanDamage(enemy)) return false;
        var expected = row switch
        {
            3549 when alternative is 31 or 37 or 42 or 45 => (Job:21u,Level:54),
            7392 when alternative is 3617 or 3623 or 3632 => (Job:32u,Level:62),
            24380 when alternative is 24373 or 24374 or 24375 => (Job:39u,Level:60),
            _ => default,
        };
        // The caller supplies a conservative upper bound, never less than the
        // known plain combo gain. Blood Weapon adds its observed 10 on DRK.
        var minimumGain = expected.Job switch
        {
            21 => 20, 32 when alternative == 3632 => 20, 39 => 10, _ => 0,
        };
        if (expected.Job == 0 || actor.ClassJob.RowId != expected.Job || actor.Level < expected.Level ||
            maximumAlternativeGain < minimumGain) return false;
        var sheet = Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Action>();
        return sheet.TryGetRow(row,out var spend) && spend.ClassJobLevel == expected.Level &&
            sheet.TryGetRow(alternative,out var filler) &&
            Exact(spend,row) && Exact(filler,alternative) &&
            manager->GetAdjustedActionId(row) == row && manager->GetAdjustedActionId(alternative) == alternative &&
            XaiverNativeHostileRange.Allows(alternative,target) &&
            manager->GetActionStatus(ActionType.Action,alternative,target) == 0;

        bool Exact(global::Lumina.Excel.Sheets.Action a,uint id) =>
            a.RowId == id && a.ClassJobLevel <= actor.Level && a.IsPlayerAction && !a.IsRoleAction &&
            !a.IsPvP && !a.AffectsPosition && a.ActionCategory.RowId == 3 && a.CastType == 1 &&
            a.EffectRange == 0 && a.CanTargetHostile && !a.CanTargetSelf && !a.CanTargetParty &&
            !a.CanTargetAlliance && !a.CanTargetAlly && !a.TargetArea &&
            XaiverLocalActionRows.Key(a) is not null;
    }
}
