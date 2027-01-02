namespace XaiverRotation.Engine;

public static partial class XaiverCasterLivePolicy
{
    // Patch 7.2 made Firestarter and Thunderhead non-expiring. A present
    // zero-timer row is meaningful only for these explicitly known procs;
    // timed statuses and invalid ownership must keep their existing gates.
    public static bool IsOwnUntimedBlackProc(uint status, uint source, uint self, float remaining) =>
        self != 0 && source == self && status is 165 or 3870 && remaining == 0f;

    // PCT paint states persist until their stacks/black paint are consumed.
    // A present exact owned zero timer is not expiry for just these two rows.
    public static bool IsOwnUntimedPictoResource(uint status, uint source, uint self, float remaining, uint level) =>
        self != 0 && source == self && remaining == 0f &&
        (status == 3674 && level >= 60 || status == 3691 && level >= 90);

    public static bool WaitForBlackManafontMp(long submittedAt, long now, int previousMp, int observedMp) =>
        submittedAt >= 0 && now >= submittedAt && now - submittedAt < 600 &&
        previousMp is >= 0 and < 10000 && observedMp == previousMp;

    public static bool CanRescueSummonerGem(int attunementCount, int remainingMs, int castMs) =>
        attunementCount == 1 && remainingMs is > 0 and <= 2500 &&
        castMs >= 0 && castMs <= remainingMs - 150;

    // Rainbow Drip generates a White Paint on landing. Avoid losing it
    // at five only when a known legal paint spender fits before Bright expires.
    public static bool MaySpendPaintBeforeRainbow(int level, int paint, float brightSeconds,
        uint spenderRow, int spenderRecastMilliseconds) =>
        level is >= 92 and <= 100 && paint == 5 && spenderRow is 34662 or 34663 &&
        spenderRecastMilliseconds is >= 1500 and <= 4000 &&
        float.IsFinite(brightSeconds) && brightSeconds <= 30 &&
        brightSeconds > spenderRecastMilliseconds / 1000f + .5f;
    // Reserve an exact QuickHammer continuation only if it survives the
    // current ordinary queue window but would expire before another filler GCD.
    public static bool ReservePictoHammerDeadline(int level, uint hammerRow, float hammerSeconds,
        float queueRemaining, int fillerRecastMilliseconds) =>
        level is >= 86 and <= 100 && hammerRow is 34679 or 34680 &&
        float.IsFinite(queueRemaining) && queueRemaining is > 0 and <= .5f &&
        float.IsFinite(hammerSeconds) && hammerSeconds <= 30 &&
        fillerRecastMilliseconds is >= 1500 and <= 4000 &&
        hammerSeconds > queueRemaining + .15f &&
        hammerSeconds < queueRemaining + fillerRecastMilliseconds / 1000f;

    public static bool ShouldPrioritizePictoPortrait(bool portraitReady, string? creatureMuse) =>
        portraitReady && creatureMuse is "Winged Muse" or "Fanged Muse";

    public static bool CanBeginCast(int adjustedMilliseconds, bool stationary) =>
        adjustedMilliseconds >= 0 && (adjustedMilliseconds == 0 || stationary);

    public static bool MayUseBlackMovementFiller(bool betterActionReady, bool stationary, long movingMilliseconds) =>
        !betterActionReady && !stationary && movingMilliseconds >= 450;

    public static bool MayPrepareBlackSwiftcast(uint level, bool stationary, long movingMilliseconds,
        bool swiftActive, bool tripleActive, bool nativeInstantAvailable, bool inCombat, bool downtime) =>
        level >= 18 && !stationary && movingMilliseconds >= 450 && !swiftActive && !tripleActive &&
        !nativeInstantAvailable && inCombat && !downtime;

    public static bool PreferBlackMana(int white, int black) =>
        white is >= 0 and <= 100 && black is >= 0 and <= 100 && black <= white;

    // When gauges tie, aim to gain the missing proc rather than refresh the only proc already held.
    public static bool PreferBlackRedDualcast(int white, int black, bool verfireReady, bool verstoneReady) =>
        PreferBlackMana(white, black) && (white != black || !verfireReady || verstoneReady);

