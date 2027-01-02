using System;

namespace XaiverRotation.Engine;

/// <summary>Independent, single-target decisions only; callers must verify the live host and target.</summary>
public static class XaiverLimitedJobPilot
{
    public const uint WaterCannon = 11385, SonicBoom = 18308, WaningNocturne = 1727;
    public const uint SmashAxe = 44879, AxebladeBite = 44883, Shieldsplitter = 44885;
    public const int BlueMageSlotCount = 24;

    // Explicit field-zone allowlist. No instances, duties, special content, or unknown territories.
    public static bool AllowsTerritory(uint row) => row is 134 or 135 or 137 or 148 or 152;

    // Separate opt-in for the four boards observed in the local combat log.
    public static bool AllowsBoard(uint job, uint territory) =>
        job == XaiverLimitedJobs.BeastmasterRow && territory is 0x53B or 0x53C or 0x53D or 0x53E;

    public static uint BlueMage(ReadOnlySpan<uint> equipped, bool waning, Func<uint, bool> ready)
    {
        if (waning || equipped.Length != BlueMageSlotCount) return 0;
        if (equipped.Contains(SonicBoom) && ready(SonicBoom)) return SonicBoom;
        if (equipped.Contains(WaterCannon) && ready(WaterCannon)) return WaterCannon;
        return 0;
    }

    public static uint Beastmaster(int level, uint combo, float left, Func<uint, bool> ready)
    {
        if (level is < 1 or > 50 || !float.IsFinite(left) || left < 0) return 0;
        var row = left == 0 ? SmashAxe : combo switch
        {
            SmashAxe when level >= 2 => AxebladeBite,
            SmashAxe => SmashAxe,
            AxebladeBite when level >= 12 => Shieldsplitter,
            AxebladeBite or Shieldsplitter => SmashAxe,
            // Another live combo may be owned by the player or unfamiliar content. Never overwrite.
            _ => 0
        };
        return row != 0 && ready(row) ? row : 0;
    }
}
