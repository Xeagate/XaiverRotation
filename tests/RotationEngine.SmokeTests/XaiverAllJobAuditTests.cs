using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverAllJobAuditTests
{
    internal static void Run()
    {
        var basic = new XaiverRoleLabInput(true, true, false, true, true, true, true);
        var cases = new[] {
            ("ST window", basic),
            ("AoE outside burst", basic with { Area = true, Burst = false }),
            ("empty resources", basic with { ResourceOverride = 0 }),
            ("full resources", basic with { ResourceOverride = 100 }),
            ("only GCD", basic with { CanWeave = false }),
            ("only oGCD", basic with { GcdReady = false }),
            ("both timings locked", basic with { GcdReady = false, CanWeave = false }),
            ("out of combat", basic with { InCombat = false }),
            ("no skills ready", basic with { SampleReadiness = false }),
            ("no hostile target", basic with { HasTarget = false })
        };
        // Mode changes must never feed these dedicated group choices into the
        // single-target fixture, even though both action families are ready.
        var areaOnly = new HashSet<string>(StringComparer.Ordinal)
        {
            "AreaFiller", "AreaProc", "AreaCombo", "AreaDamage", "AreaMeleeStarter", "AreaCharge",
            "AreaChakra", "AreaNinki", "FanDanceII", "HolyCircle", "BeastAreaSpender",
            "Quietus", "FatedCircle", "Flood", "EnergySiphon", "Painflare", "Kyuten", "GrimSwathe", "AutoCrossbow",
        };
        var unique = new HashSet<uint>();
        foreach (var job in XaiverRoleLab.Jobs)
        {
            if (!unique.Add(job.Row) || XaiverPvpCatalog.Find(job.Row)?.Code != job.Code)
                throw new InvalidOperationException($"Job mapping differs between isolated modes: {job.Code}");
            var max = job.Code switch
            {
                "GNB" or "WHM" or "SCH" or "AST" or "SGE" or "BLM" => 3,
                "MNK" => 10, "DRG" => 0, "SMN" => 2, _ => 100
            };
            if (job.Capability != XaiverJobCapability.ManualStart || XaiverRotationEngine.FindPve(job.Row) is null)
                throw new InvalidOperationException($"{job.Code} cannot reach the shared live area preference.");
            foreach (var (name, fixture) in cases)
            {
                var input = name == "full resources" ? fixture with { ResourceOverride = max } : fixture;
                var first = Evaluate(job.Row, input);
                var second = Evaluate(job.Row, input);
                if (first != second || (!input.GcdReady && first.Gcd != "None") ||
                    (!input.CanWeave && first.Ogcd != "None") ||
                    (!input.Area && (areaOnly.Contains(first.Gcd) || areaOnly.Contains(first.Ogcd))) ||
                    ((!input.InCombat || !input.SampleReadiness) && first != ("None","None")) ||
                    (name is ("ST window" or "AoE outside burst") && first == ("None","None")))
                    throw new InvalidOperationException($"{job.Code} {name}: inconsistent PvE decision {first}");
                // A healer can still heal with no hostile target. This check intentionally does not
                // suppress self/party options, which are individually tested in the healer suite.
            }
        }
        if (unique.Count != 21) throw new InvalidOperationException("Every combat job must be covered.");
        Console.WriteLine($"PASS: {unique.Count * cases.Length} PvE fixture cases twice across {unique.Count} jobs, separately from PvP.");
    }

    private static (string Gcd, string Ogcd) Evaluate(uint job, XaiverRoleLabInput input)
    {
        if (XaiverPracticeRouting.Resolve(job, XaiverPracticeRules.Pve) != XaiverPracticeBackend.PveMachinistFixture)
        {
            var value = XaiverPracticeRouting.EvaluatePve(job, XaiverPracticeRules.Pve, input);
            return (value.Gcd, value.OffGcd);
        }
        var ready = input.SampleReadiness;
        var state = new XaiverMachinistState(
            InCombat: input.InCombat, HasTarget: input.HasTarget, TargetCount: input.HasTarget ? input.Area ? 3 : 1 : 0,
            GcdReady: input.GcdReady, Heat: input.ResourceOverride < 0 ? 55 : input.ResourceOverride,
            Battery: input.ResourceOverride < 0 ? 80 : input.ResourceOverride, OverheatActive: false,
            SingleTargetOverheatActionReady: ready, AreaOverheatActionReady: ready, WildfireReady: ready,
            BurstWindowActive: input.Burst, HyperchargeReady: ready, AutomatonQueenReady: ready, ReassembleReady: ready,
            DrillReady: ready, AirAnchorReady: ready, ChainsawReady: ready, ExcavatorReady: false, FullMetalFieldReady: false,
            ComboAvailable: ready, SingleTargetChargeActionReady: ready, AreaChargeActionReady: ready,
            BarrelStabilizerReady: ready, AvailableOgcdSlots: input.CanWeave ? 2 : 0)
            { AreaFillerReady = ready };
        var result = new XaiverMachinistPlanner().Evaluate(state);
        return (result.GcdIntent.ToString(), result.OgcdIntent.ToString());
    }
}
