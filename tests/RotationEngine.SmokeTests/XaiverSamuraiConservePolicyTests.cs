using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSamuraiConservePolicyTests
{
    internal static void Run()
    {
        // Source-pinned actual ordinary dawntrail dungeon CFC 826, territory 1167,
        // primary actor 0x4190 rank 6 and BNpcName 12723. HP values are synthetic boundaries.
        var dungeon = new XaiverSamuraiConservePolicy.DutyFacts(826, 1167, 1167, 2,
            true, false, false, true, true, false, false, false);
        var boss = new XaiverSamuraiConservePolicy.TargetFacts(100, 0x4190, 12723, 6,
            800, 10000, true, true);
        XaiverSamuraiConservePolicy.Decision Decide(XaiverSamuraiConservePolicy.DutyFacts scope,
            XaiverSamuraiConservePolicy.TargetFacts target, bool combat = true, bool pvp = false,
            bool training = false, bool timeline = false, bool flower = true, bool iki = true) =>
            XaiverSamuraiConservePolicy.Evaluate(scope, target, combat, pvp, training, timeline, flower, iki);
        var skip = new XaiverSamuraiConservePolicy.Decision(true, false);
        var both = new XaiverSamuraiConservePolicy.Decision(true, true);
        if (Decide(dungeon, boss) != skip || Decide(dungeon, boss with { Hp = 801 }) != default ||
            Decide(dungeon, boss with { Hp = 400 }) != both ||
            Decide(dungeon, boss with { Hp = 401 }) != skip ||
            Decide(dungeon, boss with { Hp = 1 }) != both ||
            Decide(dungeon, boss with { Hp = 171798691, MaxHp = uint.MaxValue }) != both ||
            Decide(dungeon, boss with { Hp = 171798692, MaxHp = uint.MaxValue }) != skip)
            throw new Exception("Ordinary verified boss 8% and 4% HP boundaries must be exact and overflow-safe.");

        var trial = dungeon with { Id = 1061, Territory = 1295, ObservedTerritory = 1295, ContentType = 4,
            DungeonRoulette = false, TrialRoulette = true };
        var necron = boss with { Actor = 200, Base = 0x4870, Name = 14093, NativeRank = 2 };
        if (Decide(trial, necron) != skip ||
            Decide(trial with { ContentType = 5, TrialRoulette = false, NormalRaidRoulette = true }, necron) != skip ||
            Decide(trial with { ContentType = 5, TrialRoulette = false, AllianceRoulette = true }, necron) != skip)
            throw new Exception("Rank 2 and 6 in positive ordinary dungeon/trial/raid categories should qualify.");

        // Old EX and savage can have HighEndDuty=false, but lack ordinary roulette classification.
        foreach (var (duty, territory, kind) in new (uint, uint, uint)[]{
            (68, 348, 4), (91, 448, 4), (693, 885, 4), (1062, 1296, 4), (119, 452, 5), (150, 532, 5)})
        {
            var oldHighEnd = dungeon with { Id = duty, Territory = territory, ObservedTerritory = territory,
                ContentType = kind, DungeonRoulette = false };
            if (Decide(oldHighEnd, boss with { Hp = 1 }) != default)
                throw new Exception("Non-roulette old extreme/savage must not be treated as ordinary duty.");
        }
        foreach (var scope in new[]{
            default(XaiverSamuraiConservePolicy.DutyFacts), dungeon with { Id = 0 },
            dungeon with { Territory = 0 }, dungeon with { ObservedTerritory = 777 },
            dungeon with { BoundByDuty = false }, dungeon with { HighEnd = true },
            dungeon with { Pvp = true }, dungeon with { InDutyFinder = false },
            dungeon with { ContentType = 28 }, dungeon with { DungeonRoulette = false },
            dungeon with { ContentType = 4 }, dungeon with { ContentType = 5 } })
            if (Decide(scope, boss with { Hp = 1 }) != default)
                throw new Exception("Unknown/unsupported/mismatching/high-end duty must preserve original behavior.");
        foreach (var target in new[]{
            default(XaiverSamuraiConservePolicy.TargetFacts), boss with { Actor = 0 }, boss with { Name = 0 },
            boss with { Name = 541 }, boss with { Base = 0 }, boss with { NativeRank = null },
            boss with { NativeRank = 0 }, boss with { NativeRank = 1 }, boss with { NativeRank = 3 },
            boss with { NativeRank = 99 }, boss with { Attackable = false }, boss with { Engaged = false },
            boss with { Hp = 0 }, boss with { MaxHp = 0 }, boss with { Hp = 10001 } })
            if (Decide(dungeon, target) != default)
                throw new Exception("Unknown, dummy, unbound, dead, invalid HP or non-positive rank must preserve original behavior.");

        var dying = boss with { Hp = 1 };
        if (Decide(dungeon, dying, combat: false) != default ||
            Decide(dungeon, dying, pvp: true) != default ||
            Decide(dungeon, dying, training: true) != default ||
            Decide(dungeon, dying, timeline: true) != default ||
            Decide(dungeon, dying, flower: false, iki: false) != default ||
            Decide(dungeon, dying, flower: true, iki: false) != skip ||
            Decide(dungeon, dying, flower: false, iki: true) != new XaiverSamuraiConservePolicy.Decision(false, true))
            throw new Exception("Timeline, training, PvP, inactive combat and native skill enable/unlock boundaries must remain authoritative.");

        // Fresh same-duty actors and a recovering same actor never inherit the previous decision.
        if (Decide(dungeon, dying) != both || Decide(dungeon, dying) != both ||
            Decide(dungeon, boss with { Actor = 101, Hp = 9500 }) != default ||
            Decide(dungeon, boss with { Actor = 101, NativeRank = 0, Hp = 1 }) != default ||
            Decide(dungeon, boss with { Hp = 9500 }) != default)
            throw new Exception("Conservation is a current-target decision, not a sticky per-fight or per-duty flag.");

        // The ordinary fixed opener cannot simply omit Higanbana/Ikishoten and continue into its prerequisites.
        var opener = new XaiverSamuraiOpeningSequence();
        if (!opener.Observe(true, false, true, boss.Actor, 0, 100, _ => true) ||
            opener.Observe(both.AllowFixedOpener, false, true, boss.Actor, 0, 200, _ => true) ||
            opener.Active || opener.Select(true, true) != XaiverSamuraiOpeningSequence.Decision.Fallback ||
            opener.Observe(true, false, true, 101, 0, 300, _ => true))
            throw new Exception("A conserving target must abort to the ordinary selector, not idle, skip a step, or replay the fixed opener on another target.");
        if (!XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, true, false, 0, 20, 20, 2.5f) ||
            !XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(false, false, true, 0, 0, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(true, false, true, false, 0, 20, 20, 2.5f))
            throw new Exception("Existing healthy-target one-Sen and pending repeat conditions are unchanged.");
        Console.WriteLine("PASS: ordinary duty SAM positive rank and roulette, exact HP 8/4, old extreme/savage, target/level/skill/timeline isolation, fixed opener fallback.");
    }
}
