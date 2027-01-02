namespace XaiverRotation.Engine;

/// <summary>A condition on drawing only; the manually opened window and action runtime remain separate.</summary>
public enum XaiverOverlayVisibilityMode
{
    Always = 0,
    CombatOnly = 1,
    DutyOnly = 2,
    CombatOrDuty = 3,
}

public static class XaiverOverlayVisibility
{
    public static XaiverOverlayVisibilityMode Normalize(XaiverOverlayVisibilityMode mode) =>
        Enum.IsDefined(mode) ? mode : XaiverOverlayVisibilityMode.Always;

    // A legacy HUD bool is used only when no explicit mode has been assigned.
    public static XaiverOverlayVisibilityMode ResolveHud(XaiverOverlayVisibilityMode? explicitMode, bool legacyCombatOnly) =>
        Normalize(explicitMode ?? (legacyCombatOnly ? XaiverOverlayVisibilityMode.CombatOnly : XaiverOverlayVisibilityMode.Always));

    public static bool InGame(bool loggedIn, bool localPlayerReady, bool transitioning) =>
        loggedIn && localPlayerReady && !transitioning;

    public static bool Allows(XaiverOverlayVisibilityMode mode, bool loggedIn, bool localPlayerReady,
        bool transitioning, bool inCombat, bool boundByDuty, bool boundByDuty56, bool boundByDuty95,
        bool preview = false, bool manuallyOpen = true, bool offlinePreview = false)
    {
        if (!manuallyOpen || transitioning) return false;
        // Only a separately requested, non-live offline locator may bypass login.
        if (!InGame(loggedIn, localPlayerReady, transitioning))
            return !loggedIn && !localPlayerReady && preview && offlinePreview;
        if (preview && !offlinePreview) return true;
        var combat = inCombat;
        var duty = boundByDuty || boundByDuty56 || boundByDuty95;
        return Normalize(mode) switch
        {
            XaiverOverlayVisibilityMode.CombatOnly => combat,
            XaiverOverlayVisibilityMode.DutyOnly => duty,
            XaiverOverlayVisibilityMode.CombatOrDuty => combat || duty,
            _ => true,
        };
    }
}
