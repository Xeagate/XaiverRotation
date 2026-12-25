namespace XaiverRotation.Engine;

/// <summary>Dark Knight resource decisions use observed status/morph and current cooldowns, not the stale combo-step gauge.</summary>
public static class XaiverDarkKnightPolicy
{
    public static bool HasFreeDelirium(bool lowStatus, bool enhancedStatus, bool nativeSpenderMorph) =>
        lowStatus || enhancedStatus || nativeSpenderMorph;

    public static bool MaySpendBlood(int blood, bool free, bool inBurst, float shadowCooldown, int nextBloodGain) =>
        free || blood >= 50 && (inBurst || shadowCooldown is not (>= 0 and <= 12) ||
            blood + Math.Clamp(nextBloodGain, 0, 30) > 100);

    // Sync 68–79: Delirium provides three free spenders and three +10 Blood Weapon
    // hits. A real paid spender can create room before Delirium grants its free stacks.
    public static bool DelaySyncedDeliriumForBloodRoom(int level, int blood, bool legalPaidSpender) =>
        level is >= 68 and < 80 && blood is > 70 and <= 100 && legalPaidSpender;

    public static bool ReserveEnabled(bool manualReserve, bool autoTankDefense) => manualReserve || autoTankDefense;

    public static int MitigationReserve(int level, bool? defensiveQuestUnlocked = null,
        bool manualReserve = true, bool autoTankDefense = false) =>
        ReserveEnabled(manualReserve, autoTankDefense) && level >= 70 && defensiveQuestUnlocked != false ? 3000 : 0;

    public static bool MaySpendMp(int mp, int reserve, bool darkArts, bool inBurst, float darksideSeconds,
        float shadowCooldown, int nextMpGain)
    {
        if (mp is < 0 or > 10_000 || reserve < 0) return false;
        if (darksideSeconds is <= 3 or > 60 || inBurst || shadowCooldown is not (>= 0 and <= 15) ||
            mp + Math.Clamp(nextMpGain, 0, 2400) > 10_000)
            return darkArts || mp >= reserve && mp - reserve >= 3000;
        return false;
    }

    // Drain's target-centred splash wins at three targets; when Carve cannot be used,
    // a ready Drain is still valuable in its own wider range / earlier sync levels.
    public static bool PreferAbyssalDrain(bool preferArea, int engagedSplashTargets, bool carveIsReady) =>
        !carveIsReady || preferArea && engagedSplashTargets >= 3;

    public static bool MaySpendShadowbringer(int charges, int maxCharges, bool inBurst, float shadowCooldown) =>
        charges > 0 && (maxCharges < 2 || charges >= maxCharges || inBurst ||
            !float.IsFinite(shadowCooldown) || shadowCooldown >= 61);
}
