using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverRotationFollowupTests
{
    public static void Run()
    {
        static void Check(bool pass, string failure)
        {
            if (!pass) throw new Exception(failure);
        }
        foreach (var (job, range) in new (uint, float)[] { (22, 20), (30, 20), (34, 20), (39, 25) })
        {
            Check(XaiverMeleeUptime.MayUseRangedFiller(job, range, false, true, true), "Appropriate engaged ranged fallback lost.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, range + .01f, false, true, true), "Ranged fallback ignored range.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 0, true, true, true), "Ranged filler displaced melee.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 10, false, false, true), "Ranged filler ignored GCD.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 10, false, true, false), "Ranged fallback attempted to pull.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, float.NaN, false, true, true), "Invalid distance allowed.");
        }
        Check(XaiverMeleeUptime.MayUseRangedFiller(20, 20, false, true, true) &&
            XaiverMeleeUptime.MayUseRangedFiller(41, 20, false, true, true) &&
            !XaiverMeleeUptime.MayUseRangedFiller(41, 20.01f, false, true, true) &&
            !XaiverMeleeUptime.MayUseRangedFiller(41, 15, false, true, false),
            "Verified ranged replies or Viper upkeep lost their native range or pull guard.");
        Check(!XaiverMeleeUptime.MayUseRangedFiller(42, 10, false, true, true), "Unverified job gained a melee filler.");
        Check(XaiverMeleeActionRows.NativeException(39, 24388, 180, "Harvest Moon", false) == "Harvest Moon" &&
            XaiverMeleeActionRows.NativeException(39, 24388, 180, "Harvest Moon", true) is null,
            "Harvest Moon exact PvE row binding failed.");
        Check(XaiverMeleeUptime.MayUseHarvestMoon(true, false, 90) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(true, false, 91) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(true, true, 90) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(false, false, 90),
            "Harvest Moon ignored native morph, Soul cap or a committed sequence.");

        Check(XaiverHealerLivePolicy.MayRecoverMpWhenTriageBlocked(true, true, false, 7499) &&
            !XaiverHealerLivePolicy.MayRecoverMpWhenTriageBlocked(true, true, false, 7500) &&
            !XaiverHealerLivePolicy.MayRecoverMpWhenTriageBlocked(true, true, true, 100) &&
            !XaiverHealerLivePolicy.MayRecoverMpWhenTriageBlocked(false, true, false, 100) &&
            !XaiverHealerLivePolicy.MayRecoverMpWhenTriageBlocked(true, false, false, 100),
            "Healer MP recovery superseded a heal or ignored the hostile/weave gate.");
        Check(XaiverChargeReadiness.Allows(true, true, 0, false) &&
            XaiverChargeReadiness.Allows(false, true, 1, true) &&
            !XaiverChargeReadiness.Allows(false, true, 0, true) &&
            !XaiverChargeReadiness.Allows(false, false, 1, true) &&
            !XaiverChargeReadiness.Allows(false, true, 1, false),
            "The charge recovery path must not ignore native rejection or invent charges.");
        Check(!XaiverCasterLivePolicy.MayUseBlackMovementFiller(false, false, 449) &&
            XaiverCasterLivePolicy.MayUseBlackMovementFiller(false, false, 450) &&
            !XaiverCasterLivePolicy.MayUseBlackMovementFiller(true, false, 900) &&
            !XaiverCasterLivePolicy.MayUseBlackMovementFiller(false, true, 900),
            "BLM movement fallback displaced a better spell or fired on a short step.");
        Check(XaiverHealerLivePolicy.MayRecoverFairy(1000, 6000) &&
            !XaiverHealerLivePolicy.MayRecoverFairy(999, 6000) &&
            !XaiverHealerLivePolicy.MayRecoverFairy(1000, 5999),
            "Scholar fairy recovery ignored stable absence or duplicate summon cooldown.");
        var bard = new HashSet<XaiverBardAction> { XaiverBardAction.Barrage, XaiverBardAction.Sidewinder };
        Check(XaiverRangedRotation.EvaluateBard(true, true, false, false, true, false, 0, 0, false,
            bard).OffGcd == XaiverBardAction.Barrage, "Barrage must not wait for a burst-status prediction.");
        var dancer = new HashSet<XaiverDancerAction> { XaiverDancerAction.FanDance, XaiverDancerAction.Flourish };
        Check(XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, true, 0, 3,
            false, XaiverDancerAction.None, dancer, timing: new(DevilmentExpected: true)).OffGcd == XaiverDancerAction.None,
            "Dancer spent Flourish or reserved feathers before pending Devilment.");
        Check(XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, true, 0, 4,
            false, XaiverDancerAction.None, dancer, timing: new(DevilmentExpected: true)).OffGcd == XaiverDancerAction.FanDance,
            "Dancer let feathers overcap waiting for Devilment.");
        Check(XaiverRangedRotation.EvaluateDancer(true, true, false, false, true, true, 0, 3,
            false, XaiverDancerAction.None, dancer, timing: new(DevilmentExpected: false)).OffGcd == XaiverDancerAction.Flourish,
            "Dancer failed to release Flourish when Devilment wait ended.");
    }
}
