namespace XaiverRotation.Engine;

public static class XaiverTankBurstPreparation
{
    public static bool SupportsSixtySecondAlignment(uint job) => job is 19 or 21 or 32 or 37;

    public static bool SixtySecondAlignment(uint job, IReadOnlyDictionary<uint, bool>? saved) =>
        SupportsSixtySecondAlignment(job) &&
        (saved is not null && saved.TryGetValue(job, out var enabled) ? enabled : true);

    // The positive UI switch labelled 60 burst must prevent fresh automatic
    // starts, not merely remove alignment. Only exact effective skill rows are
    // gated, so confirmed morph follow-ups and ordinary damage/defense remain legal.
    public static bool HoldsSixtySecondAction(uint job, bool enabled, uint row, uint adjusted = 0, uint level = 100)
        => XaiverSixtySecondBurst.Holds(job, enabled, row, adjusted, level);

    public static bool HoldForSixtySecondBurst(bool align, bool burstActive, float cooldown) =>
        align && !burstActive && float.IsFinite(cooldown) && cooldown is > 0 and <= 3;

    public static bool MaySpendInfuriate(int gauge, int charges, int maxCharges,
        bool nascentChaos, bool innerRelease, bool berserk, bool surgingTempest)
        => gauge is >= 0 and <= 50 && charges > 0 && maxCharges > 0 && charges <= maxCharges &&
           !nascentChaos && (charges == maxCharges && !innerRelease ||
                            berserk || innerRelease && surgingTempest);

    // At 66 the sync trait advances Infuriate by 5s per Fell Cleave/Decimate.
    // The charged recast group's remaining time is time to cap, not next charge.
    // Only accept native charge counts; a missing/invalid timer cannot create a charge.
    public static bool SyncedWarriorInfuriateChargeAtRisk(int level, int gauge, int charges, int maximum,
        float total, float elapsed, float gcdSeconds, bool innerRelease, bool hasTempest)
    {
        if (level is < 66 or > 70 || gauge is < 0 or > 50 || maximum != 2 || charges != 1 ||
            innerRelease || !hasTempest || !float.IsFinite(total) || !float.IsFinite(elapsed) ||
            total <= 0 || elapsed < 0 || elapsed > total ||
            !float.IsFinite(gcdSeconds) || gcdSeconds is < .5f or > 5f) return false;
        return total - elapsed <= 3 * gcdSeconds + .35f;
    }

    // The same learned recharge trait remains available after Lv70. Higher-level
    // Nascent Chaos must not be overwritten; require the exact partial charge and
    // safe existing non-IR, Tempest and gauge conditions before a cap is imminent.
    public static bool HigherWarriorInfuriateChargeAtRisk(int level, int gauge, int charges, int maximum,
        float total, float elapsed, float gcdSeconds, bool innerRelease, bool hasTempest, bool nascentChaos)
    {
        if (level < 71 || nascentChaos || gauge is < 0 or > 50 || maximum != 2 || charges != 1 ||
            innerRelease || !hasTempest || !float.IsFinite(total) || !float.IsFinite(elapsed) ||
            total <= 0 || elapsed < 0 || elapsed > total ||
            !float.IsFinite(gcdSeconds) || gcdSeconds is < .5f or > 5f) return false;
        return total - elapsed <= 3 * gcdSeconds + .35f;
    }

    // At level 70 a paid spender can wait until a refresh lane runs. Protect
    // already-active free stacks, and never ask a combo to overflow the gauge.
    public static bool PreferSyncedWarriorTempestRefresh(int level, float tempestSeconds,
        float gcdSeconds, bool refreshRouteReady, bool freeSpender, int gauge, int nextGaugeGain)
        => level == 70 && refreshRouteReady && !freeSpender && gauge is >= 50 and <= 100 &&
           nextGaugeGain is >= 0 and <= 20 && gauge + nextGaugeGain <= 100 &&
           float.IsFinite(tempestSeconds) && tempestSeconds >= 0 &&
           float.IsFinite(gcdSeconds) && gcdSeconds is >= .5f and <= 5 &&
           tempestSeconds <= 3 * gcdSeconds + .35f;

    // Bloodfest raises the cap for 30 seconds and adds one full BASE gauge without overwriting it.
    public static int NormalCartridgeCapacity(int level) => level >= 88 ? 3 : level >= 30 ? 2 : 0;

    public static int LiveCartridgeCapacity(int level, int observedAmmo, bool bloodfestActive)
    {
        var normal = NormalCartridgeCapacity(level);
        // The gauge may update a frame before the Bloodfest status list.
        return level >= 76 && (bloodfestActive || observedAmmo > normal) ? normal * 2 : normal;
    }