    public static bool ShouldRescueRedGrandImpact(float remaining, float nextGcd) =>
        float.IsFinite(remaining) && remaining > 0 &&
        float.IsFinite(nextGcd) && nextGcd is > 0 and <= 4 && remaining <= nextGcd + .15f;

    // The imminent passive Polyglot tick should not be lost to a DoT
    // refresh when the existing own DoT can safely cover the instant GCD.
    public static bool RescueBlackCappedPolyglot(uint level, int stacks, int enochianMs,
        bool enochian, bool astral, bool umbral, int soul, int mp, float ownDotSeconds,
        int xenoRecastMilliseconds)
    {
        if (level is < 80 or > 100 || stacks != (level >= 98 ? 3 : 2) || !enochian ||
            astral == umbral || soul is < 0 or >= 6 || mp is < 800 or > 10000 ||
            xenoRecastMilliseconds is < 1500 or > 3500)
            return false;
        return enochianMs >= 500 && enochianMs < xenoRecastMilliseconds - 100 &&
            float.IsFinite(ownDotSeconds) && ownDotSeconds <= 3f &&
            ownDotSeconds > xenoRecastMilliseconds / 1000f + .3f;
    }

    public static bool CanUseBlackAmplifier(bool enochian, int stacks, int capacity, int enochianMs, float nextGcd)
    {
        if (!enochian || capacity is < 1 or > 3 || stacks < 0 || stacks >= capacity)
            return false;
        // With one space left, preserve it when the passive stack arrives
        // before the next chance to spend a Polyglot on the GCD.
        bool incomingTick = enochianMs is >= 0 and <= 30000 && float.IsFinite(nextGcd) &&
            nextGcd is > 0 and <= 4 && enochianMs <= nextGcd * 1000 + 100;
        return stacks < capacity - 1 || !incomingTick;
    }

    // Last-resort ranged instant only, after the faster and free choices have failed.
    public static bool CanUseRedMovementReprise(int level, bool stationary, long movementMs, int white, int black) =>
        level >= 76 && !stationary && movementMs >= 450 && white is >= 5 and <= 100 && black is >= 5 and <= 100;

    public static bool CanBeginRedMelee(int white, int black, float targetDistance, bool area = false,
        bool swordplay = false, int level = 100, bool? extendedRange = null)
    {
        if (level < 1 || (area && level < 52)) return false;
        var manaCost = level < 35 ? 20 : level < 50 ? 35 : 50;
        return white is >= 0 and <= 100 && black is >= 0 and <= 100 &&
            (swordplay || white >= manaCost && black >= manaCost) &&
            float.IsFinite(targetDistance) && targetDistance <= (area ? 8 : (extendedRange ?? swordplay) ? 25 : 3);
    }

    public static bool CanSpendSubtractivePalette(int gauge, bool spectrum, bool paletteActive, bool monochromeActive) =>
        gauge is >= 0 and <= 100 && (gauge >= 50 || spectrum) && !paletteActive && !monochromeActive;
    // Keep resource decisions bounded by the currently observed action and buff states.
    public static bool ShouldPrepareManafication(bool emboldenReady, bool inEmbolden, bool comboInProgress,
        bool swordplayActive, bool prefulgencePending, bool paidComboReady, bool swordplayInRange) =>
        !comboInProgress && !swordplayActive && !prefulgencePending && swordplayInRange &&
        (inEmbolden || emboldenReady && !paidComboReady);

    // Never delay the party buff for a speculative Manafication. The live
    // caller must already have resolved a legal preparation candidate.
    public static bool ShouldHoldRedEmbolden(long readyMilliseconds, bool comboInProgress, bool paidComboReady,
        bool swordplayReady, bool manaficationReady) =>
        manaficationReady && readyMilliseconds is >= 0 and < 6000 &&
        !comboInProgress && !paidComboReady && !swordplayReady;

    public static bool ShouldSpendPrefulgence(float seconds, bool inEmbolden) =>
        float.IsFinite(seconds) && seconds > 0 && (inEmbolden || seconds <= 6);

