using System.Numerics;

namespace XaiverRotation.Engine;

public enum XaiverAoeShape { Unverified, SelfCircle, TargetCircle, Cone, Line }
public readonly record struct XaiverAoeFootprint(XaiverAoeShape Shape, float Reach, float Width = 0);
public readonly record struct XaiverAoeEnemy(ulong Id, Vector2 Center, float HitboxRadius = 0);

/// <summary>Dedicated AoE attack alternatives, not single-target rotations with incidental splash.</summary>
public static class XaiverOffensiveAoePolicy
{
    public const int MinimumTargets = 3;

    // A single new preference for all supported PvE jobs. Preserve an unmistakably
    // all-on legacy profile; mixed/empty/old all-off profiles require explicit opt-in.
    public static bool SharedPermission(bool? savedShared, IEnumerable<bool> legacy) =>
        savedShared ?? (legacy.Any() && legacy.All(value => value));

    public static bool HasMixedLegacyPermission(IEnumerable<bool> legacy) =>
        legacy.Any(value => value) && legacy.Any(value => !value);

    // Ordinary AoE route entry points. The callback must confirm the skill's native
    // identity, level/availability and its actual three-hit geometry. Job-specific
    // resources, committed forms and final submission are still checked downstream.
    public static bool AreaRoute(uint job, int level, Func<uint, bool> allows) => job switch
    {
        19 => allows(7381), 21 => allows(41), 32 => allows(3621), 37 => allows(16141),
        20 => allows(62), 22 => allows(86), 30 => allows(2254),
        34 => SamuraiAreaRoute(level, allows), 39 => allows(24376), 41 => allows(34614),
        23 => allows(106), 31 => allows(2870), 38 => allows(15993),
        25 => allows(147) || allows(25793), // Blizzard II unlocks before Fire II.
        27 => allows(16511), 35 => allows(16524) || allows(16525) || allows(7509), 42 => allows(34656),
        24 => allows(139), 28 => allows(16539), 33 => allows(3615), 40 => allows(24297),
        _ => false,
    };

    private const uint CircleOfScorn = 23;
    private const uint BowShock = 16159;
    private const uint SaltedEarth = 3639;
    private const uint Ricochet = 2890;
    private const uint LordOfCrowns = 7444;
    private const uint Flare = 162;

