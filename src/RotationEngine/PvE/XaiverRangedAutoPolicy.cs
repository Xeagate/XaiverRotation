namespace XaiverRotation.Engine;

public static class XaiverRangedAutoPolicy
{
    public static bool IsDancerImprovisationChannel(uint status, uint source, uint self, float remaining) =>
        status == 1827 && self != 0 && source == self && float.IsFinite(remaining) && remaining > 0;

    // A native-ready Devilment need not wait for a Technical Step that the player
    // cannot learn/use at this synced level or has explicitly disabled. Unknown
    // quest state is not a reason to break a valid two-minute alignment.
    public static bool DancerTechnicalUnavailable(uint effectiveLevel, bool sequenceEnabled,
        bool verifiedTechnicalRow, bool technicalEnabled, bool? questUnlocked) =>
        effectiveLevel < 70 || !sequenceEnabled || !verifiedTechnicalRow ||
        !technicalEnabled || questUnlocked == false;

    public static bool MayFinishDance(string adjustedFinish, int stepCount) => adjustedFinish switch
    {
        "Standard Finish" or "Double Standard Finish" => stepCount == 2,
        "Technical Finish" or "Quadruple Technical Finish" => stepCount == 4,
        _ => false,
    };

    public static bool IsDancerStepRow(uint row, string name) => (row, name) is
        (15999, "Emboite") or (16000, "Entrechat") or (16001, "Jete") or (16002, "Pirouette");

    public static bool IsDancerFinishRow(string baseName, uint row, string name) => (baseName, row, name) is
        ("Standard Step", 16003, "Standard Finish") or ("Standard Step", 16192, "Double Standard Finish") or
        ("Technical Step", 16004, "Technical Finish") or ("Technical Step", 16196 or 33218, "Quadruple Technical Finish");

    // These verified weapon skills impose a 1 / 1.5s shared cycle, rather than the
    // nominal Cascade cycle. Keep one slot even if the sampled lookup reports normal recast.
    public static bool IsDancerShortDanceCycle(uint acceptedActionRow) => acceptedActionRow is
        15997 or 15998 or 15999 or 16000 or 16001 or 16002 or 16003 or 16004 or 16192 or 16196 or 33218;

    // Reads the same native group snapshot consumed by the live bridge. The
    // official Step has its own cooldown plus the shared ordinary GCD.
    public static float? ReadDancerTechnicalPreparationWindow(uint row, bool nonRecastReady,
        int primaryGroup, int additionalGroup, bool? primaryActive, bool? sharedActive,
        float total, float elapsed)
    {
        const int sharedGcdGroup = 57;
        if (row != 15998 || !nonRecastReady || primaryGroup < 0 || primaryGroup == sharedGcdGroup ||
            additionalGroup != sharedGcdGroup || primaryActive != false || sharedActive != true ||
            !float.IsFinite(total) || total is < 2.05f or > 2.5f ||
            !float.IsFinite(elapsed) || elapsed < 0 || elapsed > total)
            return null;
        return total - elapsed;
    }

    // A preparation receipt comes from the current planner's exact native-ready
    // Technical Step choice, never from an approaching cooldown or an ongoing dance.
    // The ordinary GCD must keep the whole existing item-weave budget.
    public static bool MayPrepareDancerTechnicalMedicine(XaiverDancerAction selected,
        uint nativeRow, bool nativeReady, bool dancing, bool improvising, bool gcdWindow,
        bool shortCycle, int weavesUsed, float remaining, bool competingBoundary) =>
        selected == XaiverDancerAction.TechnicalStep && nativeRow == 15998 &&
        nativeReady && !dancing && !improvising && !gcdWindow && !competingBoundary &&
        remaining <= 2.5f &&
        XaiverMachinistLivePolicy.MayUseBurstMedicine(weavesUsed != 0, shortCycle, remaining, true, false);

    // Four stacks in Army's Paeon can leave only a safe single weave even when a
    // normally geared 2.50s set is still just above the generic 2.05s threshold.
    public static bool IsBardFullPaeonCycle(string song, double remaining, int repertoire) =>
        song == "ArmysPaeon" && double.IsFinite(remaining) && remaining > 0 && repertoire == 4;

    public static bool TargetInDanceFinishRange(float distanceToHitbox) =>
        float.IsFinite(distanceToHitbox) && distanceToHitbox <= 15;

    // This mid-cycle spend is useful once Apex can generate Blast Arrow, but not when a
    // freshly observed party-buff window is expected before the resources can be rebuilt.
    public static bool IsBardMidcycleApexWindow(string song, double remaining, uint level, bool partyBurstApproaching) =>
        level >= 86 && !partyBurstApproaching && song == "MagesBallad" &&
        double.IsFinite(remaining) && remaining is >= 18 and <= 22;

