using System;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

/// <summary>Read-only lookahead: relax only the shared GCD for the teaching probe.</summary>
internal static unsafe class XaiverTeachingForecast
{
    [ThreadStatic] private static bool active;
    [ThreadStatic] private static int sharedGroup;
    internal static bool Active => active;

    internal static void Run(Action forecast)
    {
        var prior = (active, sharedGroup);
        (active, sharedGroup) = (true, -1);
        try { forecast(); }
        finally { (active, sharedGroup) = prior; }
    }

    internal static bool NextGcd(ActionManager* manager, uint reference)
    {
        if (!active || reference == 0) return false;
        sharedGroup = manager->GetRecastGroup((int)ActionType.Action, reference);
        return sharedGroup >= 0;
    }

    internal static bool Ready(ActionManager* manager, uint row, ulong target)
    {
        if (!active || sharedGroup < 0 || row == 0) return false;
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var secondary = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (primary != sharedGroup && secondary != sharedGroup) return false;
        var specific = primary == sharedGroup ? secondary : primary;
        if (specific >= 0 && specific != sharedGroup)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || (cooldown->IsActive &&
                (Plugin.ObjectTable.LocalPlayer is not { } player || ActionManager.GetMaxCharges(row, player.Level) <= 1 ||
                 manager->GetCurrentCharges(row) == 0)))
                return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }
}