    // PvE Action sheet geometry. Unknown centers (e.g. existing ground effects) fail closed.
    // Use centers with a conservative 90-degree cone; do not guess how native hitbox edges clip.
    public static XaiverAoeFootprint? Footprint(uint row) => row switch
    {
        // PLD
        CircleOfScorn => new(XaiverAoeShape.SelfCircle, 5, 0),
        7381 => new(XaiverAoeShape.SelfCircle, 5, 0), // Total Eclipse
        16457 => new(XaiverAoeShape.SelfCircle, 5, 0), // Prominence
        16458 => new(XaiverAoeShape.SelfCircle, 5, 0), // Holy Circle
        // WAR
        41 => new(XaiverAoeShape.SelfCircle, 5, 0), // Overpower
        51 => new(XaiverAoeShape.SelfCircle, 5, 0), // Steel Cyclone
        3550 => new(XaiverAoeShape.SelfCircle, 5, 0), // Decimate
        16462 => new(XaiverAoeShape.SelfCircle, 5, 0), // Mythril Tempest
        16463 => new(XaiverAoeShape.SelfCircle, 5, 0), // Chaotic Cyclone
        25752 => new(XaiverAoeShape.SelfCircle, 5, 0), // Orogeny
        // DRK
        3621 => new(XaiverAoeShape.SelfCircle, 5, 0), // Unleash
        16468 => new(XaiverAoeShape.SelfCircle, 5, 0), // Stalwart Soul
        16466 => new(XaiverAoeShape.Line, 10, 4), // Flood of Darkness
        16469 => new(XaiverAoeShape.Line, 10, 4), // Flood of Shadow
        7391 => new(XaiverAoeShape.SelfCircle, 5), // Quietus
        36931 => new(XaiverAoeShape.SelfCircle, 5), // Impalement
        3641 => new(XaiverAoeShape.TargetCircle, 5), // Abyssal Drain (alternative to Carve and Spit)
        SaltedEarth => new(XaiverAoeShape.SelfCircle, 5, 0), // Salted Earth
        25756 => new(XaiverAoeShape.Unverified, 5, 0), // Salt and Darkness
        // GNB
        16141 => new(XaiverAoeShape.SelfCircle, 5, 0), // Demon Slice
        16149 => new(XaiverAoeShape.SelfCircle, 5, 0), // Demon Slaughter
        16163 => new(XaiverAoeShape.SelfCircle, 5, 0), // Fated Circle
        36936 => new(XaiverAoeShape.SelfCircle, 5, 0), // Fated Brand
        BowShock => new(XaiverAoeShape.SelfCircle, 5, 0),
        // MNK
        62 => new(XaiverAoeShape.SelfCircle, 5, 0), // Arm of the Destroyer
        70 => new(XaiverAoeShape.SelfCircle, 5, 0), // Rockbreaker
        16473 => new(XaiverAoeShape.SelfCircle, 5, 0), // Four-point Fury
        25767 => new(XaiverAoeShape.SelfCircle, 5, 0), // Shadow of the Destroyer
        25763 => new(XaiverAoeShape.Line, 10, 4), // Howling Fist
        16474 => new(XaiverAoeShape.Line, 10, 4), // Enlightenment
        // DRG
        86 => new(XaiverAoeShape.Line, 10, 4), // Doom Spike
        7397 => new(XaiverAoeShape.Line, 10, 4), // Sonic Thrust
        16477 => new(XaiverAoeShape.Line, 10, 4), // Coerthan Torment
        25770 => new(XaiverAoeShape.Line, 10, 4), // Draconian Fury
        // NIN
        2254 => new(XaiverAoeShape.SelfCircle, 5, 0), // Death Blossom
        16488 => new(XaiverAoeShape.SelfCircle, 5, 0), // Hakke Mujinsatsu
        2266 => new(XaiverAoeShape.TargetCircle, 5, 0), // Katon
        2269 => new(XaiverAoeShape.TargetCircle, 5, 0), // Huton
        16491 => new(XaiverAoeShape.TargetCircle, 5, 0), // Goka Mekkyaku
        2270 => new(XaiverAoeShape.SelfCircle, 5, 0), // Doton
        18876 => new(XaiverAoeShape.TargetCircle, 5, 0), // Katon
        18879 => new(XaiverAoeShape.TargetCircle, 5, 0), // Huton
        18880 => new(XaiverAoeShape.SelfCircle, 5, 0), // Doton
        7401 => new(XaiverAoeShape.TargetCircle, 6, 0), // Hellfrog Medium
        36959 => new(XaiverAoeShape.TargetCircle, 6, 0), // Deathfrog Medium
        // SAM
        7483 => new(XaiverAoeShape.Cone, 8, 0), // Fuga
        25780 => new(XaiverAoeShape.SelfCircle, 5, 0), // Fuko
        7484 => new(XaiverAoeShape.SelfCircle, 5, 0), // Mangetsu
        7485 => new(XaiverAoeShape.SelfCircle, 5, 0), // Oka
        7488 => new(XaiverAoeShape.SelfCircle, 8, 0), // Tenka Goken
        16485 => new(XaiverAoeShape.SelfCircle, 8, 0), // Kaeshi: Goken
        7491 => new(XaiverAoeShape.SelfCircle, 5, 0), // Hissatsu: Kyuten
        7496 => new(XaiverAoeShape.Line, 10, 4), // Hissatsu: Guren
        36965 => new(XaiverAoeShape.SelfCircle, 8, 0), // Tendo Goken
        36967 => new(XaiverAoeShape.SelfCircle, 8, 0), // Tendo Kaeshi Goken
        // RPR
        24376 => new(XaiverAoeShape.SelfCircle, 5, 0), // Spinning Scythe
        24377 => new(XaiverAoeShape.SelfCircle, 5, 0), // Nightmare Scythe
        24379 => new(XaiverAoeShape.SelfCircle, 5, 0), // Whorl of Death
        24381 => new(XaiverAoeShape.SelfCircle, 5, 0), // Soul Scythe
        24384 => new(XaiverAoeShape.Cone, 8, 0), // Guillotine
        24392 => new(XaiverAoeShape.Cone, 8, 0), // Grim Swathe
        24397 => new(XaiverAoeShape.Cone, 8, 0), // Grim Reaping
        24400 => new(XaiverAoeShape.Cone, 8, 0), // Lemure's Scythe
        36972 => new(XaiverAoeShape.Cone, 8, 0), // Executioner's Guillotine
        // VPR
        34614 => new(XaiverAoeShape.SelfCircle, 5, 0), // Steel Maw
        34615 => new(XaiverAoeShape.SelfCircle, 5, 0), // Reaving Maw
        34616 => new(XaiverAoeShape.SelfCircle, 5, 0), // Hunter's Bite
        34617 => new(XaiverAoeShape.SelfCircle, 5, 0), // Swiftskin's Bite
        34618 => new(XaiverAoeShape.SelfCircle, 5, 0), // Jagged Maw
        34619 => new(XaiverAoeShape.SelfCircle, 5, 0), // Bloodied Maw
        34623 => new(XaiverAoeShape.SelfCircle, 5, 0), // Vicepit
        34624 => new(XaiverAoeShape.SelfCircle, 5, 0), // Hunter's Den
        34625 => new(XaiverAoeShape.SelfCircle, 5, 0), // Swiftskin's Den
        34635 => new(XaiverAoeShape.SelfCircle, 5, 0), // Last Lash
        34638 => new(XaiverAoeShape.SelfCircle, 5, 0), // Twinfang Thresh
        34639 => new(XaiverAoeShape.SelfCircle, 5, 0), // Twinblood Thresh
        // BRD
        106 => new(XaiverAoeShape.Cone, 12, 0), // Quick Nock
        117 => new(XaiverAoeShape.TargetCircle, 8, 0), // Rain of Death
        36974 => new(XaiverAoeShape.TargetCircle, 5, 0), // Wide Volley
        25783 => new(XaiverAoeShape.Cone, 12, 0), // Ladonsbite
        16494 => new(XaiverAoeShape.TargetCircle, 5, 0), // Shadowbite
        // DNC
        15993 => new(XaiverAoeShape.SelfCircle, 5, 0), // Windmill
        15994 => new(XaiverAoeShape.SelfCircle, 5, 0), // Bladeshower
        15995 => new(XaiverAoeShape.SelfCircle, 5, 0), // Rising Windmill
        15996 => new(XaiverAoeShape.SelfCircle, 5, 0), // Bloodshower
        16008 => new(XaiverAoeShape.SelfCircle, 5, 0), // Fan Dance II
        // MCH
        2870 => new(XaiverAoeShape.Cone, 12, 0), // Spread Shot
        16497 => new(XaiverAoeShape.Cone, 12, 0), // Auto Crossbow
        16499 => new(XaiverAoeShape.Cone, 12, 0), // Bioblaster
        25786 => new(XaiverAoeShape.Cone, 12, 0), // Scattergun
        2890 => new(XaiverAoeShape.TargetCircle, 5, 0), // Ricochet
        // BLM
        147 => new(XaiverAoeShape.TargetCircle, 5, 0), // Fire II
        7447 => new(XaiverAoeShape.TargetCircle, 5, 0), // Thunder II
        25793 => new(XaiverAoeShape.TargetCircle, 5, 0), // Blizzard II
        159 => new(XaiverAoeShape.TargetCircle, 5, 0), // Freeze
        162 => new(XaiverAoeShape.TargetCircle, 5, 0), // Flare
        7420 => new(XaiverAoeShape.TargetCircle, 5, 0), // Thunder IV
        25794 => new(XaiverAoeShape.TargetCircle, 5, 0), // High Fire II
        25795 => new(XaiverAoeShape.TargetCircle, 5, 0), // High Blizzard II
        36987 => new(XaiverAoeShape.TargetCircle, 5, 0), // High Thunder II
        // SMN
        16511 => new(XaiverAoeShape.TargetCircle, 5, 0), // Outburst
        25884 => new(XaiverAoeShape.TargetCircle, 5, 0), // Precious Brilliance
        3578 => new(XaiverAoeShape.TargetCircle, 5, 0), // Painflare
        16510 => new(XaiverAoeShape.TargetCircle, 5, 0), // Energy Siphon
        25826 => new(XaiverAoeShape.TargetCircle, 5, 0), // Tri-disaster
        16515 => new(XaiverAoeShape.TargetCircle, 8, 0), // Brand of Purgatory
        25814 => new(XaiverAoeShape.TargetCircle, 5, 0), // Ruby Outburst
        25815 => new(XaiverAoeShape.TargetCircle, 5, 0), // Topaz Outburst
        25816 => new(XaiverAoeShape.TargetCircle, 5, 0), // Emerald Outburst
        25821 => new(XaiverAoeShape.TargetCircle, 5, 0), // Astral Flare
        36995 => new(XaiverAoeShape.TargetCircle, 8, 0), // Umbral Flare
        25827 => new(XaiverAoeShape.TargetCircle, 5, 0), // Ruby Disaster
        25828 => new(XaiverAoeShape.TargetCircle, 5, 0), // Topaz Disaster
        25829 => new(XaiverAoeShape.TargetCircle, 5, 0), // Emerald Disaster
        25832 => new(XaiverAoeShape.TargetCircle, 5, 0), // Ruby Catastrophe
        25833 => new(XaiverAoeShape.TargetCircle, 5, 0), // Topaz Catastrophe
        25834 => new(XaiverAoeShape.TargetCircle, 5, 0), // Emerald Catastrophe
        // RDM
        7509 => new(XaiverAoeShape.TargetCircle, 5, 0), // Scatter
        7513 => new(XaiverAoeShape.Cone, 8, 0), // Moulinet
        7530 => new(XaiverAoeShape.Cone, 8, 0), // Enchanted Moulinet
        16524 => new(XaiverAoeShape.TargetCircle, 5, 0), // Verthunder II
        16525 => new(XaiverAoeShape.TargetCircle, 5, 0), // Veraero II
        16526 => new(XaiverAoeShape.TargetCircle, 5, 0), // Impact
        37002 => new(XaiverAoeShape.Cone, 8, 0), // Enchanted Moulinet Deux
        37003 => new(XaiverAoeShape.Cone, 8, 0), // Enchanted Moulinet Trois
        // PCT
        34656 => new(XaiverAoeShape.TargetCircle, 5, 0), // Fire II in Red
        34657 => new(XaiverAoeShape.TargetCircle, 5, 0), // Aero II in Green
        34658 => new(XaiverAoeShape.TargetCircle, 5, 0), // Water II in Blue
        34659 => new(XaiverAoeShape.TargetCircle, 5, 0), // Blizzard II in Cyan
        34660 => new(XaiverAoeShape.TargetCircle, 5, 0), // Stone II in Yellow
        34661 => new(XaiverAoeShape.TargetCircle, 5, 0), // Thunder II in Magenta
        // WHM
        139 => new(XaiverAoeShape.SelfCircle, 8, 0), // Holy
        25860 => new(XaiverAoeShape.SelfCircle, 8, 0), // Holy III
        // SCH
        16539 => new(XaiverAoeShape.SelfCircle, 5, 0), // Art of War
        25866 => new(XaiverAoeShape.SelfCircle, 5, 0), // Art of War II
        // AST
        3615 => new(XaiverAoeShape.TargetCircle, 8, 0), // Gravity
        25872 => new(XaiverAoeShape.TargetCircle, 8, 0), // Gravity II
        7444 => new(XaiverAoeShape.SelfCircle, 20, 0), // Lord of Crowns
        // SGE
        24297 => new(XaiverAoeShape.SelfCircle, 5, 0), // Dyskrasia
        24315 => new(XaiverAoeShape.SelfCircle, 5, 0), // Dyskrasia II
        37032 => new(XaiverAoeShape.SelfCircle, 5, 0), // Eukrasian Dyskrasia
        _ => null
    };

