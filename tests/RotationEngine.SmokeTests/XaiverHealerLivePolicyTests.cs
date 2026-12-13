using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverHealerLivePolicyTests
{
    internal static void Run()
    {
        CheckDamageAndDowntime();
        CheckSagePreparation();
        if (!XaiverHealerLivePolicy.UsesSageShortNativeGcd(40, "Eukrasia") ||
            !XaiverHealerLivePolicy.UsesSageShortNativeGcd(40, "Eukrasian Dosis III") ||
            !XaiverHealerLivePolicy.UsesSageShortNativeGcd(40, "Eukrasian Diagnosis") ||
            XaiverHealerLivePolicy.UsesSageShortNativeGcd(40, "Psyche") ||
            XaiverHealerLivePolicy.UsesSageShortNativeGcd(28, "Eukrasia") ||
            !XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(1f, .25f, out var eukrasiaRemaining) ||
            eukrasiaRemaining != .75f ||
            !XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(1.5f, .5f, out var transformedRemaining) ||
            transformedRemaining != 1f ||
            XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(1f, 1f, out _) ||
            XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(1.5f, float.NaN, out _) ||
            XaiverHealerLivePolicy.TryObserveSageShortNativeGcd(40, .2f, out _))
            throw new Exception("Sage must use the exact accepted short spell's native recast without reading permanent cooldowns.");

        if (!XaiverHealerLivePolicy.MayPlayTargetlessCard(false, false, false, true, false, 1) ||
            !XaiverHealerLivePolicy.MayPlayTargetlessCard(false, false, false, false, true, 1) ||
            XaiverHealerLivePolicy.MayPlayTargetlessCard(false, true, false, true, false, 1) ||
            XaiverHealerLivePolicy.MayPlayTargetlessCard(false, false, true, true, false, 1) ||
            XaiverHealerLivePolicy.MayPlayTargetlessCard(false, false, false, false, false, 1) ||
            XaiverHealerLivePolicy.MayPlayTargetlessCard(false, false, false, true, false, 0))
            throw new Exception("Requested AST focus card can run without an enemy but must not displace triage or another action.");

        var result = XaiverHealerLivePolicy.Observe(
        [
            new(1, 49, 100, 10), new(2, 20, 100, 28), new(3, 55, 100, 15),
            new(4, 1, 100, 29), new(5, 0, 100, 1), new(6, 5, 10, float.NaN),
        ]);
        if (result.Target != 2 || !result.Group || result.TargetHpPercent != 20)
            throw new Exception("Healer priority must respect target and group range separately.");
        var single = XaiverHealerLivePolicy.Observe([new(1, 20, 100, 1), new(1, 20, 100, 1), new(2, 70, 100, 1)]);
        if (single.Target != 1 || single.Group)
            throw new Exception("Duplicate targets and threshold boundaries must not inflate group healing.");
        if (!XaiverHealerLivePolicy.UseBenediction(result.TargetHpPercent) ||
            XaiverHealerLivePolicy.UseBenediction(25.1) || XaiverHealerLivePolicy.UseBenediction(0) ||
            XaiverHealerLivePolicy.UseBenediction(double.NaN))
            throw new Exception("Emergency Benediction can target only a live critical triage recipient.");
        if (!XaiverHealerLivePolicy.InSelfAreaDamageRange(8, 8) ||
            XaiverHealerLivePolicy.InSelfAreaDamageRange(6, 5) ||
            XaiverHealerLivePolicy.InSelfAreaDamageRange(float.NaN, 8))
            throw new Exception("Each self-centered damage spell must respect its actual radius.");
        if (!XaiverHealerLivePolicy.CanSpendLordOfCrowns(20, true, true, false) ||
            !XaiverHealerLivePolicy.CanSpendLordOfCrowns(1, false, false, false) ||
            !XaiverHealerLivePolicy.CanSpendLordOfCrowns(2, false, true, true) ||
            XaiverHealerLivePolicy.CanSpendLordOfCrowns(1, false, true, false) ||
            XaiverHealerLivePolicy.CanSpendLordOfCrowns(20.1f, true, false, true))
            throw new Exception("The Lord should consume only a held offensive crown against an enemy in self-AoE range.");
        if (!XaiverHealerLivePolicy.PrioritizeCriticalRecipient(true, result.TargetHpPercent) ||
            XaiverHealerLivePolicy.PrioritizeCriticalRecipient(true, 25.1) ||
            XaiverHealerLivePolicy.PrioritizeCriticalRecipient(true, double.NaN) ||
            XaiverHealerLivePolicy.PrioritizeCriticalRecipient(false, 20))
            throw new Exception("A critical target must receive a single-heal first, even if a separate nearby group also needs healing.");
        if (XaiverHealerLivePolicy.MultipleTargetsForAreaDamage(true, 2) ||
            !XaiverHealerLivePolicy.MultipleTargetsForAreaDamage(true, 3) ||
            XaiverHealerLivePolicy.MultipleTargetsForAreaDamage(false, 4) ||
            XaiverHealerLivePolicy.AreaDamageEdge(7, 2) != 5 ||
            XaiverHealerLivePolicy.AreaDamageEdge(1, 2) != 0 ||
            !float.IsPositiveInfinity(XaiverHealerLivePolicy.AreaDamageEdge(float.NaN, 2)) ||
            !float.IsPositiveInfinity(XaiverHealerLivePolicy.AreaDamageEdge(1, -2)))
            throw new Exception("Area priority must use a verified pack and a finite hitbox edge, not the toggle alone.");
        if (XaiverHealerLivePolicy.HasExtraHealingCharge(24, "Tetragrammaton", 97) ||
            !XaiverHealerLivePolicy.HasExtraHealingCharge(24, "Tetragrammaton", 98) ||
            XaiverHealerLivePolicy.HasExtraHealingCharge(33, "Essential Dignity", 77) ||
            !XaiverHealerLivePolicy.HasExtraHealingCharge(33, "Essential Dignity", 78) ||
            XaiverHealerLivePolicy.HasExtraHealingCharge(33, "Celestial Intersection", 87) ||
            !XaiverHealerLivePolicy.HasExtraHealingCharge(33, "Celestial Intersection", 88) ||
            XaiverHealerLivePolicy.HasExtraHealingCharge(28, "Tetragrammaton", 100))
            throw new Exception("Charge-aware healing fallbacks must honor the native sync level and job.");
        if (XaiverHealerLivePolicy.Observe([new(1,0,100,0),new(2,71,100,0),new(3,150,100,0)]).Target != 0)
            throw new Exception("Dead, invalid and healthy observations must not trigger healing.");
    }

    private static void CheckDamageAndDowntime()
    {
        if (!XaiverHealerLivePolicy.PrioritizeGlareIV(2.5f, 1, 2.5f) ||
            !XaiverHealerLivePolicy.PrioritizeGlareIV(5.9f, 3, 2f) ||
            XaiverHealerLivePolicy.PrioritizeGlareIV(6.1f, 3, 2f) ||
            XaiverHealerLivePolicy.PrioritizeGlareIV(4f, 9, 2.5f) ||
            XaiverHealerLivePolicy.PrioritizeGlareIV(0, 1, 2.5f) ||
            XaiverHealerLivePolicy.PrioritizeGlareIV(float.NaN, 1, 2.5f) ||
            XaiverHealerLivePolicy.PrioritizeGlareIV(1, 1, 0))
            throw new Exception("WHM: protect expiring Sacred Sight stacks, not an unverified or roomy proc.");

        if (!XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(false, false, true, 0) ||
            XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(true, false, true, 0) ||
            XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(false, true, true, 0) ||
            XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(false, false, false, 0) ||
            XaiverHealerLivePolicy.MayRefillScholarDuringDowntime(false, false, true, 1))
            throw new Exception("SCH: refill only in an empty combat weave with zero stacks and no enemy or triage.");

        if (!XaiverHealerLivePolicy.DivinationBlocksRecast(.3f) ||
            !XaiverHealerLivePolicy.DivinationBlocksRecast(float.NaN) ||
            XaiverHealerLivePolicy.DivinationBlocksRecast(0) ||
            !XaiverHealerLivePolicy.DivinationCoversCrown(1.1f) ||
            XaiverHealerLivePolicy.DivinationCoversCrown(1) ||
            XaiverHealerLivePolicy.DivinationCoversCrown(float.NaN))
            throw new Exception("AST: do not overwrite Divination or claim a crown under an uncertain/expiring buff.");

        if (XaiverHealerLivePolicy.SageDotPreparationThreshold(false, 1000) != 3.5f ||
            XaiverHealerLivePolicy.SageDotPreparationThreshold(true, 1000) != 2.5f ||
            XaiverHealerLivePolicy.SageDotPreparationThreshold(false, 0) != 2.5f ||
            XaiverHealerLivePolicy.SageDotPreparationThreshold(false, 2500) != 2.5f)
            throw new Exception("SGE: use verified Eukrasia lead only before arming, not while applying the DoT.");
    }

    private static void CheckSagePreparation()
    {
        var state = new XaiverSagePreparation();
        state.Observe(1_000, true);
        if (state.OwnsPreparation || state.AwaitingConfirmation)
            throw new Exception("Never claim a manually prepared cast.");
        state.Observe(1_100, false);
        state.Submitted(1_110);
        state.Observe(1_120, false);
        if (!state.AwaitingConfirmation || state.OwnsPreparation)
            throw new Exception("A successful request still needs confirmation from the game.");
        state.Observe(5_109, true);
        state.Observe(20_000, true);
        if (state.AwaitingConfirmation || !state.OwnsPreparation)
            throw new Exception("A confirmed preparation must survive downtime longer than the acknowledgment deadline.");
        state.Observe(20_010, false);
        state.Observe(20_020, true);
        if (state.OwnsPreparation)
            throw new Exception("A disappearing preparation must not claim a later manual cast.");
        state.Submitted(21_000);
        state.Observe(25_000, true);
        if (state.AwaitingConfirmation || state.OwnsPreparation)
            throw new Exception("Do not claim a preparation observed after the acknowledgment deadline.");
        state.Submitted(26_000);
        state.Observe(26_010, true);
        state.Reset();
        state.Observe(26_011, true);
        if (state.AwaitingConfirmation || state.OwnsPreparation)
            throw new Exception("Reset on consumption or session change must ignore stale native state.");
    }
}
