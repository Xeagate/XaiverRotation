namespace XaiverRotation.Engine;

[Flags]
public enum XaiverMachinistQuickOption
{
    None = 0,
    PreferSaw = 1,
    QuickBurst = 2,
    SpendResources = 4,
    SaveResources = 8,
    WildfirePriority = 16,
    BurstMedicine = 32,
    AutoMitigation = 64,
}

public enum XaiverMachinistOpener { Done, AirAnchor, Drill, ChainSaw, Excavator }

public enum XaiverMachinistSawForm { None, ChainSaw, Excavator }

public enum XaiverMachinistBurstDecision
{
    ContinueNormalWeave,
    HoldWeave,
    ApplyWildfire,
    ActivateHypercharge
}

/// <summary>Policy only: inputs describe one observed target and one legal weave window.</summary>
public static class XaiverMachinistLivePolicy
{
    public const uint TacticianRow = 16889;
    public const int MitigationHpPercent = 50;

    public static bool ReserveCommittedGcdForNativeReady(bool ordinaryEarly, bool observedExcavator,
        bool observedFullMetal) => ordinaryEarly && (observedExcavator || observedFullMetal);


    public static XaiverMachinistQuickOption Toggle(XaiverMachinistQuickOption current, XaiverMachinistQuickOption flag)
    {
        var next = current ^ flag;
        if ((next & flag) == 0) return next;
        return flag switch
        {
            XaiverMachinistQuickOption.SpendResources => next & ~XaiverMachinistQuickOption.SaveResources,
            XaiverMachinistQuickOption.SaveResources => next & ~XaiverMachinistQuickOption.SpendResources,
            _ => next,
        };
    }

    public static bool ReserveResource(XaiverMachinistQuickOption options, XaiverBurstForecast window,
        bool opening, int amount, int nextGain) =>
        (options & XaiverMachinistQuickOption.SaveResources) != 0 && !opening &&
        window.Phase is XaiverBurstPhase.Building or XaiverBurstPhase.Preparing &&
        window.SecondsToWindow is > 0 and <= 24 &&
        amount is >= 0 and <= 100 && nextGain is >= 0 and <= 20 && amount + nextGain <= 100 && amount < 100;

    public static bool MayUseTactician(int level, uint hp, uint maxHp, bool sharedMitigationActive) =>
        level >= 56 && hp > 0 && maxHp > 0 && (ulong)hp * 100 <= (ulong)maxHp * MitigationHpPercent &&
        !sharedMitigationActive;

    public static bool MayUseBurstMedicine(bool alreadyWeaved, bool shortCycle, float gcdRemaining,
        bool readyWildfirePair, bool observedAreaBurst) =>
        !alreadyWeaved && !shortCycle && float.IsFinite(gcdRemaining) &&
        gcdRemaining is >= 1.85f and <= 3 && (readyWildfirePair || observedAreaBurst);

    public static bool ShouldWaitForOverheatShot(long unavailableMilliseconds) =>
        unavailableMilliseconds is >= 0 and < 300;

    public const float MinimumWeaveSeconds = 0.9f;
    private const float LatestBurstLeadSeconds = 1.4f;

    public static XaiverMachinistBurstDecision SelectBurstWeave(
        bool areaMode, int level, int heat, bool overheated, float gcdRemaining,
        bool wildfireReady, bool hyperchargeReady, bool wildfirePending, float ownWildfireRemaining,
        bool freeHypercharge = false, bool fullMetalBurstReady = false,
        bool preparingFullMetal = false, bool holdForObservedWindow = false, bool quickBurst = false,
        bool standardOpener = false, bool recurringWindow = false)
    {
        if (!float.IsFinite(gcdRemaining) || gcdRemaining < MinimumWeaveSeconds ||
            !float.IsFinite(ownWildfireRemaining) || ownWildfireRemaining < 0 ||
            level is < 1 or > 100 || heat is < 0 or > 100)
            return XaiverMachinistBurstDecision.HoldWeave;

        if (areaMode || level < 45 || overheated)
            return XaiverMachinistBurstDecision.ContinueNormalWeave;
        if (preparingFullMetal || (heat < 50 && !freeHypercharge))
            return XaiverMachinistBurstDecision.ContinueNormalWeave;

        // Do not rely on a queued/submitted cast. The live adapter must observe our debuff.
        if (wildfirePending && ownWildfireRemaining == 0)
            return XaiverMachinistBurstDecision.HoldWeave;
        if (ownWildfireRemaining > 0)
            return hyperchargeReady && XaiverBurstWindow.DamageSlots(ownWildfireRemaining, gcdRemaining, 1.5f) >= 4
                ? XaiverMachinistBurstDecision.ActivateHypercharge
                : XaiverMachinistBurstDecision.ContinueNormalWeave;

        if (holdForObservedWindow)
            return XaiverMachinistBurstDecision.ContinueNormalWeave;

        if (wildfireReady && (hyperchargeReady || fullMetalBurstReady))
            return gcdRemaining <= LatestBurstLeadSeconds ||
                ((quickBurst || standardOpener || recurringWindow) && gcdRemaining <= 1.75f && XaiverBurstWindow.DamageSlots(10, gcdRemaining, 1.5f) >= 5)
                ? XaiverMachinistBurstDecision.ApplyWildfire
                : XaiverMachinistBurstDecision.HoldWeave;
        return XaiverMachinistBurstDecision.ContinueNormalWeave;
    }

