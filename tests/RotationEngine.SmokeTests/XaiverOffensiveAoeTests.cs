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

        // The real common action-selection contract, not merely footprint existence.
        // All 21 supported jobs have a verified starter; one/two/three/four and
        // falling back after a mob dies are recomputed from the actual same geometry.
        var liveJobs = XaiverRoleLab.Jobs.Where(j => j.Capability == XaiverJobCapability.ManualStart).ToArray();
        Expect(liveJobs.Length == 21, "all supported PvE jobs use the same permission");
        var additional = new XaiverAoeEnemy(4, new(3.5f, 1f));
        var cohort = enemies.Append(additional).ToArray();
        foreach (var job in liveJobs)
        {
            foreach (var count in new[] { 0, 1, 2, 3, 4, 2 })
            {
                bool Route(bool permission) => permission && XaiverOffensiveAoePolicy.AreaRoute(job.Row, 100,
                    row => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, cohort.AsSpan(0,count)));
                Expect(Route(true) == (count >= 3), $"{job.Code}: auto lane at {count}");
                Expect(!Route(false), $"{job.Code}: common switch off at {count}");
            }
            Expect(!XaiverOffensiveAoePolicy.AreaRoute(job.Row, 100, _ => false),
                $"{job.Code}: unlearned, disabled, or unknown route never becomes group");
            Expect(!XaiverOffensiveAoePolicy.AreaRoute(job.Row, 100, row =>
                XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim,
                    [new(1, new(2, 0)), new(1, new(3, 0)), new(2, new(4, 1))])),
                $"{job.Code}: duplicate ID is not a third enemy");
        }
        Expect(!XaiverOffensiveAoePolicy.AreaRoute(0, 100, _ => true), "unknown job fails closed");
        Expect(XaiverOffensiveAoePolicy.AreaRoute(25, 12, row => row == 25793),
            "BLM can use its learned Blizzard II before Fire II");
        Expect(XaiverOffensiveAoePolicy.AreaRoute(34, 26, row => row == 7483),
            "low SAM uses its available Fuga footprint");
        Expect(!XaiverOffensiveAoePolicy.AreaRoute(34, 35, row => row == 7483),
            "SAM cone and required point-blank finisher both need the real cohort");
        Expect(XaiverOffensiveAoePolicy.SharedPermission(true, [false, false]), "explicit global ON wins");
        Expect(!XaiverOffensiveAoePolicy.SharedPermission(false,[true,true]), "explicit OFF wins");
        Expect(XaiverOffensiveAoePolicy.SharedPermission(null,[true,true]), "unambiguously enabled legacy");
        Expect(!XaiverOffensiveAoePolicy.SharedPermission(null,[true,false]), "mixed legacy safely starts off");
        Expect(XaiverOffensiveAoePolicy.HasMixedLegacyPermission([true,false]), "mixed legacy warning");
        Expect(!XaiverOffensiveAoePolicy.SharedPermission(null,[]), "new global profile defaults off");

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

        for (var count = 0; count <= 3; count++)
        {
            Expect(XaiverOffensiveAoePolicy.Allows(16159, Vector2.Zero, null, enemies.AsSpan(0, count)) == (count == 3),
                "Bow Shock outside the GNB rotation keeps the usual eligibility rule");
            Expect(XaiverOffensiveAoePolicy.Allows(16159, Vector2.Zero, null, enemies.AsSpan(0, count),
                gunbreakerRotation: true) == (count > 0), "Gunbreaker can weave Bow Shock with one or more engaged hits");
        }
        Expect(XaiverOffensiveAoePolicy.Allows(16159, Vector2.Zero, null, [new(1, new(7, 0), 2)],
            gunbreakerRotation: true), "Bow Shock can reach the hitbox edge of a large enemy");
        Expect(!XaiverOffensiveAoePolicy.Allows(16159, Vector2.Zero, null, [new(1, new(7.01f, 0), 2)],
            gunbreakerRotation: true), "Bow Shock must not fire beyond its radius");
        Expect(!XaiverOffensiveAoePolicy.Allows(16159, Vector2.Zero, null, [new(0, new(1, 0))],
            gunbreakerRotation: true), "An unverified enemy does not count");
        foreach (var row in new uint[] { 23, 16141, 16149, 16163, 36936 })
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, null, enemies.AsSpan(0, 2),
                gunbreakerRotation: true), "Bow Shock is the only skill with the Gunbreaker exception.");

        // Salted Earth is its own damage cooldown, not an AoE alternative to a single-target spell.
        for (var count = 0; count <= 3; count++)
        {
            Expect(XaiverOffensiveAoePolicy.Allows(3639, Vector2.Zero, null, enemies.AsSpan(0,count)) == (count == 3),
                "Salted Earth outside a scoped DRK rotation retains the normal guard");
            Expect(XaiverOffensiveAoePolicy.Allows(3639, Vector2.Zero, null, enemies.AsSpan(0,count),
                darkKnightRotation: true) == (count > 0), "DRK Salted Earth permits an engaged single target");
        }
        Expect(XaiverOffensiveAoePolicy.Allows(3639, Vector2.Zero, null, [new(1,new(7,0),2)], darkKnightRotation:true),
            "Salted Earth reaches a boss hitbox");
        Expect(!XaiverOffensiveAoePolicy.Allows(3639, Vector2.Zero, null, [new(1,new(7.01f,0),2)], darkKnightRotation:true),
            "Salted Earth must be inside actual radius");
        Expect(!XaiverOffensiveAoePolicy.Allows(3639, Vector2.Zero, null, [new(0,new(1,0))], darkKnightRotation:true),
            "No unverified target");
        foreach (uint row in new uint[] {3621,16468,16466,16469,7391,36931,3641,25756})
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero,aim,enemies.AsSpan(0,2),darkKnightRotation:true),
                "Only Salted Earth gets the exemption; unrelated alternate or unknown-center actions retain guard.");

        for (var count = 0; count <= 3; count++)
        {
            Expect(XaiverOffensiveAoePolicy.Allows(2890, Vector2.Zero, aim,enemies.AsSpan(0,count),
                machinistRotation:true)==(count>0), "Ricochet is a separate charge pool");
            Expect(XaiverOffensiveAoePolicy.Allows(7444, Vector2.Zero, null,enemies.AsSpan(0,count),
                astrologianRotation:true)==(count>0), "Lord is the independently drawn damage card");
            Expect(XaiverOffensiveAoePolicy.Allows(162, Vector2.Zero, aim,enemies.AsSpan(0,count),
                blackMageFlareBridge:true)==(count>0), "Confirmed low-MP Flare Star bridge allows single enemy");
        }
        foreach(var row in new uint[]{2890,7444,162})
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero,aim,enemies.AsSpan(0,2)),
                "Unscoped timeline/default continues using three targets");
        Expect(!XaiverOffensiveAoePolicy.Allows(2890, Vector2.Zero, null,enemies,machinistRotation:true),
            "Ricochet still requires a target anchor");
        Expect(!XaiverOffensiveAoePolicy.Allows(7444, Vector2.Zero, null,[new(1,new(21.01f,0),1)],astrologianRotation:true),
            "Lord still needs an enemy in radius");
        Expect(!XaiverOffensiveAoePolicy.Allows(16499, Vector2.Zero,aim,enemies.AsSpan(0,2),machinistRotation:true) &&
            !XaiverOffensiveAoePolicy.Allows(3615, Vector2.Zero,aim,enemies.AsSpan(0,2),astrologianRotation:true) &&
            !XaiverOffensiveAoePolicy.Allows(147, Vector2.Zero,aim,enemies.AsSpan(0,2),blackMageFlareBridge:true),
            "No blanket exemption for any of the three jobs.");

        XaiverAoeEnemy[] duplicates = [enemies[0], enemies[1], enemies[0]];
        Expect(!XaiverOffensiveAoePolicy.Allows(41, Vector2.Zero, aim, duplicates), "distinct IDs");
        XaiverAoeEnemy[] outsideLine = [enemies[0], enemies[1], new(4, new(3, 2.01f))];
        Expect(!XaiverOffensiveAoePolicy.Allows(25763, Vector2.Zero, aim, outsideLine), "level-synced Monk line");
        Expect(XaiverOffensiveAoePolicy.Allows(25763, Vector2.Zero, aim, enemies), "three in Howling Fist line");
        var splitAim = new Vector2(2, 0);
        XaiverAoeEnemy[] splitMelee = [new(1, splitAim), new(2, new(0, 3)), new(3, new(-3, 0))];
        foreach (uint row in new uint[] { 25763, 16474, 7496, 24384, 24392, 24397, 24400, 36972 })
        {
            uint starter = row is 25763 or 16474 ? 62u : row == 7496 ? 25780u : 24376u;
            Expect(XaiverOffensiveAoePolicy.Allows(starter, Vector2.Zero, splitAim, splitMelee) &&
                !XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, splitAim, splitMelee) &&
                XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, splitAim, enemies),
                $"Three inside the source circle do not authorize exact melee line or cone {row}");
        }
        foreach (uint row in new uint[] { 34616, 34617, 34618, 34619 })
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, enemies.AsSpan(0, 2)) &&
                XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, enemies),
                $"Viper alternate continuation {row} needs three after target count drops");
        var outerAim = new Vector2(6, 0);
        XaiverAoeEnemy[] outerFuga = [new(1, outerAim), new(2, new(7, 1)), new(3, new(8, 0))];
        bool OuterFuga(int level, int count, float distance) => XaiverSamuraiQuickPolicy.CanUseOuterFuga(level,
            XaiverOffensiveAoePolicy.SamuraiAreaRoute(level,
                row => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, outerAim, outerFuga.AsSpan(0, count))), distance);
        Expect(OuterFuga(26, 3, 6) && OuterFuga(34, 3, 8), "Fuga reaches an outer trio before the circle combo unlock");
        Expect(!OuterFuga(25, 3, 6) && !OuterFuga(35, 3, 6) && !OuterFuga(34, 2, 6) &&
            !OuterFuga(34, 3, 8.01f) && !OuterFuga(34, 3, float.NaN), "Fuga respects level, target count and outer range");
        Expect(!XaiverSamuraiQuickPolicy.CanUseOuterFuga(34, false, 6), "Fuga does not override the single lane");
        XaiverAoeEnemy[] demiSpread = [new(1, new(10, 0)), new(2, new(16, 0)), new(3, new(17.9f, 0))];
        var demiAim = demiSpread[0].Center;
        foreach (uint row in new uint[] { 16515, 36995 })
            Expect(XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, demiAim, demiSpread) &&
                !XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, demiAim, demiSpread.AsSpan(0, 2)),
                "Phoenix and Solar use their actual eight-yalm splash and still require three");
        Expect(!XaiverOffensiveAoePolicy.Allows(16511, Vector2.Zero, demiAim, demiSpread) &&
            !XaiverOffensiveAoePolicy.Allows(25821, Vector2.Zero, demiAim, demiSpread),
            "Outburst and Astral Flare keep their shorter radius");
        demiSpread[2] = new(3, new(18.01f, 0));
        Expect(!XaiverOffensiveAoePolicy.Allows(36995, Vector2.Zero, demiAim, demiSpread),
            "A third target outside eight yalms cannot authorize Umbral Flare");
        XaiverAoeEnemy[] crossbowCenters = [new(1, new(2, 0)), new(2, new(3, 0)), new(3, new(12.1f, 0)),
            new(4, new(12.2f, 0)), new(5, new(12.3f, 0)), new(6, new(12.4f, 0))];
        Expect(XaiverMachinistAreaPolicy.PreferAutoCrossbow(crossbowCenters.Length) &&
            !XaiverOffensiveAoePolicy.Allows(16497, Vector2.Zero, aim, crossbowCenters),
            "The sampled six may include edges; two legal centers cannot authorize the sole burst route");
        crossbowCenters[2] = new(3, new(5, 0));
        Expect(XaiverOffensiveAoePolicy.Allows(16497, Vector2.Zero, aim, crossbowCenters),
            "Three legal centers retain the sampled-six preference");
        XaiverAoeEnemy[] fugaOnly = [enemies[0], enemies[1], new(4, new(6, 0))];
        bool SamuraiAllows(uint row) => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, fugaOnly);
        Expect(XaiverOffensiveAoePolicy.SamuraiAreaRoute(34, SamuraiAllows), "Fuga-only levels may use cone");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(35, SamuraiAllows), "Fuga combo requires circular follow-up coverage");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(85, SamuraiAllows), "level-synced Fuga combo must fall back");
        Expect(!XaiverOffensiveAoePolicy.SamuraiAreaRoute(86, SamuraiAllows), "Fuko requires three in its circle");
        Expect(XaiverOffensiveAoePolicy.SamuraiAreaRoute(85,
            row => XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, aim, enemies)), "three in both Samurai shapes");
        Expect(!XaiverOffensiveAoePolicy.Allows(86, Vector2.Zero, aim, outsideLine), "line half-width");
        // A third large enemy can have its edge inside while its center
        // remains outside the shared guard. Do not enter an unsendable group lane.
        foreach (var (row, radius) in new (uint, float)[] { (139, 8), (25860, 8), (16539, 5), (25866, 5), (24297, 5), (24315, 5), (37032, 5) })
        {
            var thirdCenter = radius + 1;
            XaiverAoeEnemy[] edgePack = [new(1, new(2, 0)), new(2, new(3, 0)), new(3, new(thirdCenter, 0))];
            Expect(XaiverHealerLivePolicy.AreaDamageEdge(thirdCenter, 2) < radius &&
                !XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, null, edgePack),
                "A nearby edge alone must not open the self AoE lane and starve the single-target fallback");
            edgePack[2] = new(3, new(radius, 0));
            Expect(XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, null, edgePack),
                "Three confirmed centers at or inside the radius preserve the AoE lane");
        }

        Expect(!XaiverOffensiveAoePolicy.Allows(15993, Vector2.Zero, aim, enemies.AsSpan(0, 2)),
            "Dancer quick group route cannot reopen at two");
        Expect(XaiverOffensiveAoePolicy.Allows(15993, Vector2.Zero, aim, enemies),
            "Dancer quick group route remains available at three");
        var bardAim = new Vector2(11, 0);
        XaiverAoeEnemy[] bardPack = [new(1, bardAim), new(2, new(2, 0)), new(3, new(3, 0))];
        Expect(XaiverOffensiveAoePolicy.Allows(106, Vector2.Zero, bardAim, bardPack) &&
            !XaiverOffensiveAoePolicy.Allows(36974, Vector2.Zero, bardAim, bardPack) &&
            !XaiverOffensiveAoePolicy.Allows(16494, Vector2.Zero, bardAim, bardPack),
            "A legal Quick Nock lane does not establish Wide Volley or Shadowbite coverage");

        var ninjaAim = new Vector2(4, 0);
        XaiverAoeEnemy[] spreadMudra = [new(1, ninjaAim), new(2, new(-4, 0)), new(3, new(-3, 0))];
        Expect(XaiverOffensiveAoePolicy.Allows(2254, Vector2.Zero, ninjaAim, spreadMudra),
            "Ninja may enter its nearby GCD AoE lane");
        foreach (var mudra in new uint[] { 2266, 2269, 16491, 18876 })
        {
            Expect(!XaiverOffensiveAoePolicy.Allows(mudra, Vector2.Zero, ninjaAim, spreadMudra),
                "The GCD lane does not authorize the distant side of a target splash");
            Expect(XaiverOffensiveAoePolicy.Allows(mudra, Vector2.Zero, ninjaAim, enemies),
                "A packed trio still permits the matching area mudra route");
        }
        Expect(XaiverOffensiveAoePolicy.Allows(3621, Vector2.Zero, aim, spreadMudra) &&
            !XaiverOffensiveAoePolicy.Allows(16466, Vector2.Zero, aim, spreadMudra) &&
            XaiverOffensiveAoePolicy.Allows(16469, Vector2.Zero, aim, enemies),
            "Dark Knight's circular combo route does not establish Flood line coverage");
        foreach (var dragoon in new uint[] { 86, 7397, 16477, 25770 })
            Expect(!XaiverOffensiveAoePolicy.Allows(dragoon, Vector2.Zero, aim, enemies.AsSpan(0, 2)) &&
                XaiverOffensiveAoePolicy.Allows(dragoon, Vector2.Zero, aim, enemies),
                "Every Dragoon line combo step shares the two-to-three boundary");

        // Gravity is centered around the selected enemy, not around the caster.
        var gravityAim = new Vector2(12, 0);
        XaiverAoeEnemy[] gravityPack = [new(1, gravityAim), new(2, new(18, 0)), new(3, new(12, 7.9f))];
        foreach (var row in new uint[] { 3615, 25872 })
        {
            Expect(XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, gravityAim, gravityPack),
                "Gravity must count three engaged centers at 0, 6, and 7.9 yalms from the selected enemy");
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, gravityAim, gravityPack.AsSpan(0, 2)),
                "Gravity must still fall back to single target below three");
            gravityPack[2] = new(3, new(12, 8.1f));
            Expect(!XaiverOffensiveAoePolicy.Allows(row, Vector2.Zero, gravityAim, gravityPack),
                "Gravity must not count the third center beyond 8 yalms");
            gravityPack[2] = new(3, new(12, 7.9f));
        }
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
