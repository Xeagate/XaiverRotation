namespace XaiverRotation.Engine;

/// <summary>Controls only the Paladin's ranged fallback, not its normal weaponskill/spell plan.</summary>
[Flags]
public enum XaiverPaladinRangedOptions
{
    None = 0,
    HolySpirit = 1,
    ShieldLob = 2,
    Defaults = HolySpirit | ShieldLob,
}