    // An observed near-ready recast can justify reserving the last ordinary weave,
    // but not the next weaponskill. An unknown recast or an unverified future
    // timeline window is not permission to hold. Require the existing late-pair
    // policy to be able to submit after the observed cooldown ends.
    public static bool ReserveImminentWildfireWeave(float? wildfireRecast, float gcdRemaining,
        int weavesUsed, bool legalWeave, bool shortCycle, bool pairEligible)
    {
        if (!pairEligible || !legalWeave || shortCycle || weavesUsed is < 0 or > 1 ||
            wildfireRecast is not float wait || !float.IsFinite(wait) || wait <= 0 ||
            !float.IsFinite(gcdRemaining) ||
            (weavesUsed == 0 && XaiverWeaveBudget.CanFitTwo(gcdRemaining)))
            return false;

        // Leave one native retry interval for observation; never hold across a
        // GCD boundary or assume that the cooldown has already completed.
        var laterRemaining = gcdRemaining - wait - XaiverWeaveBudget.RetryMilliseconds / 1000f;
        return XaiverWeaveBudget.CanWeave(weavesUsed, laterRemaining, false) &&
            PrioritizePairedWildfireOverFullMetal(true, laterRemaining);
    }

    public static bool PrioritizePairedWildfireOverFullMetal(bool pairReady, float gcdRemaining) =>
        pairReady && float.IsFinite(gcdRemaining) &&
        gcdRemaining >= MinimumWeaveSeconds && gcdRemaining <= 1.75f &&
        XaiverBurstWindow.DamageSlots(10, gcdRemaining, 1.5f) >= 5;

    public static bool ShouldTryPriorityOpeningSaw(XaiverMachinistQuickOption options,
        XaiverMachinistOpener step, bool sawAlreadyUsed) =>
        (options & XaiverMachinistQuickOption.PreferSaw) != 0 &&
        step == XaiverMachinistOpener.AirAnchor && !sawAlreadyUsed;

    public static bool TeachingPrefersOpeningAirAnchor(XaiverMachinistQuickOption options,
        int level, bool area, bool inCombat, long? combatElapsed, bool overheated, int battery, int heat)
        => level >= 76 && !area && !overheated && battery is >= 0 and <= 20 && heat is >= 0 and <= 30 &&
           (options & XaiverMachinistQuickOption.PreferSaw) == 0 &&
           (!inCombat || combatElapsed is >= 0 and <= XaiverInCombatOpener.LatestStartMilliseconds);

    public static bool PreferQuickSaw(XaiverMachinistQuickOption options, bool opening, bool overheated,
        bool reassembled, bool protectsBattery, bool fullMetalPending, float fullMetalSeconds, XaiverBurstPhase phase) =>
        (options & XaiverMachinistQuickOption.PreferSaw) != 0 && !opening && !overheated && !reassembled &&
        !protectsBattery && !fullMetalPending && (fullMetalSeconds == 0 || fullMetalSeconds > 5) &&
        phase is XaiverBurstPhase.Building or XaiverBurstPhase.Unknown;

    public static bool CanDumpResources(XaiverMachinistQuickOption options, bool opening, XaiverBurstForecast window) =>
        (options & XaiverMachinistQuickOption.SpendResources) != 0 && !opening &&
        window.Phase == XaiverBurstPhase.Building && window.SecondsToWindow is > 28 and <= XaiverBurstWindow.RepeatSeconds;

    public const float HyperchargeToolGuardSeconds = 9f;

    public static bool ShouldHoldHyperchargeForTools(float? drill, float? airAnchor, float? chainSaw, int drillCharges = -1)
    {
        // With one charge banked, protect the nearly completed second charge, not just the ready button.
        // With zero charges, a pending recharge alone must not block Hypercharge.
        var holdForDrill = drillCharges switch
        {
            0 => false,
            2 => true, // Capped: a Drill is ready and no new charge can accumulate.
            1 or -1 => ToolDue(drill), // -1: single-charge (level-synced) or unavailable.
            _ => false,
        };
        return holdForDrill || ToolDue(airAnchor) || ToolDue(chainSaw);
    }

