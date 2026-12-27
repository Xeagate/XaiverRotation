using Dalamud.Game.ClientState.Conditions;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>DrawConditions adapter only. Never changes IsOpen, rotation mode, layout or any timeline state.</summary>
internal static class XaiverOverlayVisibilityCondition
{
    internal static bool Allows(XaiverOverlayVisibilityMode mode, bool manuallyOpen, bool preview = false) =>
        XaiverOverlayVisibility.Allows(mode, Plugin.ClientState.IsLoggedIn,
            Plugin.Condition[ConditionFlag.InCombat], Plugin.Condition[ConditionFlag.BoundByDuty],
            Plugin.Condition[ConditionFlag.BoundByDuty56], Plugin.Condition[ConditionFlag.BoundByDuty95], preview, manuallyOpen);
}
