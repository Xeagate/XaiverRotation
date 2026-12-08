namespace XaiverRotation.Engine;

/// <summary>Controls only the Paladin's ranged fallback, not its normal weaponskill/spell plan.</summary>
[Flags]
public enum XaiverPaladinRangedOptions
{
    None = 0,
    HolySpirit = 1,
    ShieldLob = 2,
    Defaults = HolySpirit,
}

public static class XaiverPaladinRangedPolicy
{
    // Old JSON may contain both flags. Holy Spirit was tried before Shield Lob.
    public static XaiverPaladinRangedOptions Normalize(XaiverPaladinRangedOptions value) =>
        value.HasFlag(XaiverPaladinRangedOptions.HolySpirit) ? XaiverPaladinRangedOptions.HolySpirit :
        value.HasFlag(XaiverPaladinRangedOptions.ShieldLob) ? XaiverPaladinRangedOptions.ShieldLob :
        XaiverPaladinRangedOptions.None;

    public static XaiverPaladinRangedOptions Toggle(XaiverPaladinRangedOptions current, XaiverPaladinRangedOptions choice) =>
        choice is XaiverPaladinRangedOptions.HolySpirit or XaiverPaladinRangedOptions.ShieldLob
            ? Normalize(current) == choice ? XaiverPaladinRangedOptions.None : choice
            : Normalize(current);
}