    // Before Fuko, SAM opens with a cone but its combo finishers are point-blank circles.
    public static bool SamuraiAreaRoute(int level, Func<uint, bool> allows) =>
        level >= 86 ? allows(25780) :
        level >= 26 && allows(7483) && (level < 35 || allows(7484));

    public static bool Allows(uint row, Vector2 actor, Vector2? aim, ReadOnlySpan<XaiverAoeEnemy> enemies,
        bool paladinRotation = false, bool gunbreakerRotation = false, bool darkKnightRotation = false,
        bool machinistRotation = false, bool astrologianRotation = false, bool blackMageFlareBridge = false)
    {
        var footprint = Footprint(row);
        if (footprint is null) return true;

        // These independent damage weaves are also intended as single-target actions.
        // Dedicated AoE weapon skills, Fated Brand and timeline actions keep the normal rule.
        var bowWeave = gunbreakerRotation && row == BowShock;
        var saltWeave = darkKnightRotation && row == SaltedEarth;
        var lordWeave = astrologianRotation && row == LordOfCrowns;
        var independentTargeted = machinistRotation && row == Ricochet || blackMageFlareBridge && row == Flare;
        var minimum = (paladinRotation && row == CircleOfScorn) || bowWeave || saltWeave || lordWeave || independentTargeted
            ? 1 : MinimumTargets;
        Span<ulong> ids = stackalloc ulong[MinimumTargets];
        var found = 0;
        foreach (var enemy in enemies)
        {
            var shape = footprint.Value;
            // Both independent area weaves are centered on the player and can reach a large boss hitbox.
            if ((bowWeave || saltWeave || lordWeave) && float.IsFinite(enemy.HitboxRadius) && enemy.HitboxRadius is > 0 and <= 100)
                shape = shape with { Reach = shape.Reach + enemy.HitboxRadius };
            if (enemy.Id == 0 || ids[..found].Contains(enemy.Id) || !Hits(shape, actor, aim, enemy.Center))
                continue;
            ids[found++] = enemy.Id;
            if (found == minimum) return true;
        }
        return false;
    }