    public static bool MayUseBloodfest(int level, int observedAmmo, bool bloodfestActive) =>
        level >= 76 && !bloodfestActive && observedAmmo >= 0 && observedAmmo <= NormalCartridgeCapacity(level);

    // A group combo whose finisher is disabled cannot refresh Tempest.
    // Briefly use the available single-target combo, then restore the selected mode.
    public static bool UseWarriorAreaWhilePreparingTempest(bool area, bool singleTempestRoute,
        bool groupTempestRoute, float tempestSeconds) =>
        area && (!singleTempestRoute || groupTempestRoute || tempestSeconds > 12);

    public static bool MayStartWarriorBurst(bool canEstablishTempest, bool hasTempest) =>
        !canEstablishTempest || hasTempest;

    public static bool ProcExpiresBeforeNextGcd(float seconds, float gcdSeconds) =>
        float.IsFinite(seconds) && seconds > 0 && float.IsFinite(gcdSeconds) &&
        gcdSeconds is >= 0.5f and <= 5 && seconds <= gcdSeconds + .35f;

    public static bool ShouldSpendPaladinDivineMight(int level, float seconds, float gcdSeconds,
        bool royalAuthorityNext, bool prominenceNext) =>
        level >= 64 && float.IsFinite(seconds) && seconds > 0 &&
        (royalAuthorityNext || (level >= 72 && prominenceNext) || ProcExpiresBeforeNextGcd(seconds, gcdSeconds));

    public static bool ShouldUsePaladinHonorBeforeFightOrFlight(bool fightReady, bool fightActive,
        float honorSeconds, float gcdSeconds) =>
        !fightReady || fightActive || ProcExpiresBeforeNextGcd(honorSeconds, gcdSeconds);

    public static bool MayUseGoringBlade(bool area, float readySeconds, bool fightOrFlight, float gcdSeconds) =>
        !area && float.IsFinite(readySeconds) && readySeconds > 0 && (fightOrFlight ||
            float.IsFinite(gcdSeconds) && gcdSeconds > 0 && readySeconds <= gcdSeconds + .35f);

    // At 68–71, Requiescat is a 3-yalm attack and the entire bonus spell
    // route is Holy Spirit. Do not start its paired buff from ranged uptime.
    public static bool MayStartSyncedPaladinFightOrFlight(int level, float distance, bool requiescatSoon) =>
        level is < 68 or >= 72 || !requiescatSoon || float.IsFinite(distance) && distance is >= 0 and <= 3;

    // If the previous window was missed, don't sit on a ready Requiescat for most
    // of a minute. This short-range, low-level recovery still requires native readiness.
    public static bool MayUseSyncedPaladinRequiescat(int level, bool align, bool fightActive, float fightCooldown) =>
        !align || fightActive || level is >= 68 and < 72 &&
        float.IsFinite(fightCooldown) && fightCooldown is >= 30 and <= 40;

    // At this sync level, Goring's single hit beats a three-target AoE GCD.
    // Do not guess when fewer or more than three nearby targets were confirmed.
    public static bool MayUseSyncedPaladinGoringBlade(int level, int nearbyTargets) =>
        level is >= 68 and < 72 && nearbyTargets == 3;

    public static bool ShouldApplyDarkside(bool hasDarkside, int mp, bool darkArts, int defensiveReserve) =>
        !hasDarkside && (darkArts || (defensiveReserve is >= 0 and <= 7000 && mp >= defensiveReserve + 3000));

    public static (string Root, string Next)? GunbreakerNativeCombo(int ammoComboStep) => ammoComboStep switch
    {
        1 => ("Gnashing Fang", "Savage Claw"),
        2 => ("Gnashing Fang", "Wicked Talon"),
        3 => ("Reign of Beasts", "Noble Blood"),
        4 => ("Reign of Beasts", "Lion Heart"),
        _ => null,
    };

    // Before Fated Circle (72), the main No Mercy spends are three-yalm attacks.
    // Preserve the separately validated AoE route while the selected target is outside melee.
    public static bool MayStartSyncedGunbreakerNoMercy(int level, float hitboxDistance, bool areaRoute) =>
        level is < 54 or >= 72 || areaRoute ||
        float.IsFinite(hitboxDistance) && hitboxDistance is >= 0 and <= 3;

    public static bool HoldGunbreakerBloodfest(bool delay, bool noMercyActive, float noMercyCooldown) =>
        delay && !noMercyActive && float.IsFinite(noMercyCooldown) && noMercyCooldown is >= 0 and <= 5;

    public static bool SpendGunbreakerCartridgesEarly(bool spend, int ammo, bool noMercyEnabled, float noMercyCooldown) =>
        spend && ammo > 0 && (!noMercyEnabled ||
            float.IsFinite(noMercyCooldown) && noMercyCooldown > 5);

