using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace Xaiver.Dalamud;

internal static class XaiverPveTarget
{
    private static bool classificationUnavailable;

    internal static bool TryObserve(out XaiverAutoRun run, out IPlayerCharacter? actor, out IBattleNpc? target)
        => TryObserve(XaiverTargetPriority.Manual, 0, out run, out actor, out target);

    internal static bool TryObserve(XaiverTargetPriority priority, ulong previousTarget,
        out XaiverAutoRun run, out IPlayerCharacter? actor, out IBattleNpc? target)
    {
        run = default;
        actor = null;
        target = null;
        var loggedIn = Plugin.ClientState.IsLoggedIn;
        var pvp = Plugin.ClientState.IsPvP;
        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        if (!loggedIn || pvp || !inCombat ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            XaiverTargetSelector.Select(player, priority, previousTarget) is not { } enemy)
            return false;

        run = new(player.ClassJob.RowId, player.GameObjectId, enemy.GameObjectId, Plugin.ClientState.TerritoryType);
        if (!run.IsValid) return false;
        actor = player;
        target = enemy;
        return true;
    }

    internal static bool IsAttackable(IBattleNpc enemy) => IsEnemy(enemy, true);

    // Do not remove this NPC from cast/mitigation/encounter observations.
    internal static bool CanDamage(IBattleNpc enemy) => IsAttackable(enemy) && !HasConfirmedInvulnerability(enemy);

    internal static bool HasConfirmedInvulnerability(IBattleNpc enemy)
    {
        if (!IsEnemy(enemy, false)) return false;
        foreach (var status in enemy.StatusList)
        {
            if (!XaiverVerifiedStatusGate.InvulnerabilityId(status.StatusId)) continue;
            var sheet = Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.Status>();
            if (sheet.TryGetRow(status.StatusId, out var row) &&
                XaiverVerifiedStatusGate.InvulnerabilityBlocks(status.StatusId, status.RemainingTime,
                    verifiedRow: true, permanent: row.IsPermanent, hostileNpc: true))
                return true;
        }
        return false;
    }

    // Teaching can inspect a selected enemy before the pull; attack paths still require combat.
    internal static bool IsTeachingTarget(IBattleNpc enemy) => IsEnemy(enemy, false);

    private static bool IsEnemy(IBattleNpc enemy, bool requireCombat)
    {
        // An unavailable native wrapper or the client's no-target sentinel is
        // not a hostile combat actor, even when old HP/Hostile flags remain.
        if (enemy.Address == 0 || XaiverTargetRanking.IsNoTarget(enemy.GameObjectId) ||
            Plugin.ObjectTable.LocalPlayer is not { Address: not 0 } local ||
            XaiverTargetRanking.IsNoTarget(local.GameObjectId)) return false;
        var flags = enemy.StatusFlags;
        if ((flags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
            return false;
        var flagged = (flags & StatusFlags.Hostile) != 0;
        var classified = !flagged && IsNativeEnemy(enemy);
        return XaiverPveTargetPolicy.Allows(Plugin.ClientState.IsLoggedIn, Plugin.ClientState.IsPvP,
            !requireCombat || Plugin.Condition[ConditionFlag.InCombat], local.CurrentHp > 0,
            enemy.CurrentHp > 0 && enemy.IsTargetable, flagged, classified);
    }

    private static unsafe bool IsNativeEnemy(IBattleNpc target)
    {
        if (classificationUnavailable || target.Address == nint.Zero)
            return false;
        try
        {
            return ActionManager.ClassifyTarget((NativeCharacter*)target.Address) == ActionManager.TargetCategory.Enemy;
        }
        catch (Exception ex)
        {
            // Keep the existing positive hostile-flag path when the optional client classifier is unavailable.
            classificationUnavailable = true;
            Plugin.Log.Warning(ex, "Xaiver PvE target classifier unavailable; refusing unknown targets.");
            return false;
        }
    }
}
