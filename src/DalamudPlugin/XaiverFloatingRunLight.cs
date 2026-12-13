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
    private const float TitleReserve = 14;
    internal static (float FontScale, Vector2 Lamp) Title(Vector2 title, float width, float available, float preferred, float scale)
    {
        var fontScale = Math.Min(preferred, Math.Max(0, available - TitleReserve * scale) / Math.Max(1, width));
        return (fontScale, title + new Vector2(width * fontScale + 8 * scale, 0));
    }

    // Place the lamp beside the selected glyph inside its existing hit rectangle.
    internal static Vector2 CompactLamp(Vector2 center, float scale) => center + new Vector2(16 * scale, 0);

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
