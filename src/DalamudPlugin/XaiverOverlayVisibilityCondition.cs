using Dalamud.Game.ClientState.Conditions;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>DrawConditions adapter only. Never changes IsOpen, rotation mode, layout or any timeline state.</summary>
internal static class XaiverOverlayVisibilityCondition
{
    private static bool UnsafeContext => Plugin.Transitioning || Plugin.Condition[ConditionFlag.LoggingOut] ||
        Plugin.Condition[ConditionFlag.CreatingCharacter];

    private static bool LocalPlayerReady =>
        Plugin.ObjectTable.LocalPlayer is { Address: not 0, ClassJob.RowId: > 0 } player &&
        player.GameObjectId is not (0 or 0xE0000000);

    internal static bool InGame =>
        XaiverOverlayVisibility.InGame(Plugin.ClientState.IsLoggedIn, LocalPlayerReady, UnsafeContext);

    internal static bool CanPreviewOffline =>
        !Plugin.ClientState.IsLoggedIn && Plugin.ObjectTable.LocalPlayer is null && !UnsafeContext;

    internal static bool Allows(XaiverOverlayVisibilityMode mode, bool manuallyOpen, bool preview = false,
        bool offlinePreview = false) =>
        XaiverOverlayVisibility.Allows(mode, Plugin.ClientState.IsLoggedIn, LocalPlayerReady, UnsafeContext,
            Plugin.Condition[ConditionFlag.InCombat], Plugin.Condition[ConditionFlag.BoundByDuty],
            Plugin.Condition[ConditionFlag.BoundByDuty56], Plugin.Condition[ConditionFlag.BoundByDuty95],
            preview, manuallyOpen, offlinePreview && CanPreviewOffline);
}