    public static bool CanDrawPictoMotif(bool stationary, bool starryMuse, bool hyperphantasia, int adjustedCastMilliseconds = 1) =>
        !starryMuse && !hyperphantasia && CanBeginCast(adjustedCastMilliseconds, stationary);

    public static bool IsExactForm(string? observed, string expected) =>
        observed is not null && string.Equals(observed, expected, StringComparison.Ordinal);

    public static bool IsPictoCreatureMuseForm(string? observed) =>
        observed is "Pom Muse" or "Winged Muse" or "Clawed Muse" or "Fanged Muse";

    public static bool CanStartSummonerTrance(bool hasPet, int summonRemainingMilliseconds, bool verifiedTranceActive) =>
        hasPet && summonRemainingMilliseconds == 0 && !verifiedTranceActive;

    // Ifrit/Garuda favors end on a specified summoner action, not an attunement timer.
    // Never interpret a missing or foreign status as a permanent favorable window.
    public static bool IsOwnUntimedSummonerFavor(uint status, uint source, uint self, float remaining) =>
        self != 0 && source == self && status is 2724 or 2725 && remaining == 0f;

    public static bool CanCompleteSummonerSlipstream(float favorSeconds, int adjustedCastMilliseconds, bool observedUntimed = false) =>
        adjustedCastMilliseconds is >= 0 and <= 10000 && float.IsFinite(favorSeconds) &&
        (observedUntimed && favorSeconds == 0 ||
            favorSeconds is > 0 and <= 60 && favorSeconds >= adjustedCastMilliseconds / 1000f + .15f);

    public static bool ShouldHoldSummonForSlipstream(float favorSeconds, long heldMilliseconds, bool observedUntimed = false) =>
        float.IsFinite(favorSeconds) && (favorSeconds > 3.5f || observedUntimed && favorSeconds == 0) &&
        heldMilliseconds is >= 0 and < 2500;

    // Native GetAdjustedActionId follows contextual replacements, but the hotbar's level
    // upgrades are not guaranteed to propagate from the original low-level action row.
    public static string SummonerSingleRoot(uint level) =>
        level >= 54 ? "Ruin III" : level >= 30 ? "Ruin II" : "Ruin";

    public static string? SummonerAreaRoot(uint level) =>
        level >= 74 ? "Tri-disaster" : level >= 26 ? "Outburst" : null;

    public static string? SummonerTranceRoot(uint level) =>
        level >= 70 ? "Summon Bahamut" : level >= 58 ? "Dreadwyrm Trance" :
            level >= 6 ? "Aethercharge" : null;

    public static bool SummonerNeedsCarbuncle(bool hasPet, int summonRemaining, int attunementRemaining,
        int attunementCount, bool demiMorphVisible) =>
        !hasPet && summonRemaining <= 0 && attunementRemaining <= 0 &&
        attunementCount == 0 && !demiMorphVisible;

    public static bool CanRecoverCarbuncle(long absentMilliseconds, long sinceAcceptedSummonMilliseconds) =>
        absentMilliseconds >= 1000 && sinceAcceptedSummonMilliseconds >= 6000;

    // A last affordable Fire IV completes the gauge, while Despair drains MP and grants no Soul.
    public static bool CanFinishBlackSoulWithFireFour(int level, int mp, int hearts, int soul) =>
        level == 100 && soul == 5 && hearts is >= 0 and <= 3 &&
        mp <= 10000 && mp >= (hearts > 0 ? 800 : 1600);

    public static bool CanBridgeBlackFlareStar(int mp, int hearts, int soul)
    {
        if (mp is < 800 or > 10000 || hearts is < 0 or > 3 || soul is < 3 or > 5)
            return false;
        var casts = 6 - soul;
        var discounted = Math.Min(hearts, casts);
        return mp < discounted * 800 + (casts - discounted) * 1600;
    }