    // Starting five short GCDs pushes the next normal weaponskill out by 7.5 s.
    // Hold only for a proc that the very next slot can actually save.
    public static bool ShouldProtectExcavator(float procSeconds, float nextGcdSeconds, bool toolUsable)
    {
        const float confirmMargin = .12f;
        const float fiveShots = 7.5f;
        return toolUsable && float.IsFinite(procSeconds) && float.IsFinite(nextGcdSeconds) &&
            nextGcdSeconds is >= 0 and <= 5 && procSeconds is > 0 and <= 31 &&
            procSeconds > nextGcdSeconds + confirmMargin &&
            procSeconds <= nextGcdSeconds + fiveShots + confirmMargin;
    }

    public static bool ToolDue(float? remaining) =>
        remaining is float seconds && float.IsFinite(seconds) && seconds is >= 0 and < HyperchargeToolGuardSeconds;

    public static bool ChargedDrillRefillsBeforeGcd(float? refill, float secondsUntilGcd) =>
        refill is float remaining && remaining > 0 && XaiverBatteryPlanner.RecastFinishesBeforeNextGcd(remaining, secondsUntilGcd);

    public static float? DrillChargeRemaining(float total, float elapsed, float chargeInterval) =>
        float.IsFinite(total) && float.IsFinite(elapsed) && float.IsFinite(chargeInterval) &&
        total > 0 && elapsed >= 0 && elapsed <= total && chargeInterval is > 0 and <= 30
            ? Math.Min(total - elapsed, chargeInterval - elapsed % chargeInterval)
            : null;

    // A confirmed party buff is independent evidence: if Wildfire is held or
    // the debuff wasn't observed, the projected refill must not veto a full Queen.
    public static bool IsConfirmedFullQueenWindow(XaiverBurstForecast window, int battery, float partyBuffSeconds) =>
        battery == 100 && float.IsFinite(partyBuffSeconds) && partyBuffSeconds is >= 7 and <= 60 &&
        (window.Phase is XaiverBurstPhase.Ready or XaiverBurstPhase.Active or XaiverBurstPhase.Unknown ||
         window.SecondsToWindow is > 0 and <= 28 or >= 95 and <= 120);

    // A stuck Ready signal is not raid buffs. Only recover a confirmed cap and
    // imminent overflow after waiting; the adapter still gives actual Wildfire first choice.
    public static bool ReleaseCappedQueenAfterStall(XaiverBurstForecast window, int battery,
        bool imminentOvercap, long readyHeldMilliseconds) =>
        battery == 100 && imminentOvercap && readyHeldMilliseconds >= 6_000 &&
        (window.Phase == XaiverBurstPhase.Ready ||
            window.Phase == XaiverBurstPhase.Building && window.SecondsToWindow is >= 90 and <= 120);

    public const float SoloQueenPrecastLead = 5.5f;

    public static bool QueenOwnsInitialWeave(bool legalWeave, bool openerQueen,
        bool livePriority, bool readyWildfireReserved) =>
        legalWeave && (openerQueen || livePriority && !readyWildfireReserved);

    public static bool HoldRecurringQueen(XaiverBurstForecast window, bool raidBuffWasSeen,
        float observedRaidBuff, int battery)
    {
        if (observedRaidBuff >= 7) return false;
        // Ready is not Active: if party buffs were seen earlier in this pull,
        // do not release Queen just because Wildfire's cooldown reached zero.
        if (window.Phase == XaiverBurstPhase.Ready) return raidBuffWasSeen;
        // Keep actual party-buff and stalled-Ready behavior unchanged. In solo
        // Preparing, release only a full Queen within her observed startup lead;
        // an impending overcap cannot cause an early first hit.
        if (window.Phase == XaiverBurstPhase.Active)
            return raidBuffWasSeen && window.ActiveSeconds > 6f;
        if (window.IsPreparing)
            return raidBuffWasSeen || battery != 100 || window.SecondsToWindow is not (> 0 and <= SoloQueenPrecastLead);
        return false;
    }

    public static bool CanFitFirstRepeatSecond(float windowLeft, float nextGcd) =>
        nextGcd >= MinimumWeaveSeconds && XaiverBurstWindow.DamageSlots(windowLeft, nextGcd, 1.5f) >= 4;

    // The proc must outlast the whole short-GCD phase and allow a normal GCD afterward.
    public static bool CanYieldFullMetalForSecondHypercharge(float procSeconds, float gcdSeconds,
        float nextGcd, float windowLeft) =>
        float.IsFinite(procSeconds) && float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.9f and <= 3.5f &&
        float.IsFinite(nextGcd) && nextGcd >= MinimumWeaveSeconds &&
        XaiverBurstWindow.DamageSlots(windowLeft, nextGcd, 1.5f) >= 5 &&
        procSeconds > 10f + gcdSeconds + .85f;

