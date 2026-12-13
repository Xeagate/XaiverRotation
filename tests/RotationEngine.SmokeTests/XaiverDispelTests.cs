using XaiverRotation.Engine;

internal static class XaiverDispelTests
{
    internal static void Run()
    {
        static void Check(bool ok, string issue)
        {
            if (!ok) throw new Exception(issue);
        }
        var opted = new HashSet<uint> { 24, 31, 23 };
        foreach (var job in XaiverRoleLab.Jobs)
        {
            var id = job.Row;
            var healer = id is 24 or 28 or 33 or 40;
            Check(!XaiverDispelPolicy.Enabled(id, null) && XaiverDispelPolicy.Enabled(id, opted) == (id == 24),
                "Never inherit consent from another healer or apply healer settings to bard.");
            Check(XaiverDispelPolicy.ActionFor(id, 100, false, true, false) == 0 &&
                XaiverDispelPolicy.ActionFor(id, 100, true, false, false) == 0 &&
                XaiverDispelPolicy.ActionFor(id, 100, true, true, true) == 0,
                "Opt-in, PvE and combat are mandatory.");
            var expected = healer ? 7568u : id == 23 ? 3561u : 0u;
            uint level = id == 23 ? 35u : 10u;
            Check(XaiverDispelPolicy.ActionFor(id, level - 1, true, true, false) == 0 &&
                XaiverDispelPolicy.ActionFor(id, level, true, true, false) == expected &&
                XaiverDispelPolicy.ActionFor(id, 100, true, true, false) == expected, "Level/job gate: " + job.Code);
        }
        Check(XaiverPveActionIdentity.Resolve(7568, uint.MaxValue, 117, false, true) == "Esuna" &&
            XaiverPveActionIdentity.Resolve(7568, uint.MaxValue, 120, false, true) == null &&
            XaiverPveActionIdentity.Resolve(7568, uint.MaxValue, 117, true, true) == null &&
            XaiverPveActionIdentity.Resolve(7568, uint.MaxValue, 117, false, false) == null &&
            XaiverPveActionIdentity.Resolve(126, uint.MaxValue, 0, false, false) == null,
            "Don't use a similarly named or incompatible row.");
        Check(XaiverDispelPolicy.Eligible(42, 1, 1, 30, true, false) &&
            !XaiverDispelPolicy.Eligible(0, 1, 1, 0, true, false) &&
            !XaiverDispelPolicy.Eligible(0xE0000000, 1, 1, 1, true, false) &&
            !XaiverDispelPolicy.Eligible(42, 0, 1, 0, true, false) &&
            !XaiverDispelPolicy.Eligible(42, 1, 0, 0, true, false) &&
            !XaiverDispelPolicy.Eligible(42, 1, 1, float.NaN, true, false) &&
            !XaiverDispelPolicy.Eligible(42, 1, 1, 30.01f, true, false) &&
            !XaiverDispelPolicy.Eligible(42, 1, 1, 10, false, false) &&
            !XaiverDispelPolicy.Eligible(42, 1, 1, 10, true, true), "Invalid recipient.");
        Check(XaiverDispelPolicy.Removable(true, 1.26f) &&
            !XaiverDispelPolicy.Removable(false, 60) &&
            !XaiverDispelPolicy.Removable(true, 1.25f) &&
            !XaiverDispelPolicy.Removable(true, float.NaN) &&
            !XaiverDispelPolicy.Removable(true, float.PositiveInfinity), "No evidence of a live removable debuff.");

        foreach (uint job in new uint[] { 24, 28, 33, 40, 23 })
        {
            var policy = new XaiverDispelPolicy();
            var self = new XaiverDispelCandidate(job, 80, 698, 80, 7, 500, 5, 0, false, 5000);
            var ally = self with { Target = 36, Distance = 21, Priority = XaiverDispelPolicy.Priority(215503, 5) };
            Check(!XaiverDispelPolicy.Priority(215503, 3) && XaiverDispelPolicy.Priority(123, 21) &&
                XaiverDispelPolicy.Prefer(ally, self) && !XaiverDispelPolicy.Prefer(self, ally) &&
                XaiverDispelPolicy.Prefer(self, ally with { Priority = false }), "Priority then nearest.");
            Check(policy.Confirm(ally, ally with { SampledAt = 5050, Remaining = 4.95f }), "Live observation rejected.");
            foreach (var invalid in new XaiverDispelCandidate[] {
                default, ally with { Job = 31 }, ally with { Actor = 81 }, ally with { Territory = 0 },
                ally with { Target = 42 }, ally with { Status = 10 }, ally with { Source = 501 },
                ally with { Remaining = 0 }, ally with { Remaining = 15 }, ally with { SampledAt = 4999 },
                ally with { SampledAt = 5151 } })
                Check(!policy.Confirm(ally, invalid), "Stale or replaced candidate passed: " + invalid);
            Check(policy.Confirm(ally, ally), "Preview / rejection must not spend permission.");
            policy.Accepted(ally, 5010);
            Check(!policy.Confirm(ally, ally) && !policy.Allows(self with { SampledAt = 5100 }) &&
                !policy.Allows(ally with { SampledAt = 7500, Remaining = 2.5f }) &&
                !policy.Allows(ally with { SampledAt = 7500 }) &&
                policy.Allows(self with { SampledAt = 7500 }) &&
                policy.Allows(ally with { SampledAt = 7500, Remaining = 12 }), "Duplicate, recovery or refresh handling.");
            var first = ally with { Status = 17, Remaining = 12, SampledAt = 8000 };
            var second = first with { Status = 910, Remaining = 5, SampledAt = 10500 };
            policy.Accepted(first, 8000);
            Check(policy.Confirm(second, second), "A second removable effect must remain addressable.");
            policy.Accepted(second, 10500);
            Check(!policy.Allows(first with { SampledAt = 13000, Remaining = 7 }),
                "A second accepted effect must not reopen a stale first one.");
            policy.Reset();
            Check(policy.Confirm(ally, ally), "Session reset retained the old hold.");
        }
        Console.WriteLine("Party dispel: 21 job/consent boundaries and five live-candidate policies passed.");
    }
}
