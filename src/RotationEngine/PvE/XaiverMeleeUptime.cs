namespace XaiverRotation.Engine;

/// <summary>Verified ranged fallbacks for selected PvE melee kits, never a movement request.</summary>
public static class XaiverMeleeUptime
{
    public const float MeleeReach = 3f;
    public static bool InMeleeReach(float distanceToHitbox) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox <= MeleeReach;

    public static float RangedAnchor(uint job) => job switch
    {
        20 or 22 or 30 or 34 or 41 => 20f, // Fire's Reply / Piercing Talon / Throwing Dagger / Enpi / Viper ranged attacks
        39 => 25f,       // Harvest Moon / Harpe
        _ => 0f,
    };

    public static bool MayUseRangedFiller(uint job, float distance, bool near, bool gcdReady, bool targetEngaged)
        => !near && gcdReady && targetEngaged && RangedAnchor(job) > 0 &&
           float.IsFinite(distance) && distance > MeleeReach && distance <= RangedAnchor(job);

    public static bool MayUseMonkReply(float remaining, float distance, bool wind)
        => float.IsFinite(remaining) && remaining > 0 && float.IsFinite(distance) &&
           distance <= (wind ? 10f : 20f);

    public static bool MayUseHarvestMoon(bool exactAdjustedAction, bool committedSequence, int soul)
        => exactAdjustedAction && !committedSequence && soul is >= 0 and <= 90;
}
