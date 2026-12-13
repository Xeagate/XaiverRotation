using System;
using System.Numerics;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Screen-pixel geometry, independent of the theme's inset rims and ornaments.
internal static class XaiverFloatingRunLight
{
    internal const int Samples = 33;
    internal const uint Green = 0xFF74EE64u; // ABGR
    internal const uint Gray = 0x9DB1B1B1u;
    internal const double ActivePeriod = 3.6;
    internal const double IdlePeriod = 8.4;

    internal static float Pulse(bool enabled, double seconds) =>
        enabled ? .5f - .5f * (float)Math.Cos(Math.Tau * (seconds % 2.1 / 2.1)) : 0;

    // Keep a fixed gap and the full halo inside the brand block, even with oversized UI fonts.
    internal const float TitleReserve = 14;
    internal static (float FontScale, Vector2 Lamp) Title(Vector2 title, float width, float available, float preferred, float scale)
    {
        var fontScale = Math.Min(preferred, Math.Max(0, available - TitleReserve * scale) / Math.Max(1, width));
        return (fontScale, title + new Vector2(width * fontScale + 8 * scale, 0));
    }

    internal static Vector2 CompactLamp(Vector2 start, XaiverFloatingLayout layout) =>
        start + new Vector2((layout.CompactIconWidth + layout.CompactArtworkSide) * .5f + 2 * layout.Scale,
            layout.HeaderHeight * .5f - layout.CompactArtworkSide * .5f + 4 * layout.Scale);

    internal static (Vector2 From, Vector2 To) ManualBar(Vector2 min, Vector2 max, float scale)
    {
        var middle = new Vector2((min.X + max.X) * .5f, max.Y - 3.5f * scale);
        var half = new Vector2(Math.Min(15 * scale, (max.X - min.X) * .29f), 0);
        return (middle - half, middle + half);
    }

    // Arc length, not polar angle: constant speed on both long rails and all four round corners.
    internal static float Trace(Span<Vector2> points, Vector2 size, float scale, bool enabled, double seconds)
    {
        if (points.Length < 2 || !float.IsFinite(size.X) || !float.IsFinite(size.Y) ||
            !float.IsFinite(scale) || scale <= 0 || !double.IsFinite(seconds) ||
            size.X < 36 * scale || size.Y < 23 * scale) return 0;

        var stroke = enabled ? Math.Max(1.5f, 1.9f * scale) : Math.Max(1f, 1.35f * scale);
        var inset = stroke * .5f + .25f;
        var radius = Math.Min(25 * scale, size.Y * .45f + 2 * scale);
        radius = Math.Min(radius, Math.Min(size.X, size.Y) * .5f) - inset;
        if (radius <= 0) return 0;
        var near = inset + radius;
        var far = size - new Vector2(near);
        var flat = far - new Vector2(near);
        var arc = radius * MathF.PI * .5f;
        var half = flat.X + flat.Y + 2 * arc;
        var period = enabled ? ActivePeriod : IdlePeriod;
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
