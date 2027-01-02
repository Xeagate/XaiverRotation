namespace XaiverRotation.Engine;

public enum XaiverReaperWeave { None, Void, Arcane, Sacrificium }

public static class XaiverReaperPolicy
{
    public const uint DeathsDesign = 2586;
    public const uint SoulReaver = 2587;
    public const uint EnhancedGibbet = 2588;
    public const uint EnhancedGallows = 2589;
    public const uint EnhancedVoidReaping = 2590;
    public const uint EnhancedCrossReaping = 2591;
    public const uint ImmortalSacrifice = 2592;
    public const uint Enshrouded = 2593;
    public const uint ArcaneCircle = 2599;
    public const uint BloodsownCircle = 2601;
    public const uint Oblatio = 3857;
    public const uint Executioner = 3858;
    public const uint PerfectioOcculta = 3859;
    public const uint PerfectioParata = 3860;
    public const uint IdealHost = 3905;

    public const int CandidatePollMilliseconds = 16;
    public const int AfterAcceptedMilliseconds = 75;
    public const int ShroudPollMilliseconds = 8;
    public const int AfterShroudGcdMilliseconds = 36;
    public const int AfterShroudWeaveMilliseconds = 24;
    public const int VoidRefreshWaitMilliseconds = 120;
    public const int ExecutionerHandoffMilliseconds = 750;
    public const float ReapingQueueMarginSeconds = .05f;

    // A known buff selects its enabled action even on the frame before it becomes
    // usable. A deliberately disabled action does not suppress the remaining route.
    public static int EnhancedLane(bool firstBuff, bool firstEnabled, bool secondBuff, bool secondEnabled) =>
        firstBuff && firstEnabled ? 1 : secondBuff && secondEnabled ? 2 : 0;

    public static bool WhorlCoversSelected(float centerDistance, bool packQualifies) =>
        packQualifies && float.IsFinite(centerDistance) && centerDistance is >= 0 and <= 5;

    public const float GrimConeRange = 8;
    public const float ShroudFinisherRange = 25;

    // An outer committed cone still requires the real native ready/geometry
    // checks in the selector, and never opens a new Soul/Executioner sequence.
    public static bool WithinPositionalHandoff(bool sameTarget,long elapsed,int recastMilliseconds) =>
        sameTarget&&recastMilliseconds is >=1800 and <=3500&&elapsed>=0&&elapsed<recastMilliseconds+100;

    public static bool MayTryCommittedOuterCone(float distance,bool engaged) =>
        engaged&&float.IsFinite(distance)&&distance>XaiverMeleeUptime.MeleeReach&&distance<=GrimConeRange;

    public static bool MayTryCommittedMeleeEdge(float distance,float actorRadius,bool engaged) =>
        engaged && float.IsFinite(distance) && float.IsFinite(actorRadius) && actorRadius > 0 &&
        distance > XaiverMeleeUptime.MeleeReach && distance <= XaiverMeleeUptime.MeleeReach + actorRadius;

    public static bool ObservedOpeningBuilder(long openedAt,long now,string? previous) =>
        openedAt >= 0 && now >= openedAt && now-openedAt <= 10000 &&
        previous is "Shadow of Death" or "Whorl of Death";

    public static float? BuilderRefillSeconds(float total,float elapsed)
    {
        if (!float.IsFinite(total)||!float.IsFinite(elapsed)||elapsed<0||elapsed>=total ||
            !(total is >=29.5f and <=30.5f || total is >=59.5f and <=60.5f)) return null;
        var left=total-elapsed;
        return left<=30.5f ? left : null;
    }

    public static bool BuilderChargeAtRisk(int charges,int maximum,float? refill,float gcdSeconds) =>
        maximum==2 && (charges==2 || charges==1 && float.IsFinite(gcdSeconds) &&
            gcdSeconds is >=1.8f and <=3.5f && refill is >0 && refill<=gcdSeconds*2+.25f);

    public static int ReapingLane(bool voidBuff, bool voidEnabled, bool crossBuff, bool crossEnabled,
        string? previousReaping, int previousStack, int stack)
    {
        // A native decrement after our exact sent Reaping is stronger evidence than
        // the old enhancement still lingering in the status list for a frame.
        if (stack is >= 1 and <= 4 && previousStack == stack + 1)
        {
            if (previousReaping == "Void Reaping" && crossEnabled) return 2;
            if (previousReaping == "Cross Reaping" && voidEnabled) return 1;
        }
        return EnhancedLane(voidBuff, voidEnabled, crossBuff, crossEnabled);
    }

    public static XaiverReaperWeave ShroudWeave(int stack, bool voidReady, bool reserveVoid,
        bool arcaneReady, bool sacrificiumReady, bool holdSacrificium)
    {
        if (stack is < 1 or > 5) return XaiverReaperWeave.None;
        if (voidReady) return XaiverReaperWeave.Void;
        if (reserveVoid) return XaiverReaperWeave.None;
        // A native-ready party buff takes the next non-owed legal weave.
        if (arcaneReady) return XaiverReaperWeave.Arcane;
        if (sacrificiumReady && !holdSacrificium) return XaiverReaperWeave.Sacrificium;
        return arcaneReady ? XaiverReaperWeave.Arcane : XaiverReaperWeave.None;
    }

