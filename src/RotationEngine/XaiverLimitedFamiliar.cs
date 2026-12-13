using System;

namespace XaiverRotation.Engine;

/// <summary>Peered game XBMPet/Action rows whose Trick is a direct single-target hit, with no special Trick effect.</summary>
public static class XaiverLimitedFamiliar
{
    public const uint FirstBattlehorn = 44881, SecondBattlehorn = 44892, ThirdBattlehorn = 44894;

    public static uint SingleTargetTrickRow(int configuredPet) => configuredPet switch
    {
        1 or 14 or 22 or 24 or 32 or 49 => 45187,
        3 or 12 or 26 or 30 or 31 or 39 => 45188,
        16 or 18 or 37 or 43 => 45186,
        2 => 48643,
        21 or 27 or 34 => 48644,
        7 or 33 or 50 => 48645,
        11 => 48646,
        23 => 48647,
        4 or 15 or 41 => 48648,
        47 => 49690,
        29 or 35 => 49691,
        13 or 25 => 49692,
        44 => 49693,
        45 => 49694,
        9 or 48 => 49695,
        5 => 49696,
        _ => 0
    };

    public static uint Summon(ReadOnlySpan<byte> assigned, int level, int currentHorn, bool hasOwnedPet,
        bool optedIn, bool alreadySummoned, bool window, Func<int, bool> verified, Func<uint, bool> ready)
    {
        if (!optedIn || alreadySummoned || !window || currentHorn != 0 || hasOwnedPet ||
            assigned.Length != 3 || level is < 1 or > 50) return 0;
        for (var slot = 0; slot < assigned.Length; slot++)
        {
            var configuredPet = assigned[slot];
            if (SingleTargetTrickRow(configuredPet) == 0 || !verified(configuredPet)) continue;
            (uint horn, int unlock) = slot switch
            {
                0 => (FirstBattlehorn, 1),
                1 => (SecondBattlehorn, 10),
                _ => (ThirdBattlehorn, 20)
            };
            if (level >= unlock && ready(horn)) return horn;
        }
        return 0;
    }
}
