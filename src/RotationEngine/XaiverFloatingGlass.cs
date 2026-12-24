namespace XaiverRotation.Engine;

/// <summary>Independent small control window alpha. Other surfaces retain their own density.</summary>
public static class XaiverFloatingGlass
{
    public const int DefaultDensityPercent = 50;
    public static int MigratePreviousDefault(int percent) => percent == 18 ? DefaultDensityPercent : percent;
    public static float Density(int percent) => Math.Clamp(percent, 0, 100) / 100f;
    private static float Unit(float density) => float.IsFinite(density) ? Math.Clamp(density, 0, 1) : Density(DefaultDensityPercent);

    public static float Panel(float density) => Unit(density);
    public static float Control(float density, float sourceAlpha) =>
        Math.Clamp(.10f + .24f * Math.Clamp(sourceAlpha, 0, 1) + .38f * Unit(density), .10f, .76f);
    // The selected mode remains a readable local anchor, not an opaque full-window wash.
    public static float Selection(float density) => .73f + .23f * Unit(density);
    public static float Hover(float density) => .28f + .45f * Unit(density);
    public const float GlyphBackingOpacity = .57f;

    public static float CompositeAlpha(float under, float over) => 1 - (1 - under) * (1 - over);
}
