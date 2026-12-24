using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Xaiver.Dalamud;

/// <summary>Read-only native range / line-of-sight proof for the actual hostile action row.</summary>
internal static class XaiverNativeHostileRange
{
    internal const int RejectionRetryMilliseconds = 500;
    internal static unsafe bool Allows(uint row, ulong target)
    {
        if (row == 0 || target == 0) return false;
        if (target == 0xE000_0000) return true; // Existing self-centred actions keep their own footprint checks.
        var actor = Plugin.ObjectTable.LocalPlayer;
        if (actor is null || actor.Address == 0) return false;
        if (target == actor.GameObjectId) return true;
        var obj = Plugin.ObjectTable.SearchById(target);
        if (obj is null || obj.Address == 0) return false;
        if (obj is not IBattleNpc enemy) return true; // Keep existing friendly/self utility route.
        return enemy.IsTargetable && enemy.CurrentHp > 0 &&
            ActionManager.GetActionInRangeOrLoS(row, (NativeGameObject*)actor.Address,
                (NativeGameObject*)enemy.Address) == 0;
    }
}
