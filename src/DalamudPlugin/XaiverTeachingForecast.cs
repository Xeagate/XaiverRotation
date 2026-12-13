using System;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only lookahead: project recasts only to the next proven teaching slot.</summary>
internal static unsafe class XaiverTeachingForecast
{
    private enum Phase { None, Weave, Gcd, Position }
    [ThreadStatic] private static Phase phase;
    [ThreadStatic] private static int sharedGroup;
    internal static bool Active => phase != Phase.None;
    internal static bool Weave => phase == Phase.Weave;
    internal static bool Gcd => phase is Phase.Gcd or Phase.Position;

    internal static void Run(Action forecast, bool weave, bool positionOnly = false)
    {
        var prior = (phase, sharedGroup);
        (phase, sharedGroup) = (positionOnly ? Phase.Position : weave ? Phase.Weave : Phase.Gcd, -1);
        try { forecast(); }
        finally { (phase, sharedGroup) = prior; }
    }

    internal static float WeaveRemaining(float remaining, float animationLock) =>
        Weave ? XaiverActionCadence.ProjectWeaveRemaining(remaining, animationLock) : remaining;

    internal static float WeaveLock(float animationLock) => Weave ? 0 : animationLock;

    internal static bool NextGcd(ActionManager* manager, uint reference)
    {
        if (!Active || reference == 0 || manager == null) return false;
        sharedGroup = manager->GetRecastGroup((int)ActionType.Action, reference);
        return Gcd && sharedGroup >= 0;
    }

    internal static bool Ready(ActionManager* manager, uint row, ulong target)
    {
        if (!Active || !Plugin.IsTeachingProbe || sharedGroup < 0 || row == 0 ||
            manager == null || manager->ActionQueued) return false;
        var primary = manager->GetRecastGroup((int)ActionType.Action, row);
        var secondary = manager->GetAdditionalRecastGroup(ActionType.Action, row);
        var separate = primary != sharedGroup && secondary != sharedGroup;
        if (Weave)
        {
            // A projected weave must have one unambiguous non-GCD timer. The job
            // planner still enforces its own weave count, costs and action priority.
            if (!separate || primary < 0 || (secondary >= 0 && secondary != primary))
                return false;
        }
        else if (separate) return false;
        var specific = primary == sharedGroup ? secondary : primary;
        if (specific >= 0 && specific != sharedGroup)
        {
            var cooldown = manager->GetRecastGroupDetail(specific);
            if (cooldown == null || (Weave && !cooldown->IsActive)) return false;
            if (cooldown->IsActive)
            {
                if (Plugin.ObjectTable.LocalPlayer is not { } player) return false;
                var max = (int)ActionManager.GetMaxCharges(row, player.Level);
                if (max > 1 && manager->GetCurrentCharges(row) > 0)
                {
                    // Already usable charges belong to the normal weave handler.
                    if (Weave) return false;
                }
                else
                {
                    if (phase == Phase.Position || player.IsCasting || !Plugin.AllowsSkill(row) ||
                        manager->LastUsedActionSequence != manager->LastHandledActionSequence) return false;
                    var shared = manager->GetRecastGroupDetail(sharedGroup);
                    if (shared == null || !shared->IsActive ||
                        !XaiverHotbarTeachingPolicy.OwnRecastFitsSlot(Weave, shared->Total, shared->Elapsed,
                            manager->AnimationLock, cooldown->Total, cooldown->Elapsed, max,
                            max > 1 ? ActionManager.GetAdjustedRecastTime(ActionType.Action, row) / 1000f : 0))
                        return false;
                }
            }
        }
        // The native call still checks target, range, resources, level and state.
        return manager->GetActionStatus(ActionType.Action, row, target, false) == 0;
    }
}
