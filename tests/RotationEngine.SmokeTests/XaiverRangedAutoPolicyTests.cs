using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverRangedAutoPolicyTests
{
    internal static void Run()
    {
        // Level 62-69 and a positively observed missing/unlearned Technical Step must
        // not hold an otherwise native-ready Devilment. Unknown quest state does not
        // invent an unlock failure, and regular aligned 70+ stays unchanged.
        if (!XaiverRangedAutoPolicy.DancerTechnicalUnavailable(69, true, true, true, true) ||
            !XaiverRangedAutoPolicy.DancerTechnicalUnavailable(70, false, true, true, true) ||
            !XaiverRangedAutoPolicy.DancerTechnicalUnavailable(70, true, false, false, null) ||
            !XaiverRangedAutoPolicy.DancerTechnicalUnavailable(70, true, true, false, true) ||
            !XaiverRangedAutoPolicy.DancerTechnicalUnavailable(70, true, true, true, false) ||
            XaiverRangedAutoPolicy.DancerTechnicalUnavailable(70, true, true, true, true) ||
            XaiverRangedAutoPolicy.DancerTechnicalUnavailable(100, true, true, true, null))
            throw new Exception("Dancer standalone Devilment must depend on verified Technical eligibility, not a transient cooldown or unknown quest state.");
        if (!XaiverRangedAutoPolicy.IsDancerImprovisationChannel(1827, 100, 100, 1) ||
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(2695, 100, 100, 1) ||
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(2697, 100, 100, 1) ||
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(1827, 200, 100, 1) ||
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(1827, 100, 100, 0) ||
            XaiverRangedAutoPolicy.IsDancerImprovisationChannel(1827, 100, 100, float.NaN))
            throw new Exception("Dancer channel blocking must identify only own current Improvisation, not its regen/shield.");
        if (!XaiverRangedAutoPolicy.MayFinishDance("Double Standard Finish", 2) ||
            !XaiverRangedAutoPolicy.MayFinishDance("Quadruple Technical Finish", 4) ||
            XaiverRangedAutoPolicy.MayFinishDance("Standard Finish", 1) ||
            XaiverRangedAutoPolicy.MayFinishDance("Technical Finish", 2) ||
            XaiverRangedAutoPolicy.MayFinishDance("Unknown", 4))
            throw new Exception("Dance finish could bypass completion or known action checks.");
        if (!XaiverRangedAutoPolicy.IsDancerStepRow(15999, "Emboite") ||
            XaiverRangedAutoPolicy.IsDancerStepRow(17075, "Emboite") ||
            XaiverRangedAutoPolicy.IsDancerStepRow(15999, "Jete") ||
            !XaiverRangedAutoPolicy.IsDancerFinishRow("Technical Step", 16196, "Quadruple Technical Finish") ||
            !XaiverRangedAutoPolicy.IsDancerFinishRow("Technical Step", 33218, "Quadruple Technical Finish") ||
            XaiverRangedAutoPolicy.IsDancerFinishRow("Standard Step", 33218, "Quadruple Technical Finish") ||
            XaiverRangedAutoPolicy.IsDancerFinishRow("Technical Step", 17466, "Quadruple Technical Finish"))
            throw new Exception("Dancer must reject same-name NPC and cross-family finish rows.");
        if (!XaiverRangedAutoPolicy.TargetInDanceFinishRange(-1) ||
            !XaiverRangedAutoPolicy.TargetInDanceFinishRange(15) ||
            XaiverRangedAutoPolicy.TargetInDanceFinishRange(15.01f) ||
            XaiverRangedAutoPolicy.TargetInDanceFinishRange(float.NaN) ||
            XaiverRangedAutoPolicy.TargetInDanceFinishRange(float.NegativeInfinity))
            throw new Exception("Dance finish needs a valid hitbox distance; being inside the hitbox still counts.");
        if (!XaiverRangedAutoPolicy.IsBardFullPaeonCycle("ArmysPaeon", 26, 4) ||
            XaiverRangedAutoPolicy.IsBardFullPaeonCycle("ArmysPaeon", 0, 4) ||
            XaiverRangedAutoPolicy.IsBardFullPaeonCycle("ArmysPaeon", 26, 3) ||
            XaiverRangedAutoPolicy.IsBardFullPaeonCycle("MagesBallad", 26, 4))
            throw new Exception("Only observed full Army's Paeon stacks require the Bard short weave override.");
        if (!XaiverRangedAutoPolicy.IsDancerShortDanceCycle(15998) ||
            !XaiverRangedAutoPolicy.IsDancerShortDanceCycle(15999) ||
            !XaiverRangedAutoPolicy.IsDancerShortDanceCycle(16192) ||
            !XaiverRangedAutoPolicy.IsDancerShortDanceCycle(16196) ||
            !XaiverRangedAutoPolicy.IsDancerShortDanceCycle(33218) ||
            XaiverRangedAutoPolicy.IsDancerShortDanceCycle(15989) ||
            XaiverRangedAutoPolicy.IsDancerShortDanceCycle(0))
            throw new Exception("Dancer short-cycle tracking must follow only verified accepted dance rows.");
        var dancerOneSlot = XaiverRangedAutoPolicy.IsDancerShortDanceCycle(16196);
        var paeonOneSlot = XaiverRangedAutoPolicy.IsBardFullPaeonCycle("ArmysPaeon", 26, 4);
        if (XaiverWeaveBudget.IsShortCycle(2.10f) ||
            !XaiverWeaveBudget.CanWeave(0, 1.10f, dancerOneSlot) ||
            XaiverWeaveBudget.CanWeave(1, 1.10f, dancerOneSlot) ||
            XaiverWeaveBudget.CanWeave(1, 1.10f, paeonOneSlot) ||
            !XaiverWeaveBudget.CanWeave(1, 1.10f, false))
            throw new Exception("Observed short cycles must close the second slot without removing the first or normal cycles.");
        var all = new HashSet<XaiverBardAction> { XaiverBardAction.WanderersMinuet, XaiverBardAction.MagesBallad, XaiverBardAction.ArmysPaeon };
        if (XaiverRangedAutoPolicy.NextSong("WanderersMinuetLastPlayed", all) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.NextSong("MagesBallad", all) != XaiverBardAction.ArmysPaeon ||
            XaiverRangedAutoPolicy.NextSong("ArmysPaeonLastPlayed", all) != XaiverBardAction.WanderersMinuet ||
            XaiverRangedAutoPolicy.NextSong("WanderersMinuetLastPlayed", new HashSet<XaiverBardAction>()) != XaiverBardAction.None)
            throw new Exception("Song order or unavailable-song handling regressed.");
        if (XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 2, all) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.SongTransition("MagesBallad", "MagesBalladLastPlayed", 2, all) != XaiverBardAction.ArmysPaeon ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 11, all) != XaiverBardAction.WanderersMinuet ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 11.01, all) != XaiverBardAction.None)
            throw new Exception("Bard did not observe song-specific early transition timing.");
        if (XaiverRangedAutoPolicy.NextSong("None", all, orderIndex: 5) != XaiverBardAction.ArmysPaeon ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 11, all,
                allowDefaultCatchup: true, orderIndex: 5) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 13, all,
                allowDefaultCatchup: true, orderIndex: 5) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.NextSong("MagesBalladLastPlayed", all, orderIndex: 5) != XaiverBardAction.WanderersMinuet ||
            XaiverRangedAutoPolicy.NextSong("None", all, orderIndex: 999) != XaiverBardAction.WanderersMinuet)
            throw new Exception("Bard custom song order must govern pull and transitions without default-only catch-up.");

        var custom = new XaiverBardSongDurations(40, 35, 45);
        if (XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 5, all, custom) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 5.01, all, custom) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("MagesBallad", "MagesBalladLastPlayed", 10, all, custom) != XaiverBardAction.ArmysPaeon ||
            XaiverRangedAutoPolicy.SongTransition("MagesBallad", "MagesBalladLastPlayed", 10.01, all, custom) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 1, all, custom) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 0, all, custom) != XaiverBardAction.WanderersMinuet)
            throw new Exception("Independent song durations must use elapsed time through the real transition entry point.");
        if (new XaiverBardSongDurations(0, 37, 99).Normalize() != new XaiverBardSongDurations(43, 37, 34) ||
            XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 46, all, custom) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 5,
                new HashSet<XaiverBardAction> { XaiverBardAction.ArmysPaeon }, custom) != XaiverBardAction.None)
            throw new Exception("Invalid durations, timers and unavailable next songs must not trigger an early switch.");
        var defaultPlan = XaiverBardSongDurations.Default;
        var oldDefault = new XaiverBardSongDurations(42, 42, 33);
        if (defaultPlan.CycleSeconds != 120 || oldDefault.MigrateDefaults(2) != defaultPlan ||
            oldDefault.MigrateDefaults(3) != oldDefault || custom.MigrateDefaults(2) != custom)
            throw new Exception("The 120s default must migrate old defaults once without replacing custom settings.");

        var clock = 0;
        // Model eight 120s cycles with a one-second late weave at each intermediate song.
        for (var cycle = 0; cycle < 8; cycle++)
        {
            var phaseDeadline = clock + 120;
            var readySongs = new HashSet<XaiverBardAction>(all);
            readySongs.Remove(XaiverBardAction.WanderersMinuet);
            clock += defaultPlan.WanderersMinuet + 1 + defaultPlan.MagesBallad + 1;
            var paeonStart = clock;
            while (clock <= phaseDeadline)
            {
                if (clock == phaseDeadline) readySongs.Add(XaiverBardAction.WanderersMinuet);
                var swap = XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed",
                    45 - (clock - paeonStart), readySongs, defaultPlan, allowDefaultCatchup: true,
                    paeonRecastRemaining: 120 - (clock - paeonStart), balladRecastRemaining: 120 - (clock - (paeonStart - 44)));
                if (swap == XaiverBardAction.WanderersMinuet) break;
                clock++;
            }
            if (clock != phaseDeadline || clock != (cycle + 1) * 120)
                throw new Exception("Default Bard loop drifted after two delayed intermediate weaves.");
        }
        if (XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 19.01,
                all, defaultPlan, allowDefaultCatchup: true) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 13,
                all, custom, allowDefaultCatchup: true) != XaiverBardAction.None)
            throw new Exception("Default phase recovery must be bounded and must not shorten custom songs.");
        var lowLevelSongs = new HashSet<XaiverBardAction> { XaiverBardAction.ArmysPaeon, XaiverBardAction.MagesBallad };
        if (XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 1, lowLevelSongs,
                effectiveLevel: 40) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 1.51, lowLevelSongs,
                effectiveLevel: 40) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 1, lowLevelSongs,
                effectiveLevel: 52) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 1, all,
                effectiveLevel: 40) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.NextSong("None", all, effectiveLevel: 29) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.NextSong("None", all, effectiveLevel: 30) != XaiverBardAction.MagesBallad ||
            !XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(80) ||
            !XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(85) ||
            XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(79) ||
            XaiverRangedAutoPolicy.HasSyncedApexWithoutBlast(86))
            throw new Exception("BRD sync: skip unavailable song only in final window; unlock songs and Apex at real levels.");

        var synced = new HashSet<XaiverBardAction> { XaiverBardAction.MagesBallad };
        if (XaiverRangedAutoPolicy.SongTransition("None", "MagesBalladLastPlayed", 0, synced) != XaiverBardAction.MagesBallad ||
            XaiverRangedAutoPolicy.SongTransition("MagesBallad", "MagesBalladLastPlayed", 1, synced) != XaiverBardAction.None)
            throw new Exception("A level-synced Bard must restart a ready sole song, never clip it into itself.");
        if (!XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("MagesBallad", 20, 100, false) ||
            XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("MagesBallad", 20, 85, false) ||
            XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("MagesBallad", 20, 100, true) ||
            XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("MagesBallad", 22.1, 100, false) ||
            XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("MagesBallad", 17.9, 100, false) ||
            XaiverRangedAutoPolicy.IsBardMidcycleApexWindow("ArmysPaeon", 20, 100, false))
            throw new Exception("Mid-cycle Apex needs the actual Ballad window, Blast access and no imminent party burst.");
        if (XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 17,
                all, defaultPlan, allowDefaultCatchup: true, paeonRecastRemaining: 92, balladRecastRemaining: 49) != XaiverBardAction.None)
            throw new InvalidOperationException("Default Paeon must not cut when the next songs cannot cover its cooldown.");
        if (XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 13,
                all, defaultPlan, allowDefaultCatchup: true, paeonRecastRemaining: 88, balladRecastRemaining: 44) != XaiverBardAction.WanderersMinuet ||
            XaiverRangedAutoPolicy.SongTransition("ArmysPaeon", "ArmysPaeonLastPlayed", 13,
                all, defaultPlan, allowDefaultCatchup: true) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.CanCoverNextPaeon(double.NaN, 44, defaultPlan) ||
            XaiverRangedAutoPolicy.CanCoverNextPaeon(88, 46, defaultPlan) ||
            XaiverRangedAutoPolicy.CanCoverNextPaeon(88, 44.51, defaultPlan) ||
            !XaiverRangedAutoPolicy.CanCoverNextPaeon(89, 44.5, defaultPlan) ||
            XaiverRangedAutoPolicy.CanCoverNextPaeon(88, 43, defaultPlan) ||
            XaiverRangedAutoPolicy.CanCoverNextPaeon(88, null, defaultPlan))
            throw new Exception("Early recovery needs verified cooldowns, sufficient coverage and a conservative weave margin.");
        TestLatePaeonContinuity(all);
        var fallback = new HashSet<XaiverBardAction> { XaiverBardAction.ArmysPaeon };
        if (XaiverRangedAutoPolicy.SongTransition("WanderersMinuet", "WanderersMinuetLastPlayed", 1, fallback) != XaiverBardAction.None ||
            XaiverRangedAutoPolicy.SongTransition("None", "WanderersMinuetLastPlayed", 0, fallback) != XaiverBardAction.ArmysPaeon)
            throw new Exception("Bard opportunistically changed a live song or lost the expired-song fallback.");
    }

    private static void TestLatePaeonContinuity(HashSet<XaiverBardAction> all)
    {
        var plan = XaiverBardSongDurations.Default;
        foreach (var level in new uint[] {52, 70, 100})
        foreach (int start in new[] {86, 88, 90, 94, 100})
        foreach (int balladStart in new[] {43, 45})
        {
            var last = new Dictionary<XaiverBardAction, int> {
                [XaiverBardAction.WanderersMinuet] = 0,
                [XaiverBardAction.MagesBallad] = balladStart,
                [XaiverBardAction.ArmysPaeon] = start
            };
            var active = XaiverBardAction.ArmysPaeon;
            int activeAt = start, silent = 0;
            for (int t = start; t < start + 240; t++)
            {
                var remaining = Math.Max(0, 45 - (t - activeAt));
                var ready = all.Where(a => t - last[a] >= 120).ToHashSet();
                var next = XaiverRangedAutoPolicy.SongTransition(remaining > 0 ? active.ToString() : "None",
                    active.ToString() + "LastPlayed", remaining, ready, plan, true, 0, level,
                    Math.Max(0, 120 - (t - last[XaiverBardAction.ArmysPaeon])),
                    Math.Max(0, 120 - (t - last[XaiverBardAction.MagesBallad])));
                if (next != XaiverBardAction.None) { active = next; activeAt = t; last[next] = t; }
                else if (remaining == 0) silent++;
            }
            if (silent != 0) throw new Exception($"Late Paeon coverage: level={level}, start={start}, ballad={balladStart}, silent={silent}");
        }
    }
}
