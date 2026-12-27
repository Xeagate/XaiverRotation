using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverOverlayVisibilityTests
{
    internal static void Run()
    {
        var total = 0;
        foreach (var mode in Enum.GetValues<XaiverOverlayVisibilityMode>())
        foreach (var loggedIn in new[] { false, true })
        foreach (var combat in new[] { false, true })
        foreach (var bound in new[] { false, true })
        foreach (var bound56 in new[] { false, true })
        foreach (var bound95 in new[] { false, true })
        foreach (var manuallyOpen in new[] { false, true })
        foreach (var preview in new[] { false, true })
        {
            var isCombat = loggedIn && combat;
            var isDuty = loggedIn && (bound || bound56 || bound95);
            var expected = manuallyOpen && (preview || mode == XaiverOverlayVisibilityMode.Always ||
                (mode == XaiverOverlayVisibilityMode.CombatOnly && isCombat) ||
                (mode == XaiverOverlayVisibilityMode.DutyOnly && isDuty) ||
                (mode == XaiverOverlayVisibilityMode.CombatOrDuty && (isCombat || isDuty)));
            if (XaiverOverlayVisibility.Allows(mode, loggedIn, combat, bound, bound56, bound95, preview, manuallyOpen) != expected)
                throw new InvalidOperationException($"Visibility mismatch {mode}/{loggedIn}/{combat}/{bound}/{bound56}/{bound95}/{preview}/{manuallyOpen}");
            total++;
        }
        if (!XaiverOverlayVisibility.Allows((XaiverOverlayVisibilityMode)999, false, false, false, false, false) ||
            XaiverOverlayVisibility.ResolveHud(null, true) != XaiverOverlayVisibilityMode.CombatOnly ||
            XaiverOverlayVisibility.ResolveHud(null, false) != XaiverOverlayVisibilityMode.Always ||
            XaiverOverlayVisibility.ResolveHud(XaiverOverlayVisibilityMode.DutyOnly, true) != XaiverOverlayVisibilityMode.DutyOnly)
            throw new InvalidOperationException("Legacy migration, mode normalization or default incompatible.");
        Console.WriteLine($"PASS: {total} overlay draw conditions; combat/duty variants, logout, manual close/reopen, preview, migration and invalid mode.");
    }
}
