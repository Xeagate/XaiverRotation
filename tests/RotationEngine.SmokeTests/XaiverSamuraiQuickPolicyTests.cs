using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSamuraiQuickPolicyTests
{
    internal static void Run()
    {
        var prior = XaiverSamuraiQuickOption.SpendResources | XaiverSamuraiQuickOption.ImmediateRepeat;
        var delayed = XaiverSamuraiQuickPolicy.Toggle(prior, XaiverSamuraiQuickOption.DelayRepeat);
        if (delayed.Has(XaiverSamuraiQuickOption.ImmediateRepeat) ||
            !delayed.Has(XaiverSamuraiQuickOption.DelayRepeat) ||
            !delayed.Has(XaiverSamuraiQuickOption.SpendResources) ||
            XaiverSamuraiQuickPolicy.Toggle(delayed, XaiverSamuraiQuickOption.ImmediateRepeat) != prior)
            throw new Exception("Samurai repeat options must be exclusive without changing other preferences.");

        var buffer = XaiverSamuraiQuickOption.BufferCombo;
        if (!XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, true, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, true, false, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, false, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 3, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 2, 1, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(XaiverSamuraiQuickOption.None, false, false, true, 2, 0, 2.14f))
            throw new Exception("Samurai combo buffer is opt-in and must protect confirmed repeat/Sen/Ogi.");
    }
}