    public static bool CanContinueRedAoe(int manaStacks, bool nativeComboMatches, float targetDistance) =>
        manaStacks is >= 0 and <= 2 && (manaStacks > 0 || nativeComboMatches) &&
        float.IsFinite(targetDistance) && targetDistance <= 8;

    public static bool CanEnterBlackAoeFire(int level, int mp, int hearts, bool requireHearts = true)
    {
        if (level is < 18 or > 100 || mp is < 0 or > 10000 || hearts is < 0 or > 3) return false;
        // No Heart generator below 58. Reserve extra MP for the shorter, non-Heart Fire/Flare sequence.
        if (level >= 58) return requireHearts ? hearts > 0 && mp >= 2400 : mp >= 3800;
        if (level >= 50) return mp >= 3800;
        return mp >= 3000;
    }

    // The group total spans all charges. Observed Elapsed includes credit for available charges.
    public static float? ReadNextMuseCharge(int maxCharges, float total, float elapsed, int charges = 0)
    {
        if (maxCharges is < 1 or > 3 || charges < 0 || charges >= maxCharges ||
            !float.IsFinite(total) || !float.IsFinite(elapsed) || total <= 0 || elapsed < 0) return null;
        var perCharge = total / maxCharges;
        var remaining = (charges + 1) * perCharge - elapsed;
        if (perCharge is < 5 or > 180 || remaining < 0 || remaining > perCharge) return null;
        return remaining;
    }

    public static bool ShouldHoldStrikingForStarry(float? secondsToStarry, int charges,
        int maximum, float? nextCharge) =>
        secondsToStarry is float starry && float.IsFinite(starry) && starry is > 0 and <= XaiverBurstWindow.PreparationSeconds &&
        charges > 0 && charges < maximum && nextCharge is float next && float.IsFinite(next) && next > starry;

    public static bool ShouldSpendBlackManafont(int mp, int hearts, int soul, bool area)
    {
        if (mp is < 0 or > 10000 || hearts is < 0 or > 3 || soul is < 0 or >= 6)
            return false;
        // A dry five-Soul single-target phase can refresh before losing its first Flare Star.
        return mp < 800 || !area && soul == 5 && hearts == 0 && mp < 1600;
    }

    public static bool ShouldProtectSummonerFurtherRuin(float seconds, bool refillAvailable) =>
        float.IsFinite(seconds) && seconds > 0 && (seconds <= 3.5f || refillAvailable);

    public static bool ShouldDrawMotifForMuse(int castMilliseconds, float? secondsToCharge) =>
        castMilliseconds is >= 0 and <= 10000 && secondsToCharge is { } seconds &&
        float.IsFinite(seconds) && seconds >= 0 && seconds <= castMilliseconds / 1000f + 1;

    public static bool ShouldUseSummonerSearingLight(float? searingCooldown, long readyMilliseconds, bool damageDemi,
        float partyBuffSeconds) =>
        searingCooldown == 0 && readyMilliseconds >= 0 &&
        (damageDemi || float.IsFinite(partyBuffSeconds) && partyBuffSeconds > 0 || readyMilliseconds >= 6000);

    public static bool PreferBlackRedFinisher(int white, int black, bool verfireReady, bool verstoneReady, bool inEmbolden)
    {
        if (white is < 0 or > 100 || black is < 0 or > 100) return false;
        // Outside burst, preserve the existing proc if doing so will not risk a 30-mana imbalance.
        if (inEmbolden || Math.Abs(white - black) >= 19 || verfireReady == verstoneReady)
            return black <= white;
        return verstoneReady;
    }

    public static bool CanCompleteSummonerCrimsonStrike(float targetDistance, bool strikeReady) =>
        strikeReady && float.IsFinite(targetDistance) && targetDistance <= 3;

    public static bool IsSummonerDemiGcd(string? resolvedAction) =>
        resolvedAction is "Astral Impulse" or "Astral Flare" or "Fountain of Fire" or "Brand of Purgatory"
            or "Umbral Impulse" or "Umbral Flare";

