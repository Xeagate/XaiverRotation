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
        if (XaiverMeleeQuickPolicy.Selected(20, settings).Has(FormShift) ||
            !XaiverMeleeQuickPolicy.Toggle(Blitz, FormShift).Has(FormShift) ||
            XaiverMeleeQuickPolicy.Toggle(Blitz | FormShift, FormShift) != Blitz)
            throw new Exception("Auto Form Shift is opt-in and toggles independently of Blitz.");
        if (!XaiverMonkFormShift.MayPrepare(20, 52, false, false, false, null) ||
            !XaiverMonkFormShift.MayPrepare(20, 100, false, false, false, 3001) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, false, false, 3000) ||
            XaiverMonkFormShift.MayPrepare(20, 100, true, false, false, null) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, true, false, null) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, false, true, null) ||
            XaiverMonkFormShift.MayPrepare(20, 51, false, false, false, null) ||
            XaiverMonkFormShift.MayPrepare(22, 100, false, false, false, null) ||
            XaiverPveActionIdentity.Resolve(4262, 20, 21, false, false) != "Form Shift" ||
            XaiverPveActionIdentity.Resolve(4262, 20, 21, true, false) is not null)
            throw new Exception("Monk preparation must match the exact PvE row and stay out of combat.");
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
