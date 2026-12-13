using System;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverLimitedJobsTests
{
    public static void Run()
    {
        if (XaiverLimitedJobs.All.Count != 2 ||
            XaiverLimitedJobs.Find(36) is not { Code: "BLU", MaxLevel: 80, AllowsRoleActions: true,
                RequiresActiveSpells: true, RequiresFamiliarState: false } ||
            XaiverLimitedJobs.Find(43) is not { Code: "BST", MaxLevel: 50, AllowsRoleActions: false,
                RequiresActiveSpells: false, RequiresFamiliarState: true } ||
            XaiverLimitedJobs.Find(0) is not null || XaiverLimitedJobs.Find(42) is not null)
            throw new InvalidOperationException("Limited-job authoring metadata changed.");

        foreach (var job in XaiverLimitedJobs.All)
            if (XaiverRotationEngine.FindPve(job.Row) is not null ||
                XaiverRotationEngine.ResolvePractice(job.Row, XaiverPracticeRules.Pve) is not null ||
                XaiverRotationEngine.ResolvePractice(job.Row, XaiverPracticeRules.Pvp) is not null)
                throw new InvalidOperationException($"{job.Code} cannot enter the standard-job execution/practice registry.");
    }
}