    // Only losing a Drill recharge is urgent in the bounded first-repeat exception.
    // The live caller independently protects an expiring Excavator. Ready Air Anchor
    // and Chain Saw have no expiring charge and keep their usual priority elsewhere.
    public static bool ProtectsFirstRepeatDrill(float? drill, int drillCharges, float nextGcd) =>
        drillCharges >= 2 || drillCharges == 1 && drill is >= 0 && drill <= nextGcd + 7.5f;

    public static bool HasTimeForHeatBridge(int heat, float windowLeft, float gcdSeconds) =>
        heat is >= 45 and < 50 && float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.9f and <= 3.5f &&
        XaiverBurstWindow.DamageSlots(windowLeft - gcdSeconds, 1.2f, 1.5f) >= 4;

    public static bool ShouldBankHeatForDouble(XaiverBurstForecast wildfire, int heat,
        float freeHeatSeconds, float? barrelRecast, bool recurring)
    {
        // With several tools available, the last 30 seconds may not contain
        // enough combo GCDs to recover a paid spend. Protect the paid charge
        // only when the separate free charge is expected at the observed window.
        if (!recurring || heat is < 0 or > 100 || wildfire.SecondsToWindow is not (> 0 and <= 35))
            return false;
        var until = wildfire.SecondsToWindow.Value;
        if (float.IsFinite(freeHeatSeconds) && freeHeatSeconds > 0)
            return freeHeatSeconds >= until + .5f;
        return heat is >= 50 and < 100 && barrelRecast is float recast &&
            float.IsFinite(recast) && recast >= 0 && recast <= until + 1.5f;
    }

    public static bool ReassembleNeedsChargeSpace(int charges, int max, float? untilRefill, float untilTool)
    {
        if (max is < 1 or > 2 || charges <= 0 || charges > max ||
            !float.IsFinite(untilTool) || untilTool is < 0 or > 3.5f)
            return false;
        return charges == max || untilRefill is float seconds && float.IsFinite(seconds) &&
            seconds >= 0 && seconds <= untilTool + 2.5f;
    }

    public static bool CanSpendHeat(int level, int heat, bool overheated, bool freeHypercharge) =>
        level >= 35 && !overheated && heat is >= 0 and <= 100 && (heat >= 50 || freeHypercharge);

    public static bool CanUseBarrel(int level, int heat, bool overheated, bool freeHypercharge, bool fullMetalReady) =>
        level >= 66 && heat is >= 0 and <= 100 && !overheated && !freeHypercharge && !fullMetalReady;

    public static bool CanUseFullMetal(int level, bool fullMetalReady, bool overheated, bool reassembled = false) =>
        level >= 100 && fullMetalReady && !overheated && !reassembled;

    public static long? ReadMachinistCountdown(bool active, bool showing, uint addon, uint initiator,
        float remaining, float previous)
    {
        if (!float.IsFinite(remaining) || remaining is <= 0 or > 120)
            return null;
        // If Active is unset, require a visible native countdown and a recent
        // positive change in the game's own remaining-time samples.
        if (!active && (!showing || addon == 0 || initiator == 0 ||
            !float.IsFinite(previous) || previous > 120 || previous - remaining is <= 0 or > 2.5f))
            return null;
        var milliseconds = (long)Math.Ceiling(remaining * 1000d);
        return milliseconds > 0 ? milliseconds : null;
    }

    public static bool CanPrepareCountdownReassemble(long? remainingMilliseconds, int level, bool areaMode,
        bool inCombat, bool alreadyPrepared, bool hasReassemble) =>
        level >= 10 && !areaMode && !inCombat && !alreadyPrepared && !hasReassemble &&
        remainingMilliseconds is > 0 and <= 5000;

    public static bool CanPrepareTool(int level, bool overheated, bool reassembled, bool pending, bool toolReady) =>
        level >= 10 && !overheated && !reassembled && !pending && toolReady;

    public static bool CanPrioritizeBarrel(XaiverMachinistOpener step) =>
        step is not (XaiverMachinistOpener.AirAnchor or XaiverMachinistOpener.Drill);

    public static bool ShouldPrepareFullMetal(XaiverBurstForecast wildfire, int level, bool areaMode,
        bool barrelEnabled, bool fullMetalReady, bool overheated, bool freeHypercharge, float? barrelRecast) =>
        !areaMode && level >= 100 && barrelEnabled && !fullMetalReady && !overheated && !freeHypercharge &&
        wildfire.IsPreparing && barrelRecast is float recast && float.IsFinite(recast) &&
        recast is >= 0 and <= 4.5f &&
        wildfire.SecondsToWindow is float start && recast <= start + 2.5f;

    public static bool ShouldDeployRobot(XaiverBurstForecast wildfire, int battery, int expectedGain,
        bool areaMode, bool urgentWindow) =>
        battery is >= 50 and <= 100 && expectedGain is >= 0 and <= 20 &&
        (battery == 100 || battery + expectedGain > 100 ||
         (areaMode && battery >= 80) ||
         (!areaMode && (urgentWindow || wildfire.Phase == XaiverBurstPhase.Active) && battery >= 80) ||
         (!areaMode && !wildfire.IsPreparing && wildfire.Phase != XaiverBurstPhase.Active && battery >= 90));

