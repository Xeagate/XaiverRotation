using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverCombatRecordFlowTests
{
    internal static void Run()
    {
        XaiverCombatRecordFlow.Entry[] entries =
        [
            new(1500, 40, "weapon", 3, 123),
            new(900, 20, "first weave", 4, 124),
            new(900, 21, "same timestamp weave", 4, 125),
            new(2000, 50, "spell", 2, 126),
            new(-1, 1, "invalid", 4, 0),
            new(5000, 80, "later weave", 4, 127),
        ];
        var points = XaiverCombatRecordFlow.Build(entries, 50, 40);
        if (points.Length != 5 || points[0].Entry.Row != 20 || points[1].Entry.Row != 21 ||
            points[0].Track != 0 || points[1].Track != 1 || !points[0].IsAbility ||
            points[2].Entry.ElapsedMilliseconds != 1500 || points[2].IsAbility ||
            points[3].IsAbility || points[3].Track != 1 || points[4].Track != 0)
            throw new Exception("Combat record flow must preserve elapsed times and separate colliding GCD / ability icons.");
        if (XaiverCombatRecordFlow.Build(entries, float.NaN, 40).Length != 0 ||
            XaiverCombatRecordFlow.Build([], 50, 40).Length != 0)
            throw new Exception("Empty and invalid charts must not create synthetic events.");
    }
}
