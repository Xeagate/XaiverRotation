using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDancerSaberThresholdTests
{
    internal static void Run()
    {
        var ready = new HashSet<XaiverDancerAction> { XaiverDancerAction.SaberDance, XaiverDancerAction.SingleCombo };
        XaiverDancerAction At(int value, int esprit, bool burst = false, XaiverDancerQuickOption quick = 0,
            bool gcd = true) => XaiverRangedRotation.EvaluateDancer(true, true, false, gcd, false, burst,
                esprit, 0, false, XaiverDancerAction.None, ready, allowTechnicalStep: true,
                timing: new(SaberDanceThreshold:value), quick:quick).Gcd;
        for (int value = 50; value <= 90; value += 5)
            if (At(value, value - 1) != XaiverDancerAction.SingleCombo ||
                At(value, value) != XaiverDancerAction.SaberDance ||
                At(value, 100) != XaiverDancerAction.SaberDance ||
                At(value, 50, burst:true) != XaiverDancerAction.SaberDance ||
                At(value, 50, quick:XaiverDancerQuickOption.SpendResources) != XaiverDancerAction.SaberDance ||
                At(value, 49, burst:true) != XaiverDancerAction.SingleCombo ||
                At(value, 100, gcd:false) != XaiverDancerAction.None)
                throw new Exception("Saber threshold must preserve resource cost, burst and native GCD gates.");
        foreach (var invalid in new[] { int.MinValue, 0, 49, 51, 91, int.MaxValue })
            if (At(invalid, 79) != XaiverDancerAction.SingleCombo || At(invalid, 80) != XaiverDancerAction.SaberDance)
                throw new Exception("Invalid or legacy values must preserve the existing default.");
        ready.Add(XaiverDancerAction.Tillana);
        if (At(90, 60) != XaiverDancerAction.SaberDance || At(50, 50) != XaiverDancerAction.Tillana)
            throw new Exception("Do not let an ordinary threshold override Tillana resource handling.");
        ready.Add(XaiverDancerAction.TechnicalStep);
        if (At(50, 90) != XaiverDancerAction.TechnicalStep)
            throw new Exception("Do not let an ordinary threshold override Technical Step.");
        ready.Remove(XaiverDancerAction.TechnicalStep);
        ready.Remove(XaiverDancerAction.Tillana);
        ready.Remove(XaiverDancerAction.SaberDance);
        if (At(50,100) != XaiverDancerAction.SingleCombo)
            throw new Exception("A disabled or unavailable Saber Dance cannot be inferred as ready.");
        Console.WriteLine("PASS: DNC 9 configurable thresholds, legacy defaults and burst/native resource/sequence priority.");
    }
}
