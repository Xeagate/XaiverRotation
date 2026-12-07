using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSixMeleePositionalReplayTests
{
    public static void Run()
    {
        (uint Job, string Flank, string Rear, string Neutral)[] cases =
        [
            (20, "Pouncing Coeurl", "Demolish", "Phantom Rush"),
            (22, "Fang and Claw", "Wheeling Thrust", "Drakesbane"),
            (30, "Armor Crush", "Aeolian Edge", "Kunai's Bane"),
            (34, "Kasha", "Gekko", "Midare Setsugekka"),
            (39, "Executioner's Gibbet", "Executioner's Gallows", "Guillotine"),
            (41, "Hunter's Coil", "Swiftskin's Coil", "Uncoiled Fury"),
        ];

        foreach (var (job, flank, rear, neutral) in cases)
        {
            var hints = new XaiverPositionalHint();
            foreach (var (move, need, goal, wrongSide, rightSide) in new[]
            {
                (flank, XaiverPositionalNeed.Flank, "Flank", XaiverEnemyArc.Rear, XaiverEnemyArc.Flank),
                (rear, XaiverPositionalNeed.Rear, "Rear", XaiverEnemyArc.Flank, XaiverEnemyArc.Rear),
            })
            {
                const ulong enemy = 124;
                const ulong other = 125;
                hints.Observe(job, enemy, move, 1000);
                var live = hints.Read(job, enemy, 1100);
                if (live is not { } action || action.Required != need ||
                    !XaiverBossModPositionalPolicy.MayRequest(true, wrongSide, action.Required) ||
                    XaiverBossModPositionalPolicy.Goal(true, true, false, false, true, action.Required) != goal ||
                    XaiverBossModPositionalPolicy.MayRequest(true, rightSide, need) ||
                    XaiverBossModPositionalPolicy.MayRequest(true, XaiverEnemyArc.Any, need) ||
                    XaiverBossModPositionalPolicy.Goal(true, true, true, false, true, need) is not null ||
                    XaiverBossModPositionalPolicy.Goal(true, true, false, true, true, need) is not null ||
                    XaiverBossModPositionalPolicy.Goal(true, false, false, false, true, need) is not null ||
                    hints.Read(job, other, 1100) is not null ||
                    hints.Read(job, enemy, 5501) is not null)
                    throw new Exception($"Invalid live/target/arc/suppression state: {job}, {move}");

                hints.Observe(job, enemy, neutral, 1100);
                hints.Forecast(job, enemy, move, 1150, 1090);
                if (!hints.HasVerifiedDecision(job, enemy, 1150) || hints.Read(job, enemy, 1150) is not null)
                    throw new Exception($"A verified neutral action must supersede old positional: {job}, {neutral}");
                hints.Clear(); // Encounter/target reset invalidates both observation and movement.
                if (hints.HasVerifiedDecision(job, enemy, 1150))
                    throw new Exception($"Reset must drop a verified decision: {job}");
            }
        }
        Console.WriteLine("PASS: six melee jobs, 12 exact side/rear routes, target, timing and preview suppression.");
    }
}
