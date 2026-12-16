using System;
using System.Numerics;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Screen-pixel geometry, independent of the theme's inset rims and ornaments.
internal static class XaiverFloatingRunLight
{
    internal const int Samples = 33;
    internal const uint Green = 0xFF74EE64u; // ABGR
    internal const uint Red = 0xFF4749FFu;
    internal const uint Gray = 0x9DB1B1B1u;
    internal const double ActivePeriod = 3.6;
    internal const double AutoPeriod = ActivePeriod / 1.5;
    internal const double IdlePeriod = 8.4;

    internal static float Pulse(bool enabled, double seconds) =>
        enabled ? .5f - .5f * (float)Math.Cos(Math.Tau * (seconds % 2.1 / 2.1)) : 0;

    // Keep a fixed gap and the full halo inside the brand block, even with oversized UI fonts.
    private const float TitleGap = 8;
    private const float TitleClearance = 1.5f;
    internal const float TitleHaloMaximum = 6.5f;
    private const float TitleReserve = TitleGap + TitleHaloMaximum + TitleClearance;
    internal static (float Halo, float Rim, float Core) TitleRadii(float pulse, float scale) =>
        ((5f + 1.5f * Math.Clamp(pulse, 0, 1)) * scale, 4.125f * scale, 3.0625f * scale);
    internal static (float FontScale, Vector2 Lamp) Title(Vector2 title, float width, float available, float preferred, float scale)
    {
        var fontScale = Math.Min(preferred, Math.Max(0, available - TitleReserve * scale) / Math.Max(1, width));
        return (fontScale, title + new Vector2(width * fontScale + TitleGap * scale, 0));
    }

    // Borrow at most a third of the vertical clearance, without changing the hit area.
    internal static float PortraitHalfFrame(XaiverFloatingLayout layout) =>
        Math.Min(layout.CompactArtworkSide * .5f + 2 * layout.Scale,
            Math.Min(layout.CompactIconWidth * .5f, layout.HeaderHeight * .5f + layout.EdgeClearance / 3));

    internal static (uint Color, float Opacity) Lamp(XaiverFloatingMode mode, float pulse) => mode switch
    {
        XaiverFloatingMode.Manual => (Red, .32f + .68f * pulse),
        XaiverFloatingMode.Auto => (Green, .54f + .46f * pulse),
        _ => (Gray, 0x9D / 255f),
    };

    internal static double Period(XaiverFloatingMode mode) => mode switch
    {
        XaiverFloatingMode.Auto => AutoPeriod,
        XaiverFloatingMode.Manual => ActivePeriod,
        _ => IdlePeriod,
    };

    internal static (float Wake, float Core, float Head) Trail(float progress)
    {
        var t = Math.Clamp(progress, 0, 1);
        var core = t * t * (3 - 2 * t);
        var leading = Math.Clamp((t - .82f) / .18f, 0, 1);
        return (core, core, .58f * leading * leading);
    }

    // Arc length, not polar angle: constant speed on both long rails and all four round corners.
    internal static float Trace(Span<Vector2> points, Vector2 size, float scale, XaiverFloatingMode mode, double seconds)
    {
        if (points.Length < 2 || !float.IsFinite(size.X) || !float.IsFinite(size.Y) ||
            !float.IsFinite(scale) || scale <= 0 || !double.IsFinite(seconds) ||
            size.X < 36 * scale || size.Y < 23 * scale) return 0;

        var stroke = mode != XaiverFloatingMode.Off ? Math.Max(1.5f, 1.9f * scale) : Math.Max(1f, 1.35f * scale);
        var inset = stroke * .5f + .25f;
        var radius = Math.Min(25 * scale, size.Y * .45f + 2 * scale);
        radius = Math.Min(radius, Math.Min(size.X, size.Y) * .5f) - inset;
        if (radius <= 0) return 0;
        var near = inset + radius;
        var far = size - new Vector2(near);
        var flat = far - new Vector2(near);
        var arc = radius * MathF.PI * .5f;
        var half = flat.X + flat.Y + 2 * arc;
        var period = Period(mode);
        var head = (float)((seconds % period) / period) * (2 * half);
        var length = Math.Min(half * .28f, 116 * scale);

        for (var i = 0; i < points.Length; i++)
        {
            var d = head - length * (points.Length - 1 - i) / (points.Length - 1);
            if (d < 0) d += 2 * half;
            var mirror = d >= half;
            if (mirror) d -= half;

            Vector2 p;
            if (d < flat.X)
                p = new(near + d, inset);
            else if (d < flat.X + arc)
            {
                var angle = (d - flat.X) / radius;
                p = new(far.X + radius * MathF.Sin(angle), near - radius * MathF.Cos(angle));
            }
            else if (d < flat.X + arc + flat.Y)
                p = new(size.X - inset, near + (d - flat.X - arc));
            else
            {
                var angle = (d - flat.X - arc - flat.Y) / radius;
                p = new(far.X + radius * MathF.Cos(angle), far.Y + radius * MathF.Sin(angle));
            }
            points[i] = mirror ? size - p : p;
        }
        return stroke;
    }
}

// The second arrow is the first rotated 180 degrees about the glyph centre.
// Fixed screen-space samples keep the static icon independent of the animated frame.
internal static class XaiverManualIcon
{
    internal const float Weight = 2.8f;
    private static readonly Vector2[] ArcPoints =
    [
        new(-5.7f, 4.8f), new(-6.5f, 3.6f), new(-7.1f, 2.3f), new(-7.4f, .9f),
        new(-7.45f, -.6f), new(-7.2f, -2f), new(-6.7f, -3.3f), new(-5.9f, -4.6f),
        new(-4.9f, -5.6f), new(-3.7f, -6.45f), new(-2.3f, -7.05f), new(-1f, -7.35f),
    ];
    internal static ReadOnlySpan<Vector2> Arc => ArcPoints;
    internal static readonly Vector2 Tip = new(3.5f, -7.5f);
    internal static readonly Vector2 Outer = new(-1.65f, -10.8f);
    internal static readonly Vector2 Inner = new(-1.65f, -4.2f);
}
