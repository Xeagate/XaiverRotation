using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverMeleeQuickOption;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMeleeQuickPolicyTests
{
    internal static void Run()
    {
        var settings = new Dictionary<uint, XaiverMeleeQuickOption>();
        var ninjaDefaults = XaiverMeleeQuickPolicy.Selected(30, settings);
        if (!ninjaDefaults.Has(Bunshin) || !ninjaDefaults.Has(NoOvercap) || ninjaDefaults.Has(No120) ||
            !XaiverMeleeQuickPolicy.Selected(22, settings).Has(NoDash) ||
            !XaiverMeleeQuickPolicy.Selected(39, settings).Has(Enshroud) ||
            !XaiverMeleeQuickPolicy.Selected(20, settings).Has(Blitz))
            throw new Exception("New options must preserve existing choices before the user sets an override.");
        settings[30] = None;
        if (XaiverMeleeQuickPolicy.Selected(30, settings) != None ||
            XaiverMeleeQuickPolicy.Selected(39, settings) == None)
            throw new Exception("An explicit off state must not be reset when another job changes.");
        foreach (var (left, right) in new[] { (Straight, Blossom), (Blossom, Straight), (Solar, Lunar), (Lunar, Solar) })
        {
            var flipped = XaiverMeleeQuickPolicy.Toggle(left | Spend, right);
            if (flipped.Has(left) || !flipped.Has(right) || !flipped.Has(Spend) ||
                XaiverMeleeQuickPolicy.Toggle(flipped, right) != Spend)
                throw new Exception("Mutually exclusive preferences must keep unrelated flags and permit switching off.");
        }
    }
}
