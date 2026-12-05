using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverFloatingLayoutTests
{
    public static void Run()
    {
        var compact = XaiverFloatingLayout.Measure(true, 1, 10, 10, 26, 34, 44);
        var compactScaled = XaiverFloatingLayout.Measure(true, 1.5f, 15, 15, 26, 34, 44);
        var open = XaiverFloatingLayout.Measure(false, 1, 10, 10, 26, 34, 44);
        var scaled = XaiverFloatingLayout.Measure(false, 1.5f, 15, 15, 26, 34, 44);
        if (open.Minimum.Y is < 130 or > 145 || open.HeaderHeight is < 32 or > 36 ||
            open.Default.Y != open.Minimum.Y || open.Default.X >= 345 ||
            compact.Minimum.Y is < 58 or > 63 || compact.Maximum.Y != compact.Minimum.Y || compact.Default.X >= 350 ||
            compact.Maximum.Y >= open.Minimum.Y || compact.HeaderHeight < 32 || compact.ActionWidth < 28 ||
            compact.CompactUtilityGlyphScale >= .8f ||
            MathF.Abs(scaled.Minimum.Y - open.Minimum.Y * 1.5f) > .01f)
            throw new Exception("The floating panel must fit all three expanded rows and the compact row, including invisible hit height and DPI.");

        var (brand, command) = open.ExpandedHeader(300);
        var (wider, wideCommand) = open.ExpandedHeader(480);
        var (scaledBrand, scaledCommand) = scaled.ExpandedHeader(450);
        var compactAvailable = compact.Minimum.X - 20;
        var compactRail = compact.AvailableCompactRailWidth(compactAvailable);
        var compactRailScaled = compactScaled.AvailableCompactRailWidth(compactScaled.Minimum.X - 30);
        var compactOccupied = compactRail + compact.CompactIconWidth + 2 * compact.ActionWidth + 3 * compact.Gap;
        if (brand < 168 || wider <= brand || wideCommand < command ||
            MathF.Abs(brand + 3 * command + open.Gap - 300) > .01f ||
            MathF.Abs(3 * command / 300 - .36f) > .01f ||
            MathF.Abs(scaledBrand - brand * 1.5f) > .01f ||
            MathF.Abs(scaledCommand - command * 1.5f) > .01f ||
            open.ExpandedArtworkSide <= 28 || open.ExpandedArtworkSide + 2 * open.ExpandedCommandInset > open.HeaderHeight ||
            open.RailHeight is < 32 or > 36 ||
            compactRail < 170 || compactOccupied != compactAvailable ||
            MathF.Abs(compactRailScaled - 1.5f * compactRail) > .01f ||
            MathF.Abs(compactScaled.ActionWidth - 1.5f * compact.ActionWidth) > .01f ||
            compact.RailHeight != compact.HeaderHeight)
            throw new Exception("The title and joined command group, and the compact one-row controls, must fit at minimum size and high DPI.");

        const float padding = 10;
        var layoutHeight = open.Minimum.Y;
        var resizedHeight = layoutHeight + 12;
        var headerBottom = padding + open.ContentTopInset(layoutHeight) + open.HeaderHeight;
        var headerBottomResized = padding + open.ContentTopInset(resizedHeight) + open.HeaderHeight;
        var areaRailAtMinimum = open.AreaRailTop(headerBottom);
        var railAtMinimum = open.RailTop(headerBottom);
        var railWhenResized = open.RailTop(headerBottomResized);
        if (areaRailAtMinimum != headerBottom + open.Gap ||
            railAtMinimum != areaRailAtMinimum + open.RailHeight + open.Gap ||
            railAtMinimum + open.RailHeight + open.EdgeClearance + padding > layoutHeight ||
            railWhenResized - headerBottomResized != open.RailHeight + 2 * open.Gap ||
            railWhenResized - railAtMinimum != 6 ||
            resizedHeight - railWhenResized - open.RailHeight != padding + open.ContentTopInset(resizedHeight))
            throw new Exception("Resize must center the existing three-row group, not create excess space before the rail.");

        if (open.Clamp(new Vector2(510, layoutHeight + 10)) != new Vector2(510, layoutHeight + 10) ||
            open.Clamp(new Vector2(510, 180)) != new Vector2(510, open.Maximum.Y) ||
            open.Clamp(new Vector2(250, 105)) != open.Minimum ||
            open.Clamp(new Vector2(float.NaN, 0)) != open.Default)
            throw new Exception("The window must keep a valid saved size and width while trimming older oversized heights.");

        var drag = new XaiverFloatingDrag();
        var grab = new Vector2(125, 170);
        var window = new Vector2(100, 140);
        if (drag.Update(grab, held: true, locked: false) is not null)
            throw new Exception("An arbitrary press must not initiate floating-window dragging.");
        drag.Begin(grab, window, locked: false);
        if (drag.Update(grab + new Vector2(1), held: true, locked: false) is not null || drag.WasDragged ||
            drag.Update(new Vector2(480, 530), held: true, locked: false) != new Vector2(455, 500) || !drag.WasDragged ||
            drag.Update(new Vector2(float.NegativeInfinity), held: true, locked: false) is not null ||
            drag.Update(grab, held: false, locked: false) is not null || !drag.WasDragged ||
            drag.Update(grab, held: true, locked: false) is not null)
            throw new Exception("Header drag must preserve its grab offset outside the item and end on release.");
        drag.Begin(grab, window, locked: false);
        if (drag.WasDragged || drag.Update(grab, held: true, locked: true) is not null ||
            drag.Update(grab, held: true, locked: false) is not null)
            throw new Exception("Locking during a drag must cancel the active capture.");
        drag.Begin(grab, window, locked: true);
        if (drag.Update(grab, held: true, locked: false) is not null)
            throw new Exception("A press while locked cannot move the floating window later.");
    }
}
