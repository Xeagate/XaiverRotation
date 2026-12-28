using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Read-only quest-locked rank recovery; never submits an action.</summary>
internal static class XaiverTankQuestSyncNative
{
    private const uint RiotBlade = 15;
    private const uint RageOfHalone = 21;
    private const uint RoyalAuthority = 3539;

    internal static unsafe bool ReadyRageAfterLockedRoyal(ActionManager* manager, IPlayerCharacter actor,
        IBattleNpc target, uint configuredRage, uint configuredRoyal)
    {
        if (manager == null || actor.ClassJob.RowId != 19 || actor.Level < 60 ||
            configuredRage != RageOfHalone || configuredRoyal != RoyalAuthority ||
            manager->Combo.Timer <= 0 || manager->Combo.Action != RiotBlade ||
            target.GameObjectId == 0 || !XaiverPveTarget.CanDamage(target)) return false;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        var ui = UIState.Instance();
        if (!sheet.TryGetRow(RoyalAuthority, out var royal) || !sheet.TryGetRow(RageOfHalone, out var rage) ||
            XaiverLocalActionRows.Key(royal) != "Royal Authority" || XaiverLocalActionRows.Key(rage) != "Rage of Halone" ||
            royal.IsPvP || rage.IsPvP || royal.ClassJobLevel > actor.Level || rage.ClassJobLevel > actor.Level ||
            royal.UnlockLink.RowId == 0 || ui == null) return false;
        // Unknown/missing quest evidence is not permission to downgrade an unlocked rank.
        if (ui->IsUnlockLinkUnlockedOrQuestCompleted(royal.UnlockLink.RowId) ||
            (rage.UnlockLink.RowId != 0 && !ui->IsUnlockLinkUnlockedOrQuestCompleted(rage.UnlockLink.RowId))) return false;
        return manager->GetAdjustedActionId(RageOfHalone) == RageOfHalone &&
            Plugin.AllowsSkill(RageOfHalone, RoyalAuthority) && Plugin.AllowsSkill(RageOfHalone) &&
            XaiverNativeHostileRange.Allows(RageOfHalone, target.GameObjectId) &&
            !manager->IsRecastTimerActive(ActionType.Action, RageOfHalone) &&
            manager->GetActionStatus(ActionType.Action, RageOfHalone, target.GameObjectId) == 0;
    }
}