    // Native readiness alone is sufficient. During partial recharge a verified live charge can
    // be paired with the client check that excludes only the recast, never the target/other conditions.
    public static bool CanUseDamageCharge(bool nativeReady, bool readyIgnoringRecast, int observedCharges) =>
        nativeReady || (observedCharges > 0 && readyIgnoringRecast);

    public static int RecoverChargeCount(int nativeCharges, int verifiedSharedCharges, int maximum,
        bool knownRecast, bool cooldownActive, float chargeInterval, float earnedSeconds)
    {
        if (maximum is < 1 or > 3) return 0;
        var positive = Math.Clamp(Math.Max(nativeCharges, verifiedSharedCharges), 0, maximum);
        if (!knownRecast) return positive;
        if (!cooldownActive) return maximum;
        if (!float.IsFinite(chargeInterval) || chargeInterval is < 5 or > 120 ||
            !float.IsFinite(earnedSeconds) || earnedSeconds < 0 || earnedSeconds > chargeInterval * maximum + 1)
            return positive;
        return Math.Max(positive, Math.Clamp((int)MathF.Floor(earnedSeconds / chargeInterval), 0, maximum));
    }

    public static bool CanWeaveOverheatDamage(int used, float remaining, float animationLock) =>
        CheckOverheatDamageWeave(used, remaining, animationLock) == XaiverWeaveCheck.Allowed;

    public static XaiverWeaveCheck CheckOverheatDamageWeave(int used, float remaining, float animationLock) =>
        XaiverWeaveBudget.CheckWindow(used, remaining, shortGcd: true, animationLock,
            maximum: 1.75f, minimum: .76f);

    public static bool PreferSecondCharge(int firstCharges, int firstMaximum, int secondCharges, int secondMaximum,
        bool? lastWasFirst, bool areaMode)
    {
        bool full1 = firstMaximum > 0 && firstCharges >= firstMaximum;
        bool full2 = secondMaximum > 0 && secondCharges >= secondMaximum;
        if (full1 != full2) return full2;
        if (firstCharges != secondCharges) return secondCharges > firstCharges;
        return lastWasFirst ?? areaMode;
    }

    public static XaiverMachinistSawForm ResolveSawForm(int level, bool adjustedBase, bool adjustedFollowUp,
        float observedExcavatorSeconds, bool waitingForExcavator, bool followUpPending)
    {
        if (level < 90 || adjustedBase == adjustedFollowUp ||
            !float.IsFinite(observedExcavatorSeconds) || observedExcavatorSeconds is < 0 or > 31)
            return XaiverMachinistSawForm.None;

        if (adjustedFollowUp)
            return level >= 96 && observedExcavatorSeconds > 0 && !followUpPending
                ? XaiverMachinistSawForm.Excavator : XaiverMachinistSawForm.None;

        // Status and slot replacement can arrive on different frames. Do not treat the displayed base
        // action as a new Chain Saw while a proc is still live or during the bounded confirmation gap.
        return observedExcavatorSeconds == 0 && !waitingForExcavator
            ? XaiverMachinistSawForm.ChainSaw : XaiverMachinistSawForm.None;
    }

    public static bool IsExcavatorExpiring(float remaining, bool shortCycle) =>
        float.IsFinite(remaining) && remaining > 0 && remaining <= (shortCycle ? 1.75f : 3f);

    /// <summary>Uses only enabled tool cooldown estimates; future combo uptime is deliberately not assumed.</summary>
    public static int ProjectBatteryBeforeBurst(float? airAnchorReady, float? chainSawReady, bool haveExcavator, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds is < 0 or > 120) return 0;
        return Math.Min(100, 20 * ToolUses(airAnchorReady, 40, seconds) +
            (haveExcavator ? 40 : 20) * ToolUses(chainSawReady, 60, seconds));

