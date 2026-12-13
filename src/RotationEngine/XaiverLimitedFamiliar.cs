using System;

namespace XaiverRotation.Engine;

/// <summary>Peered game XBMPet/Action rows whose Trick is a direct single-target hit, with no special Trick effect.</summary>
public static class XaiverLimitedFamiliar
{
    public const uint FirstBattlehorn = 44881, SecondBattlehorn = 44892, ThirdBattlehorn = 44894;

    // XBMPet.Action and Pet.Abilities[0] must both be direct single-target
    // before the host is allowed to issue the generic Trick command.
    public static (uint Trick, uint Named) DirectRows(int configuredPet) => configuredPet switch
    {
        7 => (48645, 44947),
        12 => (45188, 44957),
        16 => (45186, 44965),
        24 => (45187, 44981),
        32 => (45187, 44997),
        33 => (48645, 44999),
        37 => (45186, 45007),
        43 => (45186, 45019),
        45 => (49694, 45023),
        48 => (49695, 45029),
        _ => default
    };

    public static uint SingleTargetTrickRow(int configuredPet) => DirectRows(configuredPet).Trick;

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
