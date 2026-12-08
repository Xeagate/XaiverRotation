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

        // The reported Lv70 PLD oGCD is an explicit AoE, not a missing unlock.
        for (var count = 0; count <= 3; count++)
            Expect(XaiverOffensiveAoePolicy.Allows(23, Vector2.Zero, null, enemies.AsSpan(0, count)) == (count == 3),
                $"Circle of Scorn: {count} confirmed hits with the default AoE policy");

        for (var count = 0; count <= 3; count++)
            Expect(XaiverOffensiveAoePolicy.Allows(23, Vector2.Zero, null, enemies.AsSpan(0, count),
                paladinRotation: true) == (count > 0), $"PLD rotation Circle of Scorn: {count} confirmed hits");
        Expect(!XaiverOffensiveAoePolicy.Allows(23, Vector2.Zero, null, [new(1, new(5.01f, 0))],
            paladinRotation: true), "Circle of Scorn still needs an enemy within range");
        Expect(!XaiverOffensiveAoePolicy.Allows(23, Vector2.Zero, null, [new(0, new(2, 0))],
            paladinRotation: true), "Circle of Scorn never sends on an unverified ID");
        foreach (uint row in new uint[] { 7381, 16457, 16458, 16159 })
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, null, enemies.AsSpan(0, 2),
                paladinRotation: true), "No other action gets the Paladin exception");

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
        // Three for Verthunder II's target circle do not establish three for the
        // Enchanted Moulinet cone; an extended-range Riposte is still a legal fallback.
        var redAim = new Vector2(6, 0);
        XaiverAoeEnemy[] redPack = [new(1, redAim), new(2, new(9, -1)), new(3, new(9, 1))];
        Expect(XaiverOffensiveAoePolicy.Allows(16524, Vector2.Zero, redAim, redPack), "Red spell AoE pack");
        Expect(!XaiverOffensiveAoePolicy.Allows(7530, Vector2.Zero, redAim, redPack), "Red melee cone cannot reach pack");
        XaiverAoeEnemy[] redCone = [new(1, redAim), new(2, new(.5f, -.1f)), new(3, new(.6f, .1f))];
        Expect(!XaiverOffensiveAoePolicy.Allows(16524, Vector2.Zero, redAim, redCone), "Red spell circle cannot reach spread pack");
        Expect(XaiverOffensiveAoePolicy.Allows(7530, Vector2.Zero, redAim, redCone), "Red melee cone can legally reach spread pack");
        Expect(XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 6, extendedRange: true) &&
            !XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 6, extendedRange: false), "Riposte fallback still needs native range");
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
