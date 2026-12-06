using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSamuraiQuickPolicyTests
{
    internal static void Run()
    {
        if (!XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 1, false, 4.1f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 1, false, 4.3f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(true, false, 1, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, true, 1, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 2, false, 0, 20, 20, 2.5f) ||
            !XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(false, false, true, 0, 8, 2.5f) ||
            XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(true, false, true, 0, 8, 2.5f) ||
            XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(false, false, false, 0, 8, 2.5f))
            throw new Exception("Keep Higanbana up with an early one-Sen plan, without replacing a committed repeat.");

        if (XaiverSamuraiQuickPolicy.FollowUp("Higanbana") is not null ||
            XaiverSamuraiQuickPolicy.FollowUp("Ogi Namikiri") != "Kaeshi: Namikiri" ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(true, false, false, 5000) ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(false, true, false, 5000) ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(false, false, true, 3000) ||
            XaiverSamuraiQuickPolicy.ProtectRepeat(false, false, true, 3051) ||
            !XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo(XaiverSamuraiQuickOption.DelayRepeat, true, true, 5, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo(XaiverSamuraiQuickOption.DelayRepeat, true, true, 3, 2.5f))
            throw new Exception("Preserve native repeat signals while permitting only a measured safe ordinary combo delay.");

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