    /// <summary>Score only the exact verified footprint, retaining the preferred aim on ties.
    /// The caller supplies unique engaged IDs and independently proves the aim's native range and eligibility.</summary>
    public static int CountSmartHits(uint row, Vector2 actor, Vector2 aim, ReadOnlySpan<XaiverAoeEnemy> enemies)
    {
        if (Footprint(row) is not { Shape: XaiverAoeShape.TargetCircle or XaiverAoeShape.Line or XaiverAoeShape.Cone } shape)
            return 0;
        var count = 0;
        foreach (var enemy in enemies)
            if (enemy.Id != 0 && Hits(shape, actor, aim, enemy.Center)) count++;
        return count;
    }

    public static bool PreferSmartAim(ulong aim, int hits, ulong best, int bestHits, ulong preferred) =>
        aim != 0 && hits >= MinimumTargets && (hits > bestHits || hits == bestHits &&
            (best == 0 || best != preferred && (aim == preferred || aim < best)));

    private static bool Hits(XaiverAoeFootprint shape, Vector2 actor, Vector2? aim, Vector2 enemy)
    {
        if (shape.Shape == XaiverAoeShape.TargetCircle)
            return aim is { } center && Vector2.DistanceSquared(center, enemy) <= shape.Reach * shape.Reach;

        var delta = enemy - actor;
        if (shape.Shape == XaiverAoeShape.SelfCircle)
            return delta.LengthSquared() <= shape.Reach * shape.Reach;
        if (shape.Shape == XaiverAoeShape.Unverified || aim is not { } heading)
            return false;

        var aimDelta = heading - actor;
        if (!(aimDelta.LengthSquared() > 0)) return false;
        var forward = Vector2.Normalize(aimDelta);
        var along = Vector2.Dot(forward, delta);
        var side = MathF.Abs(Vector2.Dot(new Vector2(-forward.Y, forward.X), delta));
        return shape.Shape == XaiverAoeShape.Line
            ? along >= 0 && along <= shape.Reach && side <= shape.Width / 2
            : along >= side && delta.LengthSquared() <= shape.Reach * shape.Reach;
    }
}
