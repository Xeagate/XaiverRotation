namespace XaiverRotation.Engine;

public enum XaiverModeIndicator { Off, Auto, Manual, Practice, PvpOff }

public static class XaiverPresentationOptions
{
    public const int DefaultScale = 100;
    public const int DefaultTextScale = 112;
    public const int MinScale = 80;
    public const int MaxScale = 130;
    public const int CompactFactor = 75;

    public static int ScalePercent(int percent) => percent == 0 ? DefaultScale : Math.Clamp(percent, MinScale, MaxScale);
    // Text has its own readable default; do not change controls, spacing or timeline row sizes.
    public static int TextScalePercent(int percent) => percent == 0 ? DefaultTextScale : Math.Clamp(percent, MinScale, MaxScale);
    public static float TextScale(int percent) => TextScalePercent(percent) / 100f;
    public static float Scale(int percent) => ScalePercent(percent) / 100f;
    public static float Spacing(int percent, bool compact) => Scale(percent) * (compact ? CompactFactor / 100f : 1f);

    public static XaiverModeIndicator Indicator(bool pvp, bool training, XaiverFloatingMode mode) =>
        pvp ? XaiverModeIndicator.PvpOff :
        mode is not (XaiverFloatingMode.Auto or XaiverFloatingMode.Manual) ? XaiverModeIndicator.Off :
        training ? XaiverModeIndicator.Practice :
        mode == XaiverFloatingMode.Auto ? XaiverModeIndicator.Auto : XaiverModeIndicator.Manual;

    public static bool Notify(XaiverModeIndicator? previous, XaiverModeIndicator current, bool enabled) =>
        enabled && previous.HasValue && previous.Value != current;

    public static bool ShowRecord(bool combatOnly, bool activeOnly, bool inCombat, bool rotationActive) =>
        (!combatOnly || inCombat) && (!activeOnly || rotationActive);

    public static bool IncludeRecordRow(uint actionCategory, bool showAbilities) => showAbilities || actionCategory != 4;
}
