using System;
using System.Collections.Generic;

namespace XaiverRotation.Engine;

/// <summary>Explicit PvE sheet exceptions for actions that cannot be found by ClassJob and exact display name.</summary>
public static class XaiverMeleeActionRows
{
    private sealed record Row(uint Job, uint Category, string NativeName, string? RotationName = null);

    // These adjusted actions use ClassJob=0 even though ClassJobCategory identifies the job.
    // Require exact row, category, and native name; never accept arbitrary same-name NPC/PvP rows.
    private static readonly IReadOnlyDictionary<uint, Row> Rows = new Dictionary<uint, Row>
    {
        [3545] = new(20, 21, "Elixir Field"),
        [36948] = new(20, 21, "Elixir Burst"),
        [25882] = new(20, 21, "Flint Strike"),
        [25768] = new(20, 21, "Rising Phoenix"),
        [25765] = new(20, 21, "Celestial Revolution"),
        [3543] = new(20, 21, "Tornado Kick"),
        [25769] = new(20, 21, "Phantom Rush"),
        [36940] = new(20, 41, "Steeled Meditation"),
        [36942] = new(20, 21, "Forbidden Meditation"),
        [3547] = new(20, 21, "the Forbidden Chakra", "The Forbidden Chakra"),
        [16479] = new(22, 23, "Raiden Thrust"),
        [36952] = new(22, 23, "Drakesbane"),
        [25770] = new(22, 23, "Draconian Fury"),
        [2265] = new(30, 92, "Fuma Shuriken"),
        [2267] = new(30, 92, "Raiton"),
        [2266] = new(30, 92, "Katon"),
        [16492] = new(30, 92, "Hyosho Ranryu"),
        [16491] = new(30, 92, "Goka Mekkyaku"),
        [2270] = new(30, 92, "Doton"),
        [2271] = new(30, 92, "Suiton"),
        [2269] = new(30, 92, "Huton"),
        [2272] = new(30, 92, "Rabbit Medium"),
        [36960] = new(30, 92, "Zesho Meppo"),
        [36959] = new(30, 92, "Deathfrog Medium"),
        [36961] = new(30, 92, "Tenri Jindo"),
        [7489] = new(34, 111, "Higanbana"),
        [7488] = new(34, 111, "Tenka Goken"),
        [7487] = new(34, 111, "Midare Setsugekka"),
        [36965] = new(34, 111, "Tendo Goken"),
        [36966] = new(34, 111, "Tendo Setsugekka"),
        [16485] = new(34, 111, "Kaeshi: Goken"),
        [16486] = new(34, 111, "Kaeshi: Setsugekka"),
        [36967] = new(34, 111, "Tendo Kaeshi Goken"),
        [36968] = new(34, 111, "Tendo Kaeshi Setsugekka"),
        [25782] = new(34, 111, "Kaeshi: Namikiri"),
        [36970] = new(39, 180, "Executioner's Gibbet"),
        [36971] = new(39, 180, "Executioner's Gallows"),
        [36972] = new(39, 180, "Executioner's Guillotine"),
        [24388] = new(39, 180, "Harvest Moon"),
        [24390] = new(39, 180, "Unveiled Gibbet"),
        [24391] = new(39, 180, "Unveiled Gallows"),
        [24395] = new(39, 180, "Void Reaping"),
        [24396] = new(39, 180, "Cross Reaping"),
        [24397] = new(39, 180, "Grim Reaping"),
        [24399] = new(39, 180, "Lemure's Slice"),
        [24400] = new(39, 180, "Lemure's Scythe"),
        [36969] = new(39, 180, "Sacrificium"),
        [36973] = new(39, 180, "Perfectio"),
        [34608] = new(41, 196, "Hunter's Sting"),
        [34609] = new(41, 196, "Swiftskin's Sting"),
        [34610] = new(41, 196, "Flanksting Strike"),
        [34611] = new(41, 196, "Flanksbane Fang"),
        [34612] = new(41, 196, "Hindsting Strike"),
        [34613] = new(41, 196, "Hindsbane Fang"),
        [34616] = new(41, 196, "Hunter's Bite"),
        [34617] = new(41, 196, "Swiftskin's Bite"),
        [34618] = new(41, 196, "Jagged Maw"),
        [34619] = new(41, 196, "Bloodied Maw"),
        [34636] = new(41, 196, "Twinfang Bite"),
        [34637] = new(41, 196, "Twinblood Bite"),
        [34638] = new(41, 196, "Twinfang Thresh"),
        [34639] = new(41, 196, "Twinblood Thresh"),
        [34644] = new(41, 196, "Uncoiled Twinfang"),
        [34645] = new(41, 196, "Uncoiled Twinblood"),
        [34627] = new(41, 196, "First Generation"),
        [34628] = new(41, 196, "Second Generation"),
        [34629] = new(41, 196, "Third Generation"),
        [34630] = new(41, 196, "Fourth Generation"),
        [34631] = new(41, 196, "Ouroboros"),
        [34634] = new(41, 196, "Death Rattle"),
        [34635] = new(41, 196, "Last Lash"),
        [34640] = new(41, 196, "First Legacy"),
        [34641] = new(41, 196, "Second Legacy"),
        [34642] = new(41, 196, "Third Legacy"),
        [34643] = new(41, 196, "Fourth Legacy"),
    };

    public static string? NativeException(uint job, uint row, uint category, string nativeName, bool isPvP)
    {
        if (isPvP || !Rows.TryGetValue(row, out var expected) || job != expected.Job ||
            category != expected.Category || !string.Equals(nativeName, expected.NativeName, StringComparison.Ordinal))
            return null;
        return expected.RotationName ?? nativeName;
    }
}
