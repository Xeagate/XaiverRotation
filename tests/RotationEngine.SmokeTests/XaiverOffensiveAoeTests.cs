using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverOffensiveAoeTests
{
    internal static void Run()
    {
        uint[] jobActions = [7381, 41, 3621, 16141, 62, 86, 2254, 7483, 24376, 34614,
            106, 15993, 2870, 147, 16511, 16524, 34656, 139, 16539, 3615, 24297];
        XaiverAoeEnemy[] enemies = [new(1, new(2, 0)), new(2, new(3, 0)), new(3, new(4, 1))];
        var aim = new Vector2(3, 0);
        foreach (var action in jobActions)
        {
            Expect(!XaiverOffensiveAoePolicy.Allows(action, Vector2.Zero, aim, enemies.AsSpan(0, 2)),
                $"dedicated AoE {action} must reject two");
            Expect(XaiverOffensiveAoePolicy.Allows(action, Vector2.Zero, aim, enemies),
                $"dedicated AoE {action} must allow three");
        }

        XaiverAoeEnemy[] duplicates = [enemies[0], enemies[1], enemies[0]];
        Expect(!XaiverOffensiveAoePolicy.Allows(41, Vector2.Zero, aim, duplicates), "distinct IDs");
        XaiverAoeEnemy[] outsideLine = [enemies[0], enemies[1], new(4, new(3, 2.01f))];
        Expect(!XaiverOffensiveAoePolicy.Allows(25763, Vector2.Zero, aim, outsideLine), "level-synced Monk line");
        Expect(XaiverOffensiveAoePolicy.Allows(25763, Vector2.Zero, aim, enemies), "three in Howling Fist line");
        XaiverAoeEnemy[] fugaOnly = [enemies[0], enemies[1], new(4, new(6, 0))];
        bool SamuraiAllows(uint row) => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, fugaOnly);
        Expect(XaiverOffensiveAoePolicy.SamuraiAreaRoute(34, SamuraiAllows), "Fuga-only levels may use cone");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(35, SamuraiAllows), "Fuga combo requires circular follow-up coverage");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(85, SamuraiAllows), "level-synced Fuga combo must fall back");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(86, SamuraiAllows), "Fuko requires three in its circle");
        Expect(XaiverOffensiveAoePolicy.SamuraiAreaRoute(85,
            row => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, enemies)), "three in both Samurai shapes");
        Expect(!XaiverOffensiveAoePolicy.Allows(86, Vector2.Zero, aim, outsideLine), "line half-width");
        XaiverAoeEnemy[] behindCone = [enemies[0], enemies[1], new(4, new(-2, 0))];
        Expect(!XaiverOffensiveAoePolicy.Allows(2870, Vector2.Zero, aim, behindCone), "cone heading");
        Expect(!XaiverOffensiveAoePolicy.Allows(16526, Vector2.Zero, null, enemies), "needs splash anchor");
        Expect(!XaiverOffensiveAoePolicy.Allows(25756, Vector2.Zero, aim, enemies), "unverified ground center");
        foreach (uint action in new uint[] { 7525, 7526, 16530, 25858, 16459, 34626, 3571, 24299, 7445 })
            Expect(XaiverOffensiveAoePolicy.Allows(action, Vector2.Zero, null, []), "required finisher or support not gated");
    }

    private static void Expect(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException(reason);
    }
}
