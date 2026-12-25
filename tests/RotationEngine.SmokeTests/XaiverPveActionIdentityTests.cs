using XaiverRotation.Engine;

internal static class XaiverPveActionIdentityTests
{
    internal static void Run()
    {
        (uint Job, uint Action, uint Owner, uint Category)[] starters =
        [
            (19, 9, 1, 38),
            (20, 53, 2, 41),
            (21, 31, 3, 44),
            (22, 75, 4, 47),
            (23, 97, 5, 50),
            (24, 119, 6, 53),
            (25, 141, 7, 55),
            (27, 163, 26, 69),
            (28, 17869, 28, 29),
            (30, 2240, 29, 93),
            (31, 2866, 31, 96),
            (32, 3617, 32, 98),
            (33, 3596, 33, 99),
            (34, 7477, 34, 111),
            (35, 7503, 35, 112),
            (37, 16137, 37, 149),
            (38, 15989, 38, 150),
            (39, 24373, 39, 180),
            (40, 24283, 40, 181),
            (41, 34606, 41, 196),
            (42, 34650, 42, 197),
        ];
        foreach (var entry in starters)
        {
            var rules = XaiverRotationEngine.FindPve(entry.Job)
                ?? throw new Exception($"Missing job {entry.Job}");
            var key = XaiverPveActionIdentity.Resolve(entry.Action, entry.Owner, entry.Category, false, false);
            if (key != rules.StarterAction ||
                XaiverPveActionIdentity.Resolve(entry.Action, entry.Owner, entry.Category, true, false) is not null ||
                XaiverPveActionIdentity.Resolve(entry.Action, entry.Owner, 0, false, false) is not null ||
                XaiverPveActionIdentity.Resolve(entry.Action, 255, entry.Category, false, false) is not null ||
                XaiverPveActionIdentity.Resolve(entry.Action, entry.Owner, entry.Category, false, true) is not null)
                throw new Exception($"Invalid local PvE starter binding for {rules.Code} (#{entry.Action}).");
        }
        if (XaiverPveActionIdentity.Resolve(7562, uint.MaxValue, 120, false, true) != "Lucid Dreaming" ||
            XaiverPveActionIdentity.Resolve(36981, 0, 96, false, false) != "Excavator" ||
            XaiverPveActionIdentity.Resolve(uint.MaxValue, 0, 0, false, false) is not null)
            throw new Exception("Invalid PvE role, transformation or unknown row binding.");
        // These are the exact local identity conditions in the real tank defense
        // and independent emergency adapters; a valid category alone is not enough.
        foreach (var job in new uint[] {19, 21, 32, 37})
        {
            foreach (var action in new uint[] {70, 100}.SelectMany(level =>
                XaiverTankDefensePolicy.Actions(job, level, XaiverTankDefenseKind.SelfBuster)
                .Concat(XaiverTankDefensePolicy.Actions(job, level, XaiverTankDefenseKind.Trash))
                .Concat(XaiverTankDefensePolicy.Actions(job, level, XaiverTankDefenseKind.Raidwide))))
            {
                var category = XaiverTankDefensePolicy.ExpectedActionCategory(job, action.Row);
                var owner = action.Row == 17 ? 1u : action.Row is 40 or 44 ? 3u : action.Row == 7531 ? uint.MaxValue : job;
                bool role = action.Row == 7531;
                VerifyDefenseIdentity(action.Row, owner, category, role, action.Name);
            }
            var emergency = XaiverEmergencyInvulnerabilityPolicy.For(job)!.Value;
            VerifyDefenseIdentity(emergency.Row, emergency.Row == 43 ? 3u : job, emergency.JobCategory, false, emergency.Name);
        }
        VerifyDefenseIdentity(7535, uint.MaxValue, 113, true, "Reprisal");
        Console.WriteLine("21 PvE starters validated by row identity, independently of display language.");
    }

    private static void VerifyDefenseIdentity(uint row, uint owner, uint category, bool role, string expected)
    {
        if (XaiverPveActionIdentity.Key(row) != expected ||
            XaiverPveActionIdentity.Resolve(row, owner, category, false, role) != expected ||
            XaiverPveActionIdentity.Resolve(row, owner, 0, false, role) is not null ||
            XaiverPveActionIdentity.Resolve(row, owner, category, true, role) is not null ||
            XaiverPveActionIdentity.Resolve(row, owner, category, false, !role) is not null ||
            !role && XaiverPveActionIdentity.Resolve(row, 255, category, false, role) is not null)
            throw new Exception($"Native tank defense identity invalid: {row}/{expected}.");
    }
}