    // Early changes require the expected next song, not an opportunistic replacement. Preserve
    // the current song when a cooldown, skill setting, or level sync rules out that transition.
    public static XaiverBardAction SongTransition(string currentSong, string lastSong, double remaining,
        IReadOnlySet<XaiverBardAction> ready, XaiverBardSongDurations? planned = null, bool allowDefaultCatchup = false,
        int orderIndex = 0, uint effectiveLevel = 100,
        double? paeonRecastRemaining = null, double? balladRecastRemaining = null)
    {
        if (!double.IsFinite(remaining) || remaining is < 0 or > XaiverBardSongDurations.MaxSeconds)
            return XaiverBardAction.None;
        if (remaining == 0) return NextSong(lastSong, ready, orderIndex, effectiveLevel);
        var duration = (planned ?? XaiverBardSongDurations.Default).Normalize();
        var elapsed = XaiverBardSongDurations.MaxSeconds - remaining;
        // The native 120s Minuet recast is the anchor. Allow Paeon to absorb up to
        // eight seconds of late weaves on the first two songs, but only in the default
        // plan and only once Minuet actually enters the ready set below.
        var canCatchUp = allowDefaultCatchup && effectiveLevel >= 52 && NormalizeSongOrder(orderIndex) == 0 &&
            duration == XaiverBardSongDurations.Default &&
            CanCoverNextPaeon(paeonRecastRemaining, balladRecastRemaining, duration);
        var paeonCutoff = canCatchUp ? duration.ArmysPaeon - 8 : duration.ArmysPaeon;
        var cutoff = currentSong switch
        {
            "WanderersMinuet" => duration.WanderersMinuet,
            "MagesBallad" => duration.MagesBallad,
            "ArmysPaeon" => paeonCutoff,
            _ => int.MaxValue,
        };
        if (elapsed < cutoff) return XaiverBardAction.None;
        var order = SongOrders[NormalizeSongOrder(orderIndex)];
        var current = Array.IndexOf(order, SongAction(currentSong));
        if (current < 0) return XaiverBardAction.None;
        var next = order[(current + 1) % order.Length];
        if (IsSongLearned(next, effectiveLevel) && ready.Contains(next)) return next;
        // At levels without the planned next song, a different learned song
        // may rescue the final 1.5s. This never skips an unlocked but held or
        // cooling song, never repeats the active song, and leaves 100 unchanged.
        if (remaining > 1.5 || IsSongLearned(next, effectiveLevel))
            return XaiverBardAction.None;
        var fallback = order[(current + 2) % order.Length];
        return fallback != order[current] && IsSongLearned(fallback, effectiveLevel) && ready.Contains(fallback)
            ? fallback : XaiverBardAction.None;
    }

    // Early Paeon cuts must not create a later silent period. Ballad may need to
    // wait for its own recast after the planned Minuet cut, but never beyond 45s.
    // The next Ballad can cover at most its real 45s lifetime. Missing/invalid
    // native samples do not authorize an early cut; the normal 34s plan remains.
    public static bool CanCoverNextPaeon(double? paeon, double? ballad, XaiverBardSongDurations plan)
    {
        if (paeon is not double p || ballad is not double b ||
            !double.IsFinite(p) || !double.IsFinite(b) || p <= 0 || p > 120 || b < 0 || b > 120)
            return false;
        var nextBallad = Math.Max(plan.WanderersMinuet, b);
        const double weaveMargin = 0.5;
        return nextBallad <= XaiverBardSongDurations.MaxSeconds - weaveMargin &&
            p <= nextBallad + XaiverBardSongDurations.MaxSeconds - weaveMargin;
    }

    public static bool IsSongLearned(XaiverBardAction song, uint effectiveLevel) => song switch
    {
        XaiverBardAction.MagesBallad => effectiveLevel >= 30,
        XaiverBardAction.ArmysPaeon => effectiveLevel >= 40,
        XaiverBardAction.WanderersMinuet => effectiveLevel >= 52,
        _ => false,
    };

    public static bool HasSyncedApexWithoutBlast(uint effectiveLevel) => effectiveLevel is >= 80 and < 86;

    private const XaiverBardAction Minuet = XaiverBardAction.WanderersMinuet;
    private const XaiverBardAction Ballad = XaiverBardAction.MagesBallad;
    private const XaiverBardAction Paeon = XaiverBardAction.ArmysPaeon;
    private static readonly XaiverBardAction[][] SongOrders =
    [
        [Minuet, Ballad, Paeon], [Minuet, Paeon, Ballad],
        [Ballad, Minuet, Paeon], [Ballad, Paeon, Minuet],
        [Paeon, Minuet, Ballad], [Paeon, Ballad, Minuet],
    ];

    public static int NormalizeSongOrder(int index) =>
        index >= 0 && index < SongOrders.Length ? index : 0;

    public static XaiverBardAction NextSong(string lastSong, IReadOnlySet<XaiverBardAction> ready, int orderIndex = 0,
        uint effectiveLevel = 100)
    {
        var order = SongOrders[NormalizeSongOrder(orderIndex)];
        var last = Array.IndexOf(order, SongAction(lastSong));
        // No active song: keep the selected order, but allow level-sync fallback.
        for (var offset = 1; offset <= order.Length; offset++)
        {
            var song = order[(last + offset) % order.Length];
            if (IsSongLearned(song, effectiveLevel) && ready.Contains(song)) return song;
        }
        return XaiverBardAction.None;
    }

    private static XaiverBardAction SongAction(string native) => native switch
    {
        "WanderersMinuet" or "WanderersMinuetLastPlayed" => Minuet,
        "MagesBallad" or "MagesBalladLastPlayed" => Ballad,
        "ArmysPaeon" or "ArmysPaeonLastPlayed" => Paeon,
        _ => XaiverBardAction.None,
    };
}
