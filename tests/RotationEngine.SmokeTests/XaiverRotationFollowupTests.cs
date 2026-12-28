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
        var rejected = new XaiverActionRejectionBackoff();
        rejected.Record(100, 0x1000, 1000);
        Check(rejected.IsBlocked(100, 0x1000, 1000) && rejected.IsBlocked(100, 0x1000, 1499) &&
            !rejected.IsBlocked(101, 0x1000, 1001) && !rejected.IsBlocked(100, 0x1001, 1001),
            "A single native rejection froze another action or target.");
        rejected.Record(200, 0xE0000000, 1001);
        Check(rejected.IsBlocked(200, 0xE0000000, 1002) && !rejected.IsBlocked(201, 0xE0000000, 1002) &&
            !rejected.IsBlocked(100, 0x1000, 1500) && rejected.IsBlocked(200, 0xE0000000, 1500),
            "Independent native retry deadlines interfered.");
        rejected.Reset();
        Check(!rejected.IsBlocked(200, 0xE0000000, 1500), "Job/session reset retained a stale rejection.");
        rejected.Record(0, 0xE0000000, 1500);
        rejected.Record(100, 0, 1500);
        Check(!rejected.IsBlocked(0, 0xE0000000, 1501) && !rejected.IsBlocked(100, 0, 1501),
            "Invalid action/target created a rejection gate.");
        rejected.Record(100, 0x1000, 1000);
        Check(!rejected.IsBlocked(100, 0x1000, 999), "Clock reset retained a stale rejection.");
        foreach (var (job, range) in new (uint, float)[] { (20, 20), (22, 20), (30, 20), (34, 20), (39, 25), (41, 20) })
        {
            foreach (var nearDistance in new[] { -0.1f, 2.97f, 3f })
                Check(XaiverMeleeUptime.InMeleeReach(nearDistance) &&
                    !XaiverMeleeUptime.MayUseRangedFiller(job, nearDistance, false, true, true),
                    "Ranged filler displaced a reachable melee GCD.");
            Check(!XaiverMeleeUptime.InMeleeReach(3.001f) &&
                XaiverMeleeUptime.MayUseRangedFiller(job, 3.001f, false, true, true) &&
                XaiverMeleeUptime.MayUseRangedFiller(job, 4f, false, true, true) &&
                XaiverMeleeUptime.MayUseRangedFiller(job, 4.001f, false, true, true) &&
                XaiverMeleeUptime.MayUseRangedOpportunity(job, 3.001f, false, true, true),
                "Ordinary ranged fallback incorrectly idled between melee reach and the legacy approach margin.");
            Check(XaiverMeleeUptime.MayUseRangedFiller(job, range, false, true, true), "Appropriate engaged ranged fallback lost.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, range + .01f, false, true, true), "Ranged fallback ignored range.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 0, true, true, true), "Ranged filler displaced melee.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 10, false, false, true), "Ranged filler ignored GCD.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, 10, false, true, false), "Ranged fallback attempted to pull.");
            Check(!XaiverMeleeUptime.MayUseRangedFiller(job, float.NaN, false, true, true), "Invalid distance allowed.");
        }
        Check(XaiverMeleeUptime.TankNear(3, false) &&
            !XaiverMeleeUptime.TankNear(3.001f, false) &&
            XaiverMeleeUptime.TankNear(5, true) &&
            !XaiverMeleeUptime.TankNear(5.001f, true) &&
            !XaiverMeleeUptime.BeyondApproachBuffer(4) &&
            XaiverMeleeUptime.BeyondApproachBuffer(4.001f),
            "Tank near/area or one-yalm approach boundary changed.");
        Check(XaiverMeleeUptime.MayUseRangedFiller(20, 20, false, true, true) &&
            XaiverMeleeUptime.MayUseRangedFiller(41, 20, false, true, true) &&
            !XaiverMeleeUptime.MayUseRangedFiller(41, 20.01f, false, true, true) &&
            !XaiverMeleeUptime.MayUseRangedFiller(41, 15, false, true, false),
            "Verified ranged replies or Viper upkeep lost their native range or pull guard.");
        Check(!XaiverMeleeUptime.MayUseRangedFiller(42, 10, false, true, true), "Unverified job gained a melee filler.");
        foreach (var job in new uint[] { 20, 22, 30, 34, 39, 41 })
            Check(XaiverMeleeUptime.MayUseOuterArea(job, 3.001f, true, true) &&
                XaiverMeleeUptime.MayUseOuterArea(job, 5f, true, true) &&
                !XaiverMeleeUptime.MayUseOuterArea(job, 5f, false, true) &&
                !XaiverMeleeUptime.MayUseOuterArea(job, 5f, true, false) &&
                !XaiverMeleeUptime.MayUseOuterArea(job, float.NaN, true, true) &&
                !XaiverMeleeUptime.MayUseOuterArea(job, 26f, true, true),
                "Outer area ignored exact route, engagement or range.");
        Check(XaiverMeleeUptime.OutsideMeleeReach(3.001f) &&
            XaiverMeleeUptime.OutsideMeleeReach(4f) &&
            !XaiverMeleeUptime.OutsideMeleeReach(3f) &&
            !XaiverMeleeUptime.OutsideMeleeReach(float.PositiveInfinity), "Tank ranged opportunity boundary.");
        Check(XaiverMeleeActionRows.NativeException(39, 24388, 180, "Harvest Moon", false) == "Harvest Moon" &&
            XaiverMeleeActionRows.NativeException(39, 24388, 180, "Harvest Moon", true) is null,
            "Harvest Moon exact PvE row binding failed.");
        Check(XaiverMeleeUptime.MayUseHarvestMoon(true, false, 90) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(true, false, 91) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(true, true, 90) &&
            !XaiverMeleeUptime.MayUseHarvestMoon(false, false, 90),
            "Harvest Moon ignored native morph, Soul cap or a committed sequence.");

        uint[] lucidJobs = [24, 25, 27, 28, 33, 35, 40, 42];
        foreach (var job in lucidJobs)
        {
            var threshold = job == 25 ? 3500u : 7500u;
            bool Lucid(uint mp, uint level = 100, bool inCombat = true, bool active = false,
                bool fire = false, bool gcd = false, bool weave = true, bool protect = false) =>
                XaiverMpRecovery.MayUseLucid(job, level, mp, inCombat, active, fire, gcd, weave, protect);
            Check(Lucid(threshold - 1, level: 14) && !Lucid(threshold) &&
                !Lucid(0, level: 13) && !Lucid(0, inCombat: false) && !Lucid(0, active: true) &&
                !Lucid(0, protect: true) && !Lucid(0, gcd: false, weave: false) &&
                Lucid(0, gcd: true, weave: false) && !Lucid(0, gcd: true, weave: false, protect: true) &&
                Lucid(0, fire: true) == (job != 25),
                $"Lucid ignored a level, MP, stance, casting window or action guard for {job}.");
        }
        Check(!XaiverMpRecovery.MayUseLucid(23, 100, 0, true, false, false, true, true, false),
            "Lucid must not leak into an unsupported job.");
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