        static int ToolUses(float? ready, float recast, float horizon) =>
            ready is float r && float.IsFinite(r) && r >= 0 && r + 5 <= horizon
                ? 1 + (int)MathF.Floor((horizon - 5 - r) / recast) : 0;
    }

    public static XaiverMachinistOpener BeginOpener(int level, bool area, float? wildfireRecast, int heat, int battery,
        float? airAnchorRecast = null)
    {
        if (level < 100 || area || wildfireRecast != 0 || heat is < 0 or > 30 || battery is < 0 or > 20)
            return XaiverMachinistOpener.Done;
        return battery == 20 && airAnchorRecast is >= 37 and <= 41
            ? XaiverMachinistOpener.Drill : XaiverMachinistOpener.AirAnchor;
    }

    public static XaiverMachinistOpener AdvanceOpener(XaiverMachinistOpener step, bool actionAccepted,
        bool sawAlreadyUsed = false)
    {
        if (!actionAccepted) return XaiverMachinistOpener.Done;
        var next = XaiverInCombatOpener.NextMachinist(step);
        return sawAlreadyUsed && next == XaiverMachinistOpener.ChainSaw ? XaiverMachinistOpener.Excavator : next;
    }

    public static bool WaitForOpenerExcavator(XaiverMachinistOpener step, bool toolEnabled,
        bool pendingChainSawOrObservedProc, long waitedMilliseconds) =>
        step == XaiverMachinistOpener.Excavator && toolEnabled && pendingChainSawOrObservedProc &&
        waitedMilliseconds is >= 0 and <= 280;

    public static bool IsOpeningQueen(int battery, bool opening, long sinceOpenerExcavator) =>
        opening && battery == 60 && sinceOpenerExcavator is >= 0 and <= 6_000;

    public static bool WaitForWildfireBeforeFullMetal(float remainingFullMetal, float observedWildfire,
        long sinceWildfireSubmit) =>
        float.IsFinite(remainingFullMetal) && remainingFullMetal > 3 &&
        observedWildfire == 0 && sinceWildfireSubmit is >= 0 and <= 650;

    public static bool ObservedNewWeaponCycle(float previousElapsed, float elapsed) =>
        float.IsFinite(previousElapsed) && float.IsFinite(elapsed) &&
        elapsed >= 0 && previousElapsed - elapsed > .25f;

    public static bool CanSpendOffWindowToPreventOverflow(XaiverBurstForecast burst, int battery,
        int knownNextBatteryGain, int conservativeRebuild) =>
        burst.Phase == XaiverBurstPhase.Building && burst.SecondsToWindow is >= 60 &&
        battery is >= 50 and < 100 && knownNextBatteryGain is > 0 and <= 20 &&
        battery + knownNextBatteryGain > 100 && conservativeRebuild >= 100;

    public static bool ShouldDeployQueen(XaiverBurstForecast burst, int battery, bool openingAfterExcavator,
        float observedPartyBuffSeconds, int conservativeRebuild, bool openingPhase, int knownNextBatteryGain = 0)
    {
        if (battery is < 50 or > 100) return false;
        var observedBuff = float.IsFinite(observedPartyBuffSeconds) && observedPartyBuffSeconds >= 7;
        if (openingPhase && openingAfterExcavator && battery == 60)
            return true;
        // Lower-charge casts may prevent overflow only outside the protected 120s burst,
        // with a bounded estimate that there is enough time to rebuild all 100 Battery.
        if (battery != 100)
            return CanSpendOffWindowToPreventOverflow(burst, battery, knownNextBatteryGain, conservativeRebuild);
        if (burst.Phase is XaiverBurstPhase.Active or XaiverBurstPhase.Ready)
            return true;
        if (burst.Phase == XaiverBurstPhase.Preparing)
            return burst.SecondsToWindow is > 0 and <= 6;
        if (burst.Phase == XaiverBurstPhase.Unknown) return observedBuff || conservativeRebuild >= 100;
        return burst.SecondsToWindow is >= 60 && conservativeRebuild >= 100;
    }

    public static bool ShouldReserveHypercharge(XaiverBurstForecast burst, int heat,
        float freeHeatSeconds, int nextHeatGain)
    {
        if (burst.Phase is not (XaiverBurstPhase.Preparing or XaiverBurstPhase.Building) ||
            burst.SecondsToWindow is not float time || time is <= 0 or > 12 ||
            heat is < 0 or > 100 || nextHeatGain is < 0 or > 10)
            return false;

        // A free charge can be banked only if the actual buff lasts until the setup.
        if (float.IsFinite(freeHeatSeconds) && freeHeatSeconds > 0)
            return freeHeatSeconds >= time + .5f;
        // A paid spend near the window leaves the next paid use short unless Heat is already full.
        return heat < 100 || nextHeatGain == 0;
    }

    // A one-slot handoff is allowed only when Full Metal can be spent and
    // its animation can finish before the observed next Wildfire is ready.
    public static bool CanYieldFullMetalForBattery(XaiverBurstForecast wildfire, float procSeconds,
        float timeToNextGcd, float gcd, bool wildfirePendingOrActive, int observedBattery)
    {
        if (observedBattery != 90 || wildfirePendingOrActive || !float.IsFinite(procSeconds) ||
            !float.IsFinite(timeToNextGcd) || timeToNextGcd is < 0 or > 5 ||
            !float.IsFinite(gcd) || gcd is < 1.9f or > 3.5f ||
            wildfire.Phase is not (XaiverBurstPhase.Building or XaiverBurstPhase.Preparing) ||
            wildfire.SecondsToWindow is not float untilWildfire || !float.IsFinite(untilWildfire))
            return false;
        var required = timeToNextGcd + gcd + .85f;
        return procSeconds > required && untilWildfire > required;
    }

    // Once Wildfire is observed, allow a deferred Full Metal to wait out the debuff
    // only if the proc can survive a full regular GCD after it ends. Never guess an expiry.
    public static bool CanWaitForWildfireEnd(float procSeconds, float observedWildfireSeconds, float gcdSeconds) =>
        float.IsFinite(procSeconds) && float.IsFinite(observedWildfireSeconds) &&
        observedWildfireSeconds is > 0 and <= 10.5f &&
        float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.9f and <= 3.5f &&
        procSeconds > observedWildfireSeconds + gcdSeconds + .85f;

    // The recurring proc can be prepared up to 12 seconds before Wildfire, even
    // with no Heat yet. Don't spend it in that gap merely because pairing isn't
    // legal on this frame. An observed raid buff already gives a real window;
    // release near expiry, and never infer a burst from an unknown cooldown.
    public static bool WaitForRecurringWildfireBeforeFullMetal(XaiverBurstForecast wildfire,
        float observedBuffSeconds, float procSeconds, float gcdSeconds)
    {
        if (!float.IsFinite(observedBuffSeconds) || observedBuffSeconds > 0 ||
            !float.IsFinite(procSeconds) || !float.IsFinite(gcdSeconds) || gcdSeconds is < 1.9f or > 3.5f)
            return false;
        var safety = Math.Max(5f, gcdSeconds + .85f);
        if (wildfire.Phase == XaiverBurstPhase.Ready) return procSeconds > safety;
        return wildfire.Phase is (XaiverBurstPhase.Building or XaiverBurstPhase.Preparing) &&
            wildfire.SecondsToWindow is float wait && wait is > 0 and <= 12f &&
            procSeconds > wait + safety;
    }

    // Hold the visible damage GCD only briefly when a party buff was seen on this pull.
    // Do not hold a proc near expiry or make a solo pull wait for buffs it does not have.
    public static bool WaitForPartyBuffBeforeFullMetal(XaiverBurstForecast wildfire,
        bool raidBuffWasSeen, float observedBuffSeconds, float procSeconds) =>
        raidBuffWasSeen && float.IsFinite(observedBuffSeconds) && observedBuffSeconds <= 0 &&
        float.IsFinite(procSeconds) && procSeconds > 5f &&
        (wildfire.Phase == XaiverBurstPhase.Ready ||
            wildfire.Phase == XaiverBurstPhase.Active && wildfire.ActiveSeconds > 7.5f);

    public static bool MayUseFullMetalInWindow(XaiverBurstForecast wildfire, float fullMetalSeconds,
        float nativeWildfireSeconds, bool canPair)
    {
        if (!float.IsFinite(fullMetalSeconds) || fullMetalSeconds <= 0) return false;
        if (!canPair || fullMetalSeconds <= 3 || nativeWildfireSeconds > 0) return true;
        // With Wildfire enabled and close, wait for the actual debuff rather than assuming send success.
        return wildfire.Phase != XaiverBurstPhase.Ready &&
            (wildfire.Phase != XaiverBurstPhase.Preparing || wildfire.SecondsToWindow is > 5);
    }

    public static bool PreferAreaOverheat(bool areaMode, int level) => areaMode && level >= 52;
    public static bool PreferAreaFiller(bool areaMode, int level) => areaMode && level >= 18;
    public static bool CanApplyBioblaster(bool areaMode, int level, bool ownDotActive, bool pending) =>
        areaMode && level >= 72 && !ownDotActive && !pending;
}


