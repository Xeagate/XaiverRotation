namespace XaiverRotation.Engine;

/// <summary>Verified ranged fallbacks for selected PvE melee kits, never a movement request.</summary>
public static class XaiverMeleeUptime
{
    public const float MeleeReach = 3f;
    // Ordinary ranged filler is deliberately delayed by the one-yalm approach buffer.
    public const float RangedFillerThreshold = MeleeReach + 1f;
    public static bool BeyondApproachBuffer(float distanceToHitbox) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox > RangedFillerThreshold;
    public static bool TankNear(float distanceToHitbox, bool area) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox <= (area ? 5f : MeleeReach);
    public static bool InMeleeReach(float distanceToHitbox) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox <= MeleeReach;

    public static float RangedAnchor(uint job) => job switch
    {
        20 or 22 or 30 or 34 or 41 => 20f, // Fire's Reply / Piercing Talon / Throwing Dagger / Enpi / Viper ranged attacks
        39 => 25f,       // Harvest Moon / Harpe
        _ => 0f,
    };

    public static bool MayUseRangedFiller(uint job, float distance, bool near, bool gcdReady, bool targetEngaged)
        => BeyondApproachBuffer(distance) && MayUseRangedOpportunity(job, distance, near, gcdReady, targetEngaged);

    // Preserve actual outer-line/AoE opportunities and committed ranged procs.
    public static bool MayUseRangedOpportunity(uint job, float distance, bool near, bool gcdReady, bool targetEngaged)
        => !near && gcdReady && targetEngaged && RangedAnchor(job) > 0 &&
           float.IsFinite(distance) && distance > MeleeReach && distance <= RangedAnchor(job);

    public static bool MayUseMonkReply(float remaining, float distance, bool wind)
        => float.IsFinite(remaining) && remaining > 0 && float.IsFinite(distance) &&
           distance <= (wind ? 10f : 20f);

    public static bool MayUseHarvestMoon(bool exactAdjustedAction, bool committedSequence, int soul)
        => exactAdjustedAction && !committedSequence && soul is >= 0 and <= 90;
}
