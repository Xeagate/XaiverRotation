using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverPresentationOptionsTests
{
    internal static void Run()
    {
        CheckNinjaPressFeedback();
        if (XaiverPresentationOptions.ScalePercent(0) != 100 ||
            XaiverPresentationOptions.ScalePercent(-1) != 80 ||
            XaiverPresentationOptions.ScalePercent(500) != 130 ||
            XaiverPresentationOptions.TextScalePercent(0) != 112 ||
            XaiverPresentationOptions.TextScalePercent(100) != 100 ||
            XaiverPresentationOptions.TextScalePercent(80) != 80 ||
            XaiverPresentationOptions.TextScalePercent(130) != 130 ||
            XaiverPresentationOptions.TextScalePercent(-1) != 80 ||
            XaiverPresentationOptions.TextScalePercent(500) != 130 ||
            Math.Abs(XaiverJobCombatWindowFit.FontScale * 1.12f - 1f) > .001f ||
            Math.Abs(XaiverPresentationOptions.Spacing(120, true) - .9f) > .001f ||
            XaiverPresentationOptions.Spacing(100, false) != 1)
            throw new Exception("Xaiver presentation defaults, scale clamp or compact layout changed.");

        var allModes = Enum.GetValues<XaiverFloatingMode>();
        foreach (var mode in allModes)
        foreach (var pvp in new[] { false, true })
        foreach (var training in new[] { false, true })
        {
            var expected = pvp ? XaiverModeIndicator.PvpOff :
                mode == XaiverFloatingMode.Off ? XaiverModeIndicator.Off :
                training ? XaiverModeIndicator.Practice :
                mode == XaiverFloatingMode.Auto ? XaiverModeIndicator.Auto : XaiverModeIndicator.Manual;
            if (XaiverPresentationOptions.Indicator(pvp, training, mode) != expected)
                throw new Exception("Mode notification and DTR indicator would disagree.");
            foreach (var previous in Enum.GetValues<XaiverModeIndicator>())
                if (XaiverPresentationOptions.Notify(previous, expected, false) ||
                    XaiverPresentationOptions.Notify(previous, expected, true) != (previous != expected) ||
                    XaiverPresentationOptions.Notify(null, expected, true))
                    throw new Exception("Mode notifications must be opt-in and only sent on changes after login.");
        }

        for (var flags = 0; flags < 16; flags++)
        {
            bool Bit(int index) => (flags & (1 << index)) != 0;
            var show = XaiverPresentationOptions.ShowRecord(Bit(0), Bit(1), Bit(2), Bit(3));
            if (show == ((Bit(0) && !Bit(2)) || (Bit(1) && !Bit(3))))
                throw new Exception("Timeline presentation conditions must compose independently.");
        }
        for (uint category = 0; category < 32; category++)
            if (!XaiverPresentationOptions.IncludeRecordRow(category, true) ||
                XaiverPresentationOptions.IncludeRecordRow(category, false) != (category != 4))
                throw new Exception("Timeline ability filtering hid the wrong action type.");
        Console.WriteLine("PASS: presentation limits, mode deduplication and timeline filters.");
    }

    private static void CheckNinjaPressFeedback()
    {
        // By next draw the accepted mudra or finished Ninjutsu may already be replaced.
        if (!XaiverHotbarTeachingPolicy.MatchesPress(18805, true, 2259, 2259, 18876) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(2267, true, 2260, 2260, 2260) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(16492, true, 2260, 2260, 2260) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(18881, true, 2263, 2263, 2263) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(18877, true, 2261, 18880, 18880) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(36961, true, 7403, 7403, 7403) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(3566, true, 2246, 0, 0) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(3566, true, 3566, 0, 0) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(36960, true, 7402, 7402, 7402))
            throw new Exception("An accepted Ninja action must flash its own hotbar command after the morph ends.");

        if (XaiverHotbarTeachingPolicy.MatchesPress(18877, true, 2259, 18877, 18877) ||
            XaiverHotbarTeachingPolicy.MatchesPress(2267, true, 2261, 18877, 18877) ||
            XaiverHotbarTeachingPolicy.MatchesPress(2267, false, 2260, 2267, 2267) ||
            XaiverHotbarTeachingPolicy.MatchesPress(0, true, 2260, 0, 0) ||
            XaiverHotbarTeachingPolicy.MatchesPress(1234, true, 1234, 1234, 5678) ||
            !XaiverHotbarTeachingPolicy.MatchesPress(5678, true, 1234, 1234, 5678) ||
            XaiverHotbarTeachingPolicy.MatchesAction(2267, true, 2260, 2260))
            throw new Exception("Ninja press aliases must neither flash other slots nor change teaching hint matching.");
    }
}