    public static bool CanEnterBlackSingleFire(int level, int mp, int hearts, bool hasEnabledHeartSpell)
    {
        if (level < 1 || mp is < 0 or > 10000 || hearts is < 0 or > 3) return false;
        if (level < 35) return mp >= 4000;
        if (level < 58) return mp >= 6000;
        return mp >= 8000 && (!hasEnabledHeartSpell || hearts == 3);
    }

    public static bool IsSummonerDemiStart(string? resolvedAction) =>
        resolvedAction is "Summon Bahamut" or "Summon Phoenix" or "Summon Solar Bahamut";

    public static bool ShouldRescueRedAccelerationBeforeCombo(uint level, float ownSeconds, float gcdSeconds,
        bool committedCombo, bool nativeConsumerReady)
    {
        if (level < 50 || committedCombo || !nativeConsumerReady || !float.IsFinite(ownSeconds) ||
            ownSeconds is <= 0 or > 20.5f || !float.IsFinite(gcdSeconds) || gcdSeconds is <= 0 or > 4)
            return false;
        // Conservative upper bound: three melee GCDs plus only learned finishers.
        // Melee itself often recasts faster, so the bound reserves modest safety margin.
        var slots = 3 + (level >= 68 ? 1 : 0) + (level >= 80 ? 1 : 0) + (level >= 90 ? 1 : 0);
        return ownSeconds <= slots * gcdSeconds + .2f;
    }

    public static bool PreferCappedRedAcceleration(uint level, int charges, int maximum, bool exactReady,
        bool instantSetupAllowed, bool legalConsumingSpell) =>
        level >= 50 && maximum == (level >= 88 ? 2 : 1) && charges == maximum &&
        exactReady && instantSetupAllowed && legalConsumingSpell;

    public static bool CanSpendRedInstantSetup(bool dualcastOrSwiftcast, bool acceleration, int adjustedCastMilliseconds) =>
        (dualcastOrSwiftcast || acceleration) && adjustedCastMilliseconds == 0;

    public static bool IsSelfGroundBuff(uint job, uint row, string? name) =>
        (job, row, name) is (25, 3573, "Ley Lines") or (42, 34675, "Starry Muse");

    public static bool CanSpendBlackFireParadox(int level, int mp, int hearts, int soul)
    {
        if (level < 90 || mp is < 0 or > 10000 || hearts is < 0 or > 3 || soul is < 0 or >= 6)
            return false;
        const int paradoxAndDespair = 1600 + 800;
        if (level < 100) return mp >= paradoxAndDespair;
        var fireIvs = 6 - soul;
        var discounted = Math.Min(hearts, fireIvs);
        return mp >= paradoxAndDespair + discounted * 800 + (fireIvs - discounted) * 1600;
    }

    public static bool ShouldProtectPictoHyperphantasia(float windowSeconds, bool inspiration, float hammerSeconds,
        int adjustedCastMilliseconds) =>
        inspiration && float.IsFinite(windowSeconds) && windowSeconds is > 0 and <= 7.5f &&
        adjustedCastMilliseconds is >= 0 and <= 4000 && windowSeconds >= adjustedCastMilliseconds / 1000f + 0.2f &&
        float.IsFinite(hammerSeconds) && (hammerSeconds == 0 || hammerSeconds > 4);

    public static bool IsSummonerTranceActive(uint level, int timerMilliseconds, bool verifiedMorph) =>
        level >= 58 && timerMilliseconds > 0 && verifiedMorph;

    public static string RedJoltRoot(uint level) => level >= 84 ? "Jolt III" : level >= 62 ? "Jolt II" : "Jolt";

    public static string? RedAreaRoot(uint level) => level >= 66 ? "Impact" : level >= 15 ? "Scatter" : null;

    public static string? BlackThunderRoot(uint level, bool area, bool thunderQuestUnlocked)
    {
        if (area) return level >= 92 ? "High Thunder II" : level >= 64 ? "Thunder IV" :
            level >= 26 ? "Thunder II" : null;
        if (level >= 92 && thunderQuestUnlocked) return "High Thunder";
        if (level >= 45 && thunderQuestUnlocked) return "Thunder III";
        return level >= 6 ? "Thunder" : null;
    }
}
