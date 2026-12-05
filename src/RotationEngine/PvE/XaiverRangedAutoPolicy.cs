namespace XaiverRotation.Engine;

public static class XaiverRangedAutoPolicy
{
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
        IReadOnlySet<XaiverBardAction> ready, XaiverBardSongDurations? planned = null, bool allowDefaultCatchup = false)
    {
        if (!double.IsFinite(remaining) || remaining is < 0 or > XaiverBardSongDurations.MaxSeconds)
            return XaiverBardAction.None;
        if (remaining == 0) return NextSong(lastSong, ready);
        var duration = (planned ?? XaiverBardSongDurations.Default).Normalize();
        var elapsed = XaiverBardSongDurations.MaxSeconds - remaining;
        // The native 120s Minuet recast is the anchor. Allow Paeon to absorb up to
        // four seconds of late weaves on the first two songs, but only in the default
        // plan and only once Minuet actually enters the ready set below.
        var paeonCutoff = allowDefaultCatchup && duration == XaiverBardSongDurations.Default
            ? duration.ArmysPaeon - 4 : duration.ArmysPaeon;
        var next = currentSong switch
        {
            "WanderersMinuet" when elapsed >= duration.WanderersMinuet => XaiverBardAction.MagesBallad,
            "MagesBallad" when elapsed >= duration.MagesBallad => XaiverBardAction.ArmysPaeon,
            "ArmysPaeon" when elapsed >= paeonCutoff => XaiverBardAction.WanderersMinuet,
            _ => XaiverBardAction.None,
        };
        return next != XaiverBardAction.None && ready.Contains(next) ? next : XaiverBardAction.None;
    }

    public static XaiverBardAction NextSong(string lastSong, IReadOnlySet<XaiverBardAction> ready)
    {
        var order = lastSong switch
        {
            // Called when no song is active. A level-synced or user-configured one-song
            // kit can restart its only song once its native cooldown finishes.
            "WanderersMinuet" or "WanderersMinuetLastPlayed" => new[] { XaiverBardAction.MagesBallad, XaiverBardAction.ArmysPaeon, XaiverBardAction.WanderersMinuet },
            "MagesBallad" or "MagesBalladLastPlayed" => new[] { XaiverBardAction.ArmysPaeon, XaiverBardAction.WanderersMinuet, XaiverBardAction.MagesBallad },
            "ArmysPaeon" or "ArmysPaeonLastPlayed" => new[] { XaiverBardAction.WanderersMinuet, XaiverBardAction.MagesBallad, XaiverBardAction.ArmysPaeon },
            _ => new[] { XaiverBardAction.WanderersMinuet, XaiverBardAction.MagesBallad, XaiverBardAction.ArmysPaeon },
        };
        return order.FirstOrDefault(ready.Contains);
    }
}
