using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Geometry for the expanded three-row and compact one-row floating panel; visual pills may be shorter than their input hit areas.</summary>
public readonly record struct XaiverFloatingLayout(
    float Scale, float Gap, float HeaderHeight, float RailHeight, float EdgeClearance, float CompactIconWidth,
    Vector2 Minimum, Vector2 Maximum, Vector2 Default)
{
    public static XaiverFloatingLayout Measure(bool collapsed, float scale, float paddingX, float paddingY,
        float headerHeight, float segmentHeight, float minimumHit)
    {
        scale = float.IsFinite(scale) ? Math.Clamp(scale, .5f, 3f) : 1;
        var gap = (collapsed ? 3 : 5) * scale;
        // Keep desktop click targets at least 32 px high at 1x. A theme's general-purpose
        // touch metrics no longer enlarge this floating panel's controls to 44+ px.
        var touchHeight = Math.Clamp(minimumHit * .82f, 32, 36);
        var header = Math.Max(Math.Clamp(headerHeight, 32, 36), touchHeight) * scale;
        var segments = Math.Max(Math.Clamp(segmentHeight, 32, 36), touchHeight) * scale;
        var edge = 3 * scale;
        var minWidth = (collapsed ? 282 : 278) * scale + 2 * paddingX;
        if (collapsed)
            header = segments = Math.Max(header, segments);
        var minHeight = 2 * paddingY + 2 * edge + header + (collapsed ? 0 : 2 * (segments + gap));
        var min = new Vector2(minWidth, minHeight);
        // Old saved/imGui.ini heights are clamped into a tight resizable band.
        var max = new Vector2(Math.Max(720 * scale, minWidth), minHeight + (collapsed ? 0 : 14 * scale));
        var initial = new Vector2(Math.Max(minWidth, (collapsed ? 316 : 320) * scale), minHeight);
        return new(scale, gap, header, segments, edge, 36 * scale, min, max, initial);
    }

    public float ActionWidth => 29 * Scale;
    public float CompactUtilityGlyphScale => Scale * .76f;
    /// <summary>At the default width, commands occupy the rightmost 36% of the row.</summary>
    public (float BrandWidth, float CommandWidth) ExpandedHeader(float available)
    {
        var command = Math.Clamp(available * .36f / 3, 32 * Scale, 50 * Scale);
        return (Math.Max(1, available - 3 * command - Gap), command);
    }

    public float ExpandedCommandInset => 2 * Scale;
    public float ExpandedArtworkSide => Math.Min(32 * Scale, HeaderHeight - 2 * ExpandedCommandInset);

    public float ModeRailInset => 3 * Scale;

    public float AvailableCompactRailWidth(float available) =>
        Math.Max(1, available - CompactIconWidth - 2 * ActionWidth - 3 * Gap);

    public float ContentTopInset(float windowHeight) =>
        EdgeClearance + Math.Clamp(windowHeight - Minimum.Y, 0, Maximum.Y - Minimum.Y) * .5f;

    public float AreaRailTop(float headerBottom) => headerBottom + Gap;

    public float RailTop(float headerBottom) => AreaRailTop(headerBottom) + RailHeight + Gap;

    public Vector2 Clamp(Vector2 size) => Vector2.Clamp(
        new(float.IsFinite(size.X) && size.X > 0 ? size.X : Default.X,
            float.IsFinite(size.Y) && size.Y > 0 ? size.Y : Default.Y), Minimum, Maximum);
}

/// <summary>Keeps the grab offset independently of widget hover or focus after a valid press.</summary>
public struct XaiverFloatingDrag
{
    private Vector2? offset;
    private Vector2 initialMouse;
    public bool WasDragged { get; private set; }

    public void Begin(Vector2 mouse, Vector2 window, bool locked)
    {
        initialMouse = mouse;
        WasDragged = false;
        offset = !locked && IsFinite(mouse) && IsFinite(window) ? mouse - window : null;
    }

    public Vector2? Update(Vector2 mouse, bool held, bool locked)
    {
        if (!held || locked)
        {
            offset = null;
            return null;
        }
        if (offset is not { } anchor || !IsFinite(mouse)) return null;
        if (!WasDragged)
        {
            if (Vector2.DistanceSquared(initialMouse, mouse) < 16) return null;
            WasDragged = true;
        }
        return mouse - anchor;
    }

    private static bool IsFinite(Vector2 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && Math.Abs(value.X) < 1e8f && Math.Abs(value.Y) < 1e8f;
}
