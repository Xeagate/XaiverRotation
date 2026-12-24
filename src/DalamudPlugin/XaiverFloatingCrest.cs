using System;
using System.Collections.Generic;
using System.Numerics;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Passive rim art. Coordinates are in design pixels; the first stroke carries the accent.</summary>
internal static class XaiverFloatingCrest
{
    // All theme-follow styles share the same bounded crest renderer.
    private static readonly Dictionary<string, Vector2[][]> Paths = new(StringComparer.Ordinal)
    {
        [AppearanceCatalog.Amethyst] = [ // slim jewel and wings, in the shared 6px rim
            [new(-5, 0), new(0, -3), new(5, 0), new(0, 3), new(-5, 0)],
            [new(-26, 0), new(-15, 0), new(-10, -2), new(-6, 0)],
            [new(6, 0), new(10, -2), new(15, 0), new(26, 0)]],
        ["Abyssal Sapphire"] = [ // double swell
            [new(-24, 0), new(-14, 0), new(-7, -3), new(0, 0), new(7, 3), new(14, 0), new(24, 0)],
            [new(-16, 3), new(-9, 1), new(-4, 3)], [new(4, -3), new(9, -1), new(16, -3)]],
        ["Emerald Sanctuary"] = [ // laurel
            [new(-18, -3), new(-9, -3), new(0, 3), new(9, -3), new(18, -3), new(9, 2), new(0, 3), new(-9, 2), new(-18, -3)],
            [new(-30, 1), new(-21, 1), new(-17, 3)], [new(17, 3), new(21, 1), new(30, 1)]],
        ["Crimson Sovereign"] = [ // crown
            [new(-13, -2), new(-7, 1), new(0, -3), new(7, 1), new(13, -2), new(10, 3), new(-10, 3), new(-13, -2)],
            [new(-30, 0), new(-19, 0), new(-15, 3)], [new(15, 3), new(19, 0), new(30, 0)]],
        ["Lunar Frost"] = [ // ice star
            [new(-14, 0), new(-3, -1), new(0, -3), new(3, -1), new(14, 0), new(3, 1), new(0, 3), new(-3, 1), new(-14, 0)],
            [new(-22, -2), new(-19, 0), new(-22, 2)], [new(22, -2), new(19, 0), new(22, 2)]],
        ["Amber Eclipse"] = [ // sunset
            [new(-9, 2), new(-6, -2), new(0, -3), new(6, -2), new(9, 2)],
            [new(-26, 2), new(26, 2)], [new(-17, -2), new(-13, 0)], [new(13, 0), new(17, -2)]],
        ["Aurora Terminal"] = [ // circuit
            [new(-26, -2), new(-11, -2), new(-7, 2), new(7, 2), new(11, -2), new(26, -2)],
            [new(-5, -2), new(5, -2)], [new(-19, 2), new(-14, 2)], [new(14, 2), new(19, 2)]],
        ["Carbon Pulse"] = [
            [new(-24, 0), new(-7, 0), new(-3, -3), new(1, 3), new(5, -2), new(8, 0), new(24, 0)]],
        ["Quantum Violet"] = [ // paired rhombi
            [new(-16, 0), new(-8, -3), new(0, 0), new(8, 3), new(16, 0), new(8, -3), new(0, 0), new(-8, 3), new(-16, 0)],
            [new(-27, 2), new(-19, 2)], [new(19, -2), new(27, -2)]],
        ["Titanium Orbit"] = [
            [new(-13, 0), new(-7, -3), new(7, -3), new(13, 0), new(7, 3), new(-7, 3), new(-13, 0)],
            [new(-24, 3), new(24, -3)]],
        ["Neutral"] = [
            [new(-7, -1), new(7, -1)], [new(-19, 1), new(-11, 1)], [new(11, 1), new(19, 1)]],
        ["Aurora"] = [ // light curtain
            [new(-22, 2), new(-17, -2), new(-14, 2), new(-8, -3), new(-5, 2), new(5, -2), new(8, 3), new(14, -2), new(17, 2), new(22, -2)]],
        ["Eorzea"] = [ // open book
            [new(-19, -2), new(-9, -3), new(0, 1), new(9, -3), new(19, -2)],
            [new(-23, 1), new(-10, 0), new(0, 3), new(10, 0), new(23, 1)]],
        ["High contrast"] = [
            [new(-11, -3), new(-5, 0), new(-11, 3)], [new(11, -3), new(5, 0), new(11, 3)]],
    };

    internal static ReadOnlySpan<Vector2[]> For(string family) =>
        Paths.TryGetValue(family, out var strokes) ? strokes : ReadOnlySpan<Vector2[]>.Empty;

    // Account for both edges during resize. Omit the mark instead of drawing over a control.
    internal static (float Inset, float Unit, float Stroke) Fit(XaiverFloatingLayout layout,
        bool collapsed, Vector2 size, float contentTop)
    {
        var height = layout.HeaderHeight + (collapsed ? 0 : layout.Gap + layout.AreaRailRise + layout.RailHeight);
        var band = MathF.Min(contentTop, size.Y - contentTop - height);
        var scale = layout.Scale;
        var stroke = MathF.Max(1, scale * 1.15f);
        var fringe = 1 + stroke * .5f;
        var unit = MathF.Min(scale, (band - 2 * scale - 2 * fringe) / 6);
        if (!float.IsFinite(unit) || unit < .5f || !float.IsFinite(size.X) || size.X < 208 * scale)
            return default;
        return (MathF.Min(7 * scale, band - fringe - 3 * unit), unit, stroke);
    }
}
