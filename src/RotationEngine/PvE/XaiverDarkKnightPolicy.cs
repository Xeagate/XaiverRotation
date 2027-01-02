namespace XaiverRotation.Engine;

/// <summary>Dark Knight resource decisions use observed status/morph and current cooldowns, not the stale combo-step gauge.</summary>
public static class XaiverDarkKnightPolicy
{
    public static bool HasFreeDelirium(bool lowStatus, bool enhancedStatus, bool nativeSpenderMorph) =>
        lowStatus || enhancedStatus || nativeSpenderMorph;

    public static string? EnhancedFreeSpenderName(uint parent,uint adjusted) => (parent,adjusted) switch
    {
        (7392,36928) => "Scarlet Delirium", (7392,36929) => "Comeuppance",
        (7392,36930) => "Torcleaver", (7391,36931) => "Impalement", _ => null
    };

    public static bool IsEnhancedFreeSpender(uint row) =>
        EnhancedFreeSpenderName(7392,row) is not null || EnhancedFreeSpenderName(7391,row) is not null;

    // At level 96+ a status alone cannot make the untransformed 50-Blood
    // spender free. Never introduce a paid candidate while a free morph
    // should own that slot. Native morph may prove the proc before status sync.
    public static bool AllowsObservedSpender(int level,uint row,bool activeFreeStatus,bool nativeMorphObserved) =>
        level<96 || !(activeFreeStatus || nativeMorphObserved) || IsEnhancedFreeSpender(row);

    // Consume legal observed free stacks first. Only an imminently expiring
    // Scorn may precede them, if all remaining free stacks still fit.
    public static bool MayPrioritizeScorn(bool readyFree,float freeSeconds,int stacks,float scornSeconds,float gcdSeconds)
    {
        if (!readyFree) return true;
        if (!float.IsFinite(freeSeconds) || !float.IsFinite(scornSeconds) ||
            !float.IsFinite(gcdSeconds) || freeSeconds<=0 || scornSeconds<=0 ||
            gcdSeconds is <1 or >3.5f) return false;
        var remainingStacks=stacks is >=1 and <=3 ? stacks : 3;
        return scornSeconds<=gcdSeconds+.10f && freeSeconds>remainingStacks*gcdSeconds+.10f;
    }

    public static bool MaySpendBlood(int blood, bool free, bool inBurst, float shadowCooldown, int nextBloodGain) =>
        free || blood >= 50 && (inBurst || shadowCooldown is not (>= 0 and <= 12) ||
            blood + Math.Clamp(nextBloodGain, 0, 30) > 100);

    // Sync 68–79: Delirium provides three free spenders and three +10 Blood Weapon
    // hits. A real paid spender can create room before Delirium grants its free stacks.
    public static bool DelaySyncedDeliriumForBloodRoom(int level, int blood, bool legalPaidSpender) =>
        level is >= 68 and < 80 && blood is > 70 and <= 100 && legalPaidSpender;

    // The two UI choices describe only the saved manual strategy. Automatic
    // defense must never lock or masquerade as the manual selection.
    public static bool ReserveEnabled(bool manualReserve) => manualReserve;

    public static int MitigationReserve(int level, bool? defensiveQuestUnlocked = null,
        bool manualReserve = true, bool confirmedTbnDemand = false) =>
        level >= 70 && defensiveQuestUnlocked != false &&
        (manualReserve || defensiveQuestUnlocked == true && confirmedTbnDemand) ? 3000 : 0;

    // A current, specifically verified TBN need can reserve MP for at most
    // the current native cast, never an elapsed timeline time, future prediction,
    // failed/blocked submission or an already-covered victim.
    public static bool TbnDemandWindow(long now, long castEndsAt, long nextAttempt,
        bool confirmed, bool ready, bool covered, bool rejected) =>
        confirmed && ready && !covered && !rejected && now >= 0 &&
        castEndsAt > now && castEndsAt - now is >= 600 and <= 5000 &&
        nextAttempt >= 0 && nextAttempt <= castEndsAt - 600;

    // Unmend may fill the proven gap outside 3y melee reach, including
    // the old 3–4y approach buffer, without creating a new pull. It may
    // never replace a legal melee/area GCD or a committed higher-priority proc.
    public static bool MayUseUnmend(int level, bool gcdReady, bool targetEngaged,
        float distance, bool meleeReady, bool areaReady) =>
        level >= 15 && gcdReady && !meleeReady && !areaReady &&
        float.IsFinite(distance) && distance > XaiverMeleeUptime.MeleeReach &&
        XaiverTankBurstPreparation.MayUseRangedAnchor(distance,20,targetEngaged);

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
        maxCharges is 1 or 2 && charges > 0 && charges <= maxCharges && (maxCharges == 1 || charges == maxCharges || inBurst ||
            !float.IsFinite(shadowCooldown) || shadowCooldown >= 61);
}