    // The generic starter's recast can outlive the short native Reaping recast.
    // Under missing native data, the fallback only reduces an already-active window.
    public static float ReapingWeaveRemaining(float remaining, float nativeRemaining, long elapsedMilliseconds) =>
        Math.Min(remaining, float.IsFinite(nativeRemaining) && nativeRemaining > 0
            ? nativeRemaining
            : Math.Max(0f, 1.5f - elapsedMilliseconds / 1000f));

    public static bool CanUseShroudWindow(bool gcdReady, int stack, int occupiedStack,
        bool gaugePending, int used, float remaining, float animationLock, bool shortGcd = false) =>
        !gcdReady && stack is >= 1 and <= 5 && stack != occupiedStack && !gaugePending &&
        (stack == 5
            ? XaiverWeaveBudget.CanWeave(used, remaining, shortGcd, animationLock)
            // 1.5-second Reaping already waits for the actual preceding client lock.
            // Reserve a complete ordinary ability lock, with a short Reaping-only queue margin.
            : XaiverWeaveBudget.CheckWindow(used, remaining, true, animationLock, 1.5f,
                animationLock + XaiverWeaveBudget.DefaultAbilityLockSeconds + ReapingQueueMarginSeconds) ==
                    XaiverWeaveCheck.Allowed);

    public static bool HasExecutioner(int level, bool hasStatus, bool hasExactNativeMorph) =>
        level >= 96 && (hasStatus || hasExactNativeMorph);

    public static bool WaitForExecutioner(int level, bool hasExecutioner, long now, long acceptedUntil) =>
        level >= 96 && !hasExecutioner && now < acceptedUntil;

    // A Reaping at stacks 4 and 2 should produce the second Void charge of the pair.
    // Prediction protects a brief observation window only; it never authorizes the action.
    public static bool OwesVoidSpender(int stack, int voidShroud, int spentAtStack, int lastReapedAtStack) =>
        stack is >= 1 and <= 4 && spentAtStack != stack &&
        (voidShroud >= 2 || stack is 1 or 3 && lastReapedAtStack == stack + 1);

    public static bool WaitForVoidRefresh(bool owed, float seconds, long waitingMilliseconds) =>
        owed && float.IsFinite(seconds) && seconds >= 2.7f &&
        waitingMilliseconds is >= 0 and < VoidRefreshWaitMilliseconds;

    public static bool WaitForReapConfirmation(int sentAtStack, int currentStack, long elapsed) =>
        sentAtStack > 0 && sentAtStack == currentStack && elapsed is >= 0 and <= 750;

    public static bool IsVoidSpender(string? action) => action is "Lemure's Slice" or "Lemure's Scythe";

    // Blood Stalk is usable at 50 and Grim Swathe at 55; Enhanced Avatar first
    // makes them commit a Soul Reaver follow-up at level 70.
    public static bool CanStartSoulSpender(int syncedLevel, bool reaverFinisherEnabled) =>
        syncedLevel >= 50 && (syncedLevel < 70 || reaverFinisherEnabled);

    // Each follow-up generates 10 Shroud once the gauge is unlocked; Gluttony
    // reserves two follow-ups. A disabled Enshroud is not a reason to stop spending Soul.
    public static bool HasShroudHeadroomForSoul(int level, int shroud, bool canEnshroud, bool gluttony)
        => level < 80 || !canEnshroud || shroud >= 0 && shroud <= (gluttony ? 80 : 90);

    public static bool IsReaping(string? action) => action is "Void Reaping" or "Cross Reaping" or "Grim Reaping";

    public static bool UseSingleWeave(float observedCycle, string? latestWeaponskill) =>
        observedCycle is > 0 and <= 2.05f || IsReaping(latestWeaponskill);

    public static bool MayHarvest(bool sacrifice, bool bloodsown, bool idealHost, bool occulta, bool parata) =>
        sacrifice && !bloodsown && !idealHost && !occulta && !parata;

    // A confirmed last-stack Communio is valuable, but an impossible cast must not freeze the player.
    public static bool PreserveLastLemure(bool communioEnabled, float enshroudSeconds) =>
        communioEnabled && enshroudSeconds > 1.6f;

    // Native Parata can reach us one or more frames after Communio completes.
    public static int PerfectioHandoffMilliseconds(int castMilliseconds) =>
        Math.Clamp(castMilliseconds, 0, 3000) + 750;

    public static bool HasPendingPerfectio(bool enabled, float parataSeconds, long now, long handoffUntil) =>
        enabled && (parataSeconds > 0 || now < handoffUntil);

    public static bool IsExpiring(float seconds) => seconds is > 0 and <= 3;

    public static bool HoldForHarvest(bool harvestEnabled, bool sacrifice, bool bloodsown, bool idealHost) =>
        harvestEnabled && (sacrifice || bloodsown) && !idealHost;
}