    public static bool KeepGunbreakerCartridgeForDoubleDown(int level, int ammo, bool confirmedGeneratorNext,
        float burstSeconds, float gcdSeconds, float doubleDownCooldown) =>
        level >= 90 && ammo == 1 && confirmedGeneratorNext &&
        float.IsFinite(gcdSeconds) && gcdSeconds is >= .5f and <= 5 &&
        float.IsFinite(burstSeconds) && burstSeconds > gcdSeconds + .35f &&
        float.IsFinite(doubleDownCooldown) && doubleDownCooldown >= 0 && doubleDownCooldown <= gcdSeconds;

    // Gnashing Fang has two charges at level 60+. The recast group total
    // covers both charges; at one charge the remaining group time is time to cap.
    public static bool GunbreakerFangChargeAtRisk(int charges, int maximum, float total,
        float elapsed, float gcdSeconds)
    {
        if (maximum != 2 || charges < 1 || charges > maximum) return false;
        if (charges == maximum) return true;
        if (!float.IsFinite(total) || !float.IsFinite(elapsed) || total <= 0 ||
            elapsed < 0 || elapsed > total || !float.IsFinite(gcdSeconds) ||
            gcdSeconds is < .5f or > 5f) return false;
        return total - elapsed <= gcdSeconds + .35f;
    }

    public static bool UseGunbreakerContinuationBeforeGcd(bool gcdReady, bool safeWeave, bool hasReadyContinuation) =>
        hasReadyContinuation && (safeWeave || gcdReady);

    public static bool PreferGunbreakerFatedCircle(int level, bool area, bool fatedCircleReady) =>
        level >= 96 && area && fatedCircleReady;

    public static bool ShouldDelayNoMercyForCartridge(int level, int ammo, bool refillReady, bool provenGeneratorNext) =>
        level >= 30 && ammo == 0 && !refillReady && provenGeneratorNext;

    public static bool MayUseRangedAnchor(float hitboxDistance, float maxRange, bool targetAlreadyFighting) =>
        targetAlreadyFighting && float.IsFinite(hitboxDistance) && float.IsFinite(maxRange) &&
        hitboxDistance >= 0 && maxRange is > 0 and <= 25 && hitboxDistance <= maxRange;

    // This is for banking Hypervelocity/Fated Brand under No Mercy, NOT for making room for Bloodfest itself.
    public static bool ShouldCreateCartridgeSpace(int gauge, int capacity,
        bool noMercyActive, float noMercyCooldown, float bloodfestCooldown)
        => capacity is 2 or 3 && gauge >= capacity - 1 && gauge <= capacity &&
           !noMercyActive && Soon(noMercyCooldown) && Soon(bloodfestCooldown);

    public static bool MayCastRangedHolySpirit(int level, bool targetAlreadyFighting, float hitboxDistance,
        int adjustedCastMilliseconds, bool stationary) =>
        level >= 64 && MayUseRangedAnchor(hitboxDistance, 25, targetAlreadyFighting) &&
        (adjustedCastMilliseconds == 0 || (adjustedCastMilliseconds > 0 && stationary));

    // Orogeny shares Upheaval's cooldown; two 150-potency hits still lose to a single 420-potency Upheaval.
    public static bool PreferOrogeny(bool area, int knownTargets) => area && knownTargets >= 3;

    // Inner Release extends an existing Tempest. Guard only the status transition race,
    // rather than waiting for a full timer before using the extension.
    public static bool MayActivateWarriorBurst(bool canEstablishTempest, float tempestSeconds) =>
        !canEstablishTempest || (float.IsFinite(tempestSeconds) && tempestSeconds > .35f);

    public static bool MaySpendGunbreakerOutsideBurst(int ammo, int capacity, bool confirmedGeneratorNext,
        float bloodfestSeconds, float gcdSeconds)
    {
        if (ammo <= 0 || capacity <= 0 || ammo > capacity) return false;
        if (ammo == capacity && confirmedGeneratorNext) return true;
        // Temporary cartridges above the normal cap disappear when Bloodfest ends.
        var overhang = ammo - capacity / 2;
        return capacity is 4 or 6 && overhang > 0 && float.IsFinite(bloodfestSeconds) && bloodfestSeconds > 0 &&
            float.IsFinite(gcdSeconds) && gcdSeconds is >= .5f and <= 5 &&
            bloodfestSeconds <= overhang * gcdSeconds + .35f;
    }

    private static bool Soon(float seconds) => float.IsFinite(seconds) && seconds is >= 0 and <= 5;
}
