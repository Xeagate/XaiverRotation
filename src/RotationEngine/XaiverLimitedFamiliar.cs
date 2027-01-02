using System;

namespace XaiverRotation.Engine;

/// <summary>Peered game XBMPet/Action rows whose Trick is a direct selected-target hit, including separately verified poison or self-healing effects.</summary>
public static class XaiverLimitedFamiliar
{
    public const uint FirstBattlehorn = 44881, SecondBattlehorn = 44892, ThirdBattlehorn = 44894;

    // XBMPet.Action and Pet.Abilities[0] must both be direct single-target
    // before the host is allowed to issue the generic Trick command.
    public static (uint Trick, uint Named) DirectRows(int configuredPet) => configuredPet switch
    {
        7 => (48645, 44947),
        8 => (45187, 44949), // diremite: direct piercing poison
        10 => (45187, 44953), // wespe: direct piercing poison
        12 => (45188, 44957),
        16 => (45186, 44965),
        17 => (49689, 44967), // slime: direct damage + self absorption
        19 => (49689, 44971), // bat: direct damage + self absorption
        24 => (45187, 44981),
        32 => (45187, 44997),
        33 => (48645, 44999),
        37 => (45186, 45007),
        42 => (45187, 45017), // cobra: direct piercing poison
        43 => (45186, 45019),
        45 => (49694, 45023),
        48 => (49695, 45029),
        _ => default
    };

    public const uint TemperedRelease = 44890, TargetedRelease = 47092;
    public const uint OneWithNature = 4601, LingeringVantage = 4614;
    // These two exact named Release skills are single-target, non-movement.
    // All other configured families retain manual ownership of Nature/Borrow.
    public static uint DirectReleaseRow(int configuredPet) => configuredPet switch { 24 => 44982, 32 => 44998, _ => 0 };

    // Exact named Trick action tooltip affinities for the 15 direct rows.
    public static XaiverLimitedJobResources.Affinity DirectAffinity(int configuredPet) => configuredPet switch
    {
        10 or 19 or 32 => XaiverLimitedJobResources.Affinity.Volant,
        8 or 12 or 37 => XaiverLimitedJobResources.Affinity.Rampant,
        16 or 24 or 42 or 43 or 48 => XaiverLimitedJobResources.Affinity.Durant,
        7 or 17 or 33 or 45 => XaiverLimitedJobResources.Affinity.Eldritch,
        _ => XaiverLimitedJobResources.Affinity.Unknown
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
