using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverEncounterModuleTests
{
    public static void Run()
    {
        var runtime = new XaiverEncounterRuntime();
        var world = new XaiverEncounterScope(10, 57, 22, 42);
        runtime.Observe(world, 0, true, false);
        runtime.Observe(world, 130, true, true);
        runtime.Observe(world, 250, true, true);
        // First UI read happens after the spawn: it does not need to witness a transition itself.
        if (runtime.Read(10, 57, 22, 630) is not { Stage: XaiverObjectiveStage.Active, RemainingSeconds: 61.5f } ||
            runtime.Read(10, 57, 22, 801) is not null ||
            runtime.Read(11, 57, 22, 630) is not null ||
            runtime.Read(10, 56, 22, 630) is not null ||
            runtime.Read(10, 57, 23, 630) is not null)
            throw new Exception("First UI read may reuse a fresh, correctly scoped world observation only.");
        runtime.Reset();
        if (runtime.Read(10, 57, 22, 630) is not null)
            throw new Exception("Wipe reset must discard the previous world state.");
        runtime.Observe(world, 670, true, true);
        if (runtime.Read(10, 57, 22, 670) is not { Stage: XaiverObjectiveStage.Active, RemainingSeconds: null })
            throw new Exception("A restart without observing objective appearance may not imply a full timer.");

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
