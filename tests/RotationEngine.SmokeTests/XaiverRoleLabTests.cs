using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverRoleLabTests
{
    public static void Run()
    {
        var jobs = XaiverRoleLab.Jobs;
        if (jobs.Count != 21 || jobs.Select(j => j.Row).Distinct().Count() != 21 ||
            jobs.Count(j => j.Capability == XaiverJobCapability.Offline) != 0 ||
            jobs.Count(j => j.Capability == XaiverJobCapability.ReadOnly) != 0 ||
            !jobs.Where(j => j.Capability == XaiverJobCapability.ManualStart).Select(j => j.Row).ToHashSet().SetEquals(new uint[] { 19, 20, 21, 22, 23, 24, 25, 27, 28, 30, 31, 32, 33, 34, 35, 37, 38, 39, 40, 41, 42 }) ||
            XaiverRoleLab.Find(0).Capability != XaiverJobCapability.Unsupported)
            throw new Exception("Job coverage or capability labels are inconsistent.");
        var basic = new XaiverRoleLabInput(true, true, false, true, true, true, true);
        foreach (var job in jobs.Where(XaiverRoleLab.CanSimulate))
        {
            foreach (var area in new[] { false, true })
            {
                var p = XaiverRoleLab.EvaluateJob(job.Row, basic with { Area = area });
                if (p.Gcd == "None" && p.OffGcd == "None")
                    throw new Exception("Default lab fixture yielded no suggestion for " + job.Code);
                var noWeave = XaiverRoleLab.EvaluateJob(job.Row, basic with { Area = area, CanWeave = false });
                var weaveOnly = XaiverRoleLab.EvaluateJob(job.Row, basic with { Area = area, GcdReady = false });
                if (noWeave.OffGcd != "None" || weaveOnly.Gcd != "None")
                    throw new Exception("Ability and weaponskill lanes must independently respect their readiness for " + job.Code);
            }
            foreach (var off in new[] { basic with { InCombat = false }, basic with { SampleReadiness = false },
                         basic with { GcdReady = false, CanWeave = false } })
            {
                var p = XaiverRoleLab.EvaluateJob(job.Row, off);
                if (p.Gcd != "None" || p.OffGcd != "None")
                    throw new Exception("Lab readiness gate failed for " + job.Code);
            }
        }
        if (jobs.Count(XaiverRoleLab.CanSimulate) != 20)
            throw new Exception("All role fixtures except the dedicated MCH fixture must be reachable.");
        foreach (var job in jobs)
        {
            var pve = XaiverPracticeRouting.Resolve(job.Row, XaiverPracticeRules.Pve);
            var pvp = XaiverPracticeRouting.Resolve(job.Row, XaiverPracticeRules.Pvp);
            if (pve != (job.Row == 31 ? XaiverPracticeBackend.PveMachinistFixture : XaiverPracticeBackend.PveRoleFixture) ||
                pvp != XaiverPracticeBackend.PvpScenarios ||
                XaiverPracticeRouting.CreatePvp(job.Row, XaiverPracticeRules.Pvp, XaiverPvpExercise.Burst).Finished)
                throw new Exception("Both practice rulesets must resolve separately for " + job.Code);
        }
        if (XaiverPracticeRouting.Resolve(36, XaiverPracticeRules.Pve) is not null ||
            XaiverPracticeRouting.Resolve(36, XaiverPracticeRules.Pvp) is not null ||
            XaiverPracticeRouting.Resolve(31, (XaiverPracticeRules)999) is not null)
            throw new Exception("Unknown modes and limited jobs must fail closed.");
        var rejected = 0;
        try { _ = XaiverPracticeRouting.EvaluatePve(23, XaiverPracticeRules.Pvp, basic); }
        catch (ArgumentOutOfRangeException) { rejected++; }
        try { _ = XaiverPracticeRouting.CreatePvp(23, XaiverPracticeRules.Pve, XaiverPvpExercise.Burst); }
        catch (ArgumentOutOfRangeException) { rejected++; }
        if (rejected != 2) throw new Exception("Cross-mode route must not fall back.");
        var bard = XaiverPracticeRouting.EvaluatePve(23, XaiverPracticeRules.Pve, basic);
        var bardAoe = XaiverPracticeRouting.EvaluatePve(23, XaiverPracticeRules.Pve,
            basic with { Area = true, Burst = false, ResourceOverride = 45 });
        var dancer = XaiverPracticeRouting.EvaluatePve(38, XaiverPracticeRules.Pve, basic);
        var dancerAoe = XaiverPracticeRouting.EvaluatePve(38, XaiverPracticeRules.Pve,
            basic with { Area = true, Burst = false, ResourceOverride = 40 });
        if (bard.Gcd != "ApexArrow" || bard.OffGcd != "EmpyrealArrow" || bardAoe.Gcd != "AreaFiller" ||
            dancer.Gcd != "TechnicalStep" || dancer.OffGcd != "None" || dancerAoe.Gcd != "AreaCombo")
            throw new Exception("PvE ranged readiness, AoE, and dance-window regression.");
        var war = XaiverRoleLab.EvaluateJob(21, basic with { ResourceOverride = 50, Burst = false });
        var low = XaiverRoleLab.EvaluateJob(21, basic with { ResourceOverride = 49, Burst = false });
        if (war.Gcd != "BeastSingleSpender" || low.Gcd != "SingleCombo")
            throw new Exception("Warrior gauge boundary changed.");
        var rdm = XaiverRoleLab.EvaluateJob(35, basic with { ResourceOverride = 50 });
        var rdmLow = XaiverRoleLab.EvaluateJob(35, basic with { ResourceOverride = 49 });
        if (rdm.Gcd != "MeleeStarter" || rdmLow.Gcd != "SingleFiller")
            throw new Exception("Red Mage mana boundary changed.");
    }
}
