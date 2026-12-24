using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverFloatingLayoutTests
{
    public static void Run()
    {
        var density = XaiverFloatingGlass.Density(XaiverFloatingGlass.DefaultDensityPercent);
        var panel = XaiverFloatingGlass.Panel(density);
        var idle = XaiverFloatingGlass.Control(density, .65f);
        var selected = XaiverFloatingGlass.Selection(density);
        if (Math.Abs(panel - .50f) > .001f ||
            XaiverFloatingGlass.CompositeAlpha(panel, idle) is < .60f or > .80f ||
            selected < .73f || selected <= idle ||
            XaiverFloatingGlass.MigratePreviousDefault(18) != 50 || XaiverFloatingGlass.MigratePreviousDefault(25) != 25 ||
            XaiverFloatingGlass.Panel(XaiverFloatingGlass.Density(-20)) != 0 ||
            XaiverFloatingGlass.Panel(XaiverFloatingGlass.Density(200)) != 1 ||
            XaiverFloatingGlass.Panel(float.NaN) != panel)
            throw new Exception("The small HUD default must preserve visible scenery without reducing selected controls or global UI opacity.");

        var modes = new XaiverFloatingControlState();
        foreach (var expected in new[] { XaiverFloatingMode.Auto, XaiverFloatingMode.Manual, XaiverFloatingMode.Off, XaiverFloatingMode.Auto })
        {
            modes.Select(XaiverFloatingControlState.NextMode(modes.Selected));
            if (modes.Selected != expected ||
                modes.Observe(false, false) != (expected == XaiverFloatingMode.Off
                    ? XaiverRotationPhase.Off : XaiverRotationPhase.WaitingForCombat))
                throw new Exception("Server bar mode cycling must wrap and work out of combat.");
        }

        var compact = XaiverFloatingLayout.Measure(true, 1, 10, 10, 26, 34, 44);
        var compactScaled = XaiverFloatingLayout.Measure(true, 1.5f, 15, 15, 26, 34, 44);
        var open = XaiverFloatingLayout.Measure(false, 1, 10, 10, 26, 34, 44);
        var auto = XaiverFloatingLayout.Measure(false, 1, 10, 10, 26, 34, 44, XaiverFloatingMode.Auto);
        var manual = XaiverFloatingLayout.Measure(false, 1, 10, 10, 26, 34, 44, XaiverFloatingMode.Manual);
        var compactManual = XaiverFloatingLayout.Measure(true, 1, 10, 10, 26, 34, 44, XaiverFloatingMode.Manual);
        var scaled = XaiverFloatingLayout.Measure(false, 1.5f, 15, 15, 26, 34, 44);
        var scaledManual = XaiverFloatingLayout.Measure(false, 1.5f, 15, 15, 26, 34, 44, XaiverFloatingMode.Manual);
        if (open.Minimum.Y is < 95 or > 106 || open.HeaderHeight is < 32 or > 36 ||
            manual.Minimum.Y is < 125 or > 134 || manual.Default.X != open.Default.X ||
            open != auto || compact != compactManual || !manual.ShowsAreaRail ||
            open.ShowsAreaRail || open.AreaRailHeight != 0 || compact.ShowsAreaRail ||
            open.Default.Y != open.Minimum.Y || open.Default.X >= 345 ||
            compact.Minimum.Y is < 58 or > 63 || compact.Maximum.Y != compact.Minimum.Y || compact.Default.X >= 350 ||
            compact.Maximum.Y >= open.Minimum.Y || compact.HeaderHeight < 32 || compact.ActionWidth < 28 ||
            compact.CompactUtilityGlyphScale >= .8f ||
            MathF.Abs(scaled.Minimum.Y - open.Minimum.Y * 1.5f) > .01f ||
            MathF.Abs(scaledManual.Minimum.Y - manual.Minimum.Y * 1.5f) > .51f)
            throw new Exception("The floating panel must fit all three expanded rows and the compact row, including invisible hit height and DPI.");

        if (compact.CompactEntrySize.X != compact.Minimum.X || compact.CompactEntrySize.Y != compact.Default.Y ||
            compact.CompactEntrySize.X >= compact.Default.X || compact.CompactEntrySize != compactManual.CompactEntrySize ||
            Vector2.Distance(compactScaled.CompactEntrySize, compact.CompactEntrySize * 1.5f) > .01f)
            throw new Exception("Collapse must instantly fit the minimum width without changing compact height or depending on mode.");

        const float labelWidth = 100;
        var (brand, command) = open.ExpandedHeader(300, labelWidth);
        var (wider, wideCommand) = open.ExpandedHeader(480, labelWidth);
        var (largestBrand, largestCommand) = open.ExpandedHeader(700, labelWidth);
        var (minimumBrand, minimumCommand) = open.ExpandedHeader(open.Minimum.X - 20, labelWidth);
        var (longBrand, longCommand) = open.ExpandedHeader(open.Minimum.X - 20, 145f);
        var (scaledBrand, scaledCommand) = scaled.ExpandedHeader(450, 1.5f * labelWidth);
        var compactAvailable = compact.Minimum.X - 20;
        var compactRail = compact.AvailableCompactRailWidth(compactAvailable);
        var compactRailScaled = compactScaled.AvailableCompactRailWidth(compactScaled.Minimum.X - 30);
        var compactOccupied = compactRail + compact.CompactIconWidth + 2 * compact.ActionWidth + 3 * compact.Gap;
        var textBudget = open.ExpandedTextOffset + labelWidth + open.ExpandedTextEndPadding;
        if (brand < textBudget || brand - textBudget > 1 || wider <= brand || wideCommand <= command ||
            3 * command / 300 < .45f || 3 * largestCommand / 700 < .50f ||
            MathF.Abs(largestBrand + 3 * largestCommand + open.Gap - 700) > .01f ||
            minimumBrand < textBudget || minimumCommand < 32 ||
            longBrand < open.ExpandedTextOffset + 145 + open.ExpandedTextEndPadding || longCommand < 32 ||
            MathF.Abs(brand + 3 * command + open.Gap - 300) > .01f ||
            MathF.Abs(scaledBrand - brand * 1.5f) > .01f ||
            MathF.Abs(scaledCommand - command * 1.5f) > .01f ||
            open.ExpandedTextOffset - open.ExpandedArtworkSide < 16 ||
            open.ExpandedTextEndPadding < 8 ||
            open.ExpandedArtworkSide <= 28 || open.ExpandedArtworkSide + 2 * open.ExpandedCommandInset > open.HeaderHeight ||
            open.RailHeight is < 32 or > 36 ||
            compactRail < 170 || compactOccupied != compactAvailable ||
            compact.CompactArtworkSide <= Math.Min(27, compact.HeaderHeight - 8) ||
            compact.CompactArtworkSide > compact.CompactIconWidth - 2 ||
            compact.CompactArtworkSide > compact.HeaderHeight - 2 ||
            MathF.Abs(compactScaled.CompactArtworkSide - 1.5f * compact.CompactArtworkSide) > .01f ||
            MathF.Abs(compactRailScaled - 1.5f * compactRail) > .01f ||
            MathF.Abs(compactScaled.ActionWidth - 1.5f * compact.ActionWidth) > .01f ||
            compact.RailHeight != compact.HeaderHeight)
            throw new Exception("The title and joined command group, and the compact one-row controls, must fit at minimum size and high DPI.");

        const float padding = 10;
        var layoutHeight = manual.Minimum.Y;
        var resizedHeight = layoutHeight + 12;
        var localTop = padding + manual.ContentTopInset(layoutHeight);
        var headerTop = localTop;
        var headerBottom = headerTop + manual.HeaderHeight;
        var headerBottomResized = (padding + manual.ContentTopInset(resizedHeight)) + manual.HeaderHeight;
        var areaRailAtMinimum = manual.AreaRailTop(headerBottom);
        var startingAreaTop = manual.AreaRailTop(headerBottom, 0);
        var railAtMinimum = manual.RailTop(headerBottom);
        var railWhenResized = manual.RailTop(headerBottomResized);
        var (offset, width) = manual.CenteredAreaRail(300);
        if (open.RailTop(headerBottom) != headerBottom + open.Gap ||
            MathF.Abs(3 * manual.AreaRailHeight - 2 * manual.RailHeight) > .01f ||
            MathF.Abs(3 * manual.AreaRailInset - 2 * manual.ModeRailInset) > .01f ||
            MathF.Abs(width - 200) > .01f || MathF.Abs(offset - 50) > .01f ||
            startingAreaTop <= areaRailAtMinimum || startingAreaTop + manual.AreaRailHeight > railAtMinimum + .01f ||
            areaRailAtMinimum <= headerBottom || areaRailAtMinimum + manual.AreaRailHeight >= railAtMinimum ||
            MathF.Abs(railAtMinimum - headerBottom - manual.Gap - manual.AreaRailRise) > .01f ||
            MathF.Abs(railAtMinimum + manual.RailHeight + manual.EdgeClearance + padding - layoutHeight) > .01f ||
            MathF.Abs(railWhenResized - railAtMinimum - 6) > .01f ||
            MathF.Abs(resizedHeight - railWhenResized - manual.RailHeight - padding - manual.ContentTopInset(resizedHeight)) > .01f)
            throw new Exception("Resize must center and shrink the optional Manual rail without leaving a blank area outside Manual mode.");

        var savedBaseSize = new Vector2(510, open.Minimum.Y + 10);
        var resizedManual = new Vector2(510, manual.Minimum.Y + 10);
        if (Vector2.Distance(manual.RestoreExpandedSize(savedBaseSize), resizedManual) > .01f ||
            Vector2.Distance(manual.PersistExpandedSize(resizedManual), savedBaseSize) > .01f ||
            Vector2.Distance(open.RestoreExpandedSize(savedBaseSize), savedBaseSize) > .01f ||
            Vector2.Distance(manual.RestoreExpandedSize(new Vector2(510, 144)), new Vector2(510, manual.Minimum.Y)) > .01f ||
            Vector2.Distance(open.RestoreExpandedSize(new Vector2(510, 144)), new Vector2(510, open.Minimum.Y)) > .01f ||
            open.Clamp(new Vector2(250, 85)) != open.Minimum ||
            open.Clamp(new Vector2(float.NaN, 0)) != open.Default)
            throw new Exception("Changing modes must preserve one saved base size and avoid a gap from a legacy height.");

        var anchor = new Vector2(140, 270);
        var withArea = manual.WithAreaRise(anchor);
        var oldHeader = anchor.Y + padding + open.ContentTopInset(open.Minimum.Y);
        var newHeader = withArea.Y + headerTop;
        if (withArea.X != anchor.X || withArea.Y >= anchor.Y || manual.ToBasePosition(withArea) != anchor ||
            MathF.Abs(newHeader + manual.AreaRailRise - oldHeader) > .01f ||
            MathF.Abs(withArea.Y + railAtMinimum - (anchor.Y + open.RailTop(oldHeader - anchor.Y + open.HeaderHeight))) > .01f)
            throw new Exception("Manual must insert its row below the header and preserve the main mode rail screen position.");

        var nextPriority = XaiverTargetPriority.HighestHp;
        foreach (var (priority, label) in new[]
        {
            (XaiverTargetPriority.HighestHp, "Auto (High HP)"),
            (XaiverTargetPriority.LowestHp, "Auto (Low HP)"),
            (XaiverTargetPriority.HighestHpPercent, "Auto (High HP %)"),
            (XaiverTargetPriority.LowestHpPercent, "Auto (Low HP %)"),
        })
        {
            if (nextPriority != priority || XaiverFloatingTargetStatus.Label(priority) != label)
                throw new Exception("Each supported automatic target ranking needs an English label and a stable click order.");
            nextPriority = XaiverFloatingTargetStatus.Next(nextPriority);
        }
        if (nextPriority != XaiverTargetPriority.HighestHp ||
            XaiverFloatingTargetStatus.Next(XaiverTargetPriority.Manual) != XaiverTargetPriority.HighestHp)
            throw new Exception("The automatic target ranking click cycle must wrap and must never select Manual.");

        if (!XaiverAutoTargetPolicy.TryChange(XaiverAutoTargetOptions.All,
                XaiverTargetPriority.LowestHp, false, out var withoutLow) ||
            XaiverAutoTargetPolicy.Allows(withoutLow, XaiverTargetPriority.LowestHp) ||
            XaiverFloatingTargetStatus.Next(XaiverTargetPriority.HighestHp, withoutLow) != XaiverTargetPriority.HighestHpPercent ||
            XaiverAutoTargetPolicy.Effective(withoutLow, XaiverTargetPriority.LowestHp) != XaiverTargetPriority.HighestHpPercent ||
            XaiverAutoTargetPolicy.TryChange(XaiverAutoTargetOptions.LowHp,
                XaiverTargetPriority.LowestHp, false, out _) ||
            !XaiverAutoTargetPolicy.TryChange(withoutLow, XaiverTargetPriority.LowestHp, true, out var reenabled) ||
            reenabled != XaiverAutoTargetOptions.All)
            throw new Exception("Auto target choices must skip disabled rules, immediately fall back and retain at least one rule.");

        for (var mask = 1; mask <= (int)XaiverAutoTargetOptions.All; mask++)
        {
            var options = (XaiverAutoTargetOptions)mask;
            var first = XaiverAutoTargetPolicy.Effective(options, XaiverTargetPriority.Manual);
            var seen = new HashSet<XaiverTargetPriority>();
            var current = first;
            do
            {
                if (!seen.Add(current) || !XaiverAutoTargetPolicy.Allows(options, current))
                    throw new Exception("The click cycle visited a disabled or repeated target choice.");
                current = XaiverAutoTargetPolicy.Next(options, current);
            } while (current != first);
            if (seen.Count != System.Numerics.BitOperations.PopCount((uint)mask))
                throw new Exception("The click cycle must visit each enabled choice exactly once.");
        }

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
