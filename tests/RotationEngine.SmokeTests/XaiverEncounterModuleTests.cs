using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverEncounterModuleTests
{
    public static void Run()
    {
        foreach (var (duty, duration) in new (uint, int)[] { (56, 35), (57, 62) })
        {
            var module = new XaiverEncounterModule();
            var scope = new XaiverEncounterScope(1, duty, 2, 3);
            var absent = module.Observe(scope, 100, true, false);
            var arrived = module.Observe(scope, 250, true, true);
            var continued = module.Observe(scope, 750, true, true);
            if (absent is not { Stage: XaiverObjectiveStage.Awaiting, RemainingSeconds: null } ||
                arrived?.RemainingSeconds != duration || continued?.RemainingSeconds != duration - .5f ||
                module.Observe(scope, 900, true, false) is not { Stage: XaiverObjectiveStage.Resolved, RemainingSeconds: null } ||
                module.Observe(scope, 950, false, false) is not null ||
                module.Observe(scope, 1000, true, true) is not { Stage: XaiverObjectiveStage.Active, RemainingSeconds: null })
                throw new Exception("Encounter replay must track objective arrival, cleanup and mid-fight entry.");

            module.Reset();
            module.Observe(scope, 2000, true, false);
            module.Observe(scope, 2100, true, true);
            if (module.Observe(scope, 3000, true, true)?.RemainingSeconds is not null)
                throw new Exception("Stale coverage cannot preserve a countdown.");
            module.Reset();
            module.Observe(scope, 4000, true, false);
            module.Observe(scope, 4100, true, true);
            if (module.Observe(scope with { Boss = 4 }, 4200, true, true)?.RemainingSeconds is not null ||
                module.Observe(scope with { Duty = 58 }, 4300, true, true) is not null)
                throw new Exception("Boss or duty change cannot reuse the previous pull's timer.");
        }
    }
}