/// <summary>Own Wildfire confirms the start; keep the recurring 20s lane after its 10s debuff ends.
/// Count actual Overheat transitions, never attempted sends or repeated frames of the same buff.</summary>
public struct XaiverMachinistDoubleBurst
{
    private long started, overheatOnset;
    private bool recurring, wasOverheated, observedOpening;
    private int observedRecurringWindows;
    public int Confirmed { get; private set; }

    public void Observe(long now, float ownWildfireSeconds, bool isRecurring, bool overheated, bool countCarryIn = false)
    {
        if (!wasOverheated && overheated) overheatOnset = now;
        if (now > 0 && ownWildfireSeconds is > 0 and <= 10.5f &&
            (started == 0 || now - started >= 90_000))
        {
            started = Math.Max(1, now - (long)Math.Max(0, 10_000 - ownWildfireSeconds * 1000));
            recurring = isRecurring;
            if (recurring && observedOpening) observedRecurringWindows = Math.Min(2, observedRecurringWindows + 1);
            else if (!recurring) observedOpening = true;
            Confirmed = countCarryIn && recurring && wasOverheated && overheated &&
                overheatOnset > 0 && started - overheatOnset is >= 0 and <= 3000 ? 1 : 0;
        }
        if (!wasOverheated && overheated && SecondsLeft(now) > 0)
            Confirmed = Math.Min(2, Confirmed + 1);
        wasOverheated = overheated;
    }

