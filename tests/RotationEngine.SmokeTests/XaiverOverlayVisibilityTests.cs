using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverOverlayVisibilityTests
{
    internal static void Run()
    {
        var total = 0;
        foreach (var mode in Enum.GetValues<XaiverOverlayVisibilityMode>())
        foreach (var loggedIn in new[] { false, true })
        foreach (var localReady in new[] { false, true })
        foreach (var transitioning in new[] { false, true })
        foreach (var offlinePreview in new[] { false, true })
        foreach (var combat in new[] { false, true })
        foreach (var bound in new[] { false, true })
        foreach (var bound56 in new[] { false, true })
        foreach (var bound95 in new[] { false, true })
        foreach (var manuallyOpen in new[] { false, true })
        foreach (var preview in new[] { false, true })
        {
            var isCombat = loggedIn && combat;
            var isDuty = loggedIn && (bound || bound56 || bound95);
            var gameReady = loggedIn && localReady && !transitioning;
            var expected = manuallyOpen && !transitioning && (gameReady ? ((preview && !offlinePreview) || mode == XaiverOverlayVisibilityMode.Always ||
                (mode == XaiverOverlayVisibilityMode.CombatOnly && isCombat) ||
                (mode == XaiverOverlayVisibilityMode.DutyOnly && isDuty) ||
                (mode == XaiverOverlayVisibilityMode.CombatOrDuty && (isCombat || isDuty))) : !loggedIn && !localReady && preview && offlinePreview);
            if (XaiverOverlayVisibility.Allows(mode, loggedIn, localReady, transitioning, combat, bound, bound56, bound95, preview, manuallyOpen, offlinePreview) != expected)
                throw new InvalidOperationException($"Visibility mismatch {mode}/{loggedIn}/{localReady}/{transitioning}/{offlinePreview}/{combat}/{bound}/{bound56}/{bound95}/{preview}/{manuallyOpen}");
            total++;
        }
        if (XaiverOverlayVisibility.Allows((XaiverOverlayVisibilityMode)999, false, false, false, false, false, false, false) ||
            !XaiverOverlayVisibility.Allows((XaiverOverlayVisibilityMode)999, true, true, false, false, false, false, false) ||
            XaiverOverlayVisibility.ResolveHud(null, true) != XaiverOverlayVisibilityMode.CombatOnly ||
            XaiverOverlayVisibility.ResolveHud(null, false) != XaiverOverlayVisibilityMode.Always ||
            XaiverOverlayVisibility.ResolveHud(XaiverOverlayVisibilityMode.DutyOnly, true) != XaiverOverlayVisibilityMode.DutyOnly)
            throw new InvalidOperationException("Legacy migration, mode normalization or default incompatible.");
        Console.WriteLine($"PASS: {total} overlay draw conditions; combat/duty variants, logout, manual close/reopen, preview, migration and invalid mode.");
    }
}
