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

    // Selection remains exclusive: Holy Spirit is preferred when actually legal,
    // but a movement/cast/level/native-readiness gap may use ordinary Shield Lob.
    // Explicit OFF still disables all optional distant fillers.
    public static bool MayFallbackToShieldLob(XaiverPaladinRangedOptions mode, bool holyLegal) =>
        !holyLegal && Normalize(mode) != XaiverPaladinRangedOptions.None;

    public static XaiverPaladinRangedOptions Selection(XaiverPaladinRangedOptions current, XaiverPaladinRangedOptions remembered) =>
        Normalize(current) is var active && active != XaiverPaladinRangedOptions.None ? active :
        Normalize(remembered) is var saved && saved != XaiverPaladinRangedOptions.None ? saved :
        XaiverPaladinRangedOptions.Defaults;

    public static (XaiverPaladinRangedOptions Active, XaiverPaladinRangedOptions Selected) FloatingClick(
        XaiverPaladinRangedOptions current, XaiverPaladinRangedOptions remembered, bool rightClick)
    {
        var selected = Selection(current, remembered);
        bool enabled = Normalize(current) != XaiverPaladinRangedOptions.None;
        if (rightClick)
        {
            selected = selected == XaiverPaladinRangedOptions.ShieldLob
                ? XaiverPaladinRangedOptions.HolySpirit : XaiverPaladinRangedOptions.ShieldLob;
            return (enabled ? selected : XaiverPaladinRangedOptions.None, selected);
        }
        return (enabled ? XaiverPaladinRangedOptions.None : selected, selected);
    }

    public static XaiverPaladinRangedOptions Toggle(XaiverPaladinRangedOptions current, XaiverPaladinRangedOptions choice) =>
        choice is XaiverPaladinRangedOptions.HolySpirit or XaiverPaladinRangedOptions.ShieldLob
            ? Normalize(current) == choice ? XaiverPaladinRangedOptions.None : choice
            : Normalize(current);
}
