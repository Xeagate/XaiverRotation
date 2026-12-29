using System;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only lookahead: relax only the shared GCD for the teaching probe.</summary>
internal static unsafe class XaiverTeachingForecast
{
    private enum Phase { None, Weave, Gcd }
    [ThreadStatic] private static Phase phase;
    [ThreadStatic] private static int sharedGroup;
    internal static bool Active => phase != Phase.None;
    internal static bool Weave => phase == Phase.Weave;
    internal static bool Gcd => phase == Phase.Gcd;

    internal static void Run(Action forecast, bool weave)
    {
        var prior = (phase, sharedGroup);
        (phase, sharedGroup) = (weave ? Phase.Weave : Phase.Gcd, -1);
        try { forecast(); }
        finally { (phase, sharedGroup) = prior; }
    }

    internal static float WeaveRemaining(float remaining, float animationLock) =>
        Weave ? XaiverActionCadence.ProjectWeaveRemaining(remaining, animationLock) : remaining;

    internal static float WeaveLock(float animationLock) => Weave ? 0 : animationLock;

    internal static bool NextGcd(ActionManager* manager, uint reference)
    {
        if (!Gcd || reference == 0) return false;
        sharedGroup = manager->GetRecastGroup((int)ActionType.Action, reference);
        return sharedGroup >= 0;
    }

    internal static bool Ready(ActionManager* manager, uint row, ulong target)
    {
        if (XaiverOrdinaryGcdQueue.Active && XaiverOrdinaryGcdQueue.Ready(manager, row, target)) return true;
        if (!Gcd || sharedGroup < 0 || row == 0) return false;
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var secondary = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        if (primary != sharedGroup && secondary != sharedGroup) return false;
        var specific = primary == sharedGroup ? secondary : primary;
        var machinistTool = XaiverMachinistToolChargeNative.IsTool(row);
        if (machinistTool && (Plugin.ObjectTable.LocalPlayer is not { } local || local.ClassJob.RowId != 31 ||
            !XaiverMachinistToolChargeNative.HasUsableCharge(manager, row, local.Level, sharedGroup))) return false;
        if (specific >= 0 && specific != sharedGroup)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || (cooldown->IsActive && !machinistTool &&
                (Plugin.ObjectTable.LocalPlayer is not { } player || ActionManager.GetMaxCharges(row, player.Level) <= 1 ||
                 manager->GetCurrentCharges(row) == 0)))
                return false;
        }
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }
}