    public readonly float SecondsLeft(long now) =>
        recurring && started > 0 && now >= started
            ? Math.Max(0, 20 - (now - started) / 1000f) : 0;

    public readonly bool IsFirstRecurringWindow(long now) =>
        observedOpening && observedRecurringWindows == 1 && SecondsLeft(now) > 0;

    public readonly bool CanPrioritizeFirstRepeatSecond(long now, float partyBuffSeconds,
        float gcdRemaining, bool hardTool) =>
        IsFirstRecurringWindow(now) && Confirmed == 1 && !hardTool &&
        XaiverMachinistLivePolicy.CanFitFirstRepeatSecond(
            Math.Max(partyBuffSeconds, SecondsLeft(now)), gcdRemaining);

    // After one confirmed Overheat, an ordinary recharge must not take a
    // proven five-shot second slot in actual party buffs. This does not relax
    // the first-repeat-only four-shot path or any live spend/readiness guard.
    public readonly bool CanYieldOrdinaryToolsForObservedSecond(long now, float partyBuffSeconds,
        float gcdRemaining, bool hardTool) =>
        !IsFirstRecurringWindow(now) && Confirmed == 1 && !hardTool &&
        partyBuffSeconds is > 0 and <= 60 &&
        CanFitFullSequence(now, gcdRemaining) &&
        XaiverBurstWindow.DamageSlots(partyBuffSeconds, gcdRemaining, 1.5f) >= 5;

    public readonly bool CanStart(long now) => SecondsLeft(now) <= 0 || Confirmed < 2;

    public readonly bool CanFitFullSequence(long now, float gcdRemaining) =>
        SecondsLeft(now) > 0 && gcdRemaining >= XaiverMachinistLivePolicy.MinimumWeaveSeconds &&
        XaiverBurstWindow.DamageSlots(SecondsLeft(now), gcdRemaining, 1.5f) >= 5;

    public readonly bool PreferSecond(long now, float gcdRemaining, bool nativeReady) =>
        nativeReady && Confirmed == 1 && CanFitFullSequence(now, gcdRemaining);
}


/// <summary>Tracks one observed party countdown without counting manual preparation as an automatic send.</summary>
public sealed class XaiverMachinistCountdownState
{
    private long? previous;
    private int? observedCharges;
    public bool Consumed { get; private set; }
    public bool AutoSubmitted { get; private set; }

    // A positive countdown jump can be a fresh pull even without an idle sample.
    // An existing cooldown is not proof of a manual cast during this attempt.
    public bool Observe(long? remaining, int? charges, bool buffPresent)
    {
        if (remaining is not (> 0))
        {
            var ended = previous.HasValue;
            Reset();
            return ended;
        }
        var restarted = previous is { } prior && remaining.Value > prior + 750;
        if (restarted) Reset();
        previous = remaining;
        if (charges is >= 0 and <= 2)
        {
            if (observedCharges.HasValue && charges.Value < observedCharges.Value)
                Consumed = true;
            observedCharges = charges;
        }
        if (buffPresent) Consumed = true;
        return restarted;
    }

    public void MarkSubmitted() => Consumed = AutoSubmitted = true;

    public void Reset()
    {
        previous = null;
        observedCharges = null;
        Consumed = AutoSubmitted = false;
    }
}


// Some countdown addon states leave PrevTimeRemaining at the original request.
// Confirm motion ourselves using consecutive native values; never extrapolate.
public sealed class XaiverMovingCountdown
{
    private uint addon, initiator;
    private float last;
    private long sampleAt, confirmedAt = -1;

    public long? Observe(bool showing, uint newAddon, uint newInitiator, float remaining, long now)
    {
        if (!showing || newAddon == 0 || newInitiator == 0 ||
            !float.IsFinite(remaining) || remaining is <= 0 or > 120)
        {
            Reset();
            return null;
        }
        if (addon != newAddon || initiator != newInitiator || now < sampleAt ||
            now - sampleAt > 1750 || remaining > last)
        {
            addon = newAddon;
            initiator = newInitiator;
            last = remaining;
            sampleAt = now;
            confirmedAt = -1;
            return null;
        }
        var difference = last - remaining;
        if (difference > 0)
        {
            confirmedAt = difference <= 2.5f ? now : -1;
            last = remaining;
            sampleAt = now;
        }
        return confirmedAt >= 0 && now - confirmedAt <= 350
            ? (long)Math.Ceiling(remaining * 1000d) : null;
    }

    public void Reset()
    {
        addon = initiator = 0;
        last = 0;
        sampleAt = 0;
        confirmedAt = -1;
    }
}
