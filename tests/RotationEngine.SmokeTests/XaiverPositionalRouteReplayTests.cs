using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverPositionalRouteReplayTests
{
    public static void Run()
    {
        if (!XaiverPositionalForecast.IsExactDragoonPositional(3554, 3554, true) ||
            !XaiverPositionalForecast.IsExactDragoonPositional(3556, 3556, true) ||
            !XaiverPositionalForecast.IsExactDragoonPositional(25772, 25772, true) ||
            XaiverPositionalForecast.IsExactDragoonPositional(3554, 36952, true) ||
            XaiverPositionalForecast.IsExactDragoonPositional(3556, 3554, true) ||
            XaiverPositionalForecast.IsExactDragoonPositional(3556, 3556, false))
            throw new Exception("Dragoon needs an exact ready positional on its expected root; a different lane or Drakesbane cannot override it.");

        if (XaiverPositionalForecast.DragoonPositionalParentRow(25772) != 88 ||
            XaiverPositionalForecast.DragoonPositionalParentRow(88) != 88 ||
            XaiverPositionalForecast.DragoonPositionalParentRow(3554) != 3554 ||
            XaiverPositionalForecast.DragoonPositionalParentRow(3556) != 3556)
            throw new Exception("Readiness and movement use identical Dragoon root and upgrade preferences.");

        // Replay both alternating single-target lanes, including the neutral
        // follow-up: a Drakesbane morph must never inherit a side or rear hint.
        var previous = new[] { "Heavens' Thrust", "Fang and Claw", "Chaotic Spring", "Wheeling Thrust", "Heavens' Thrust" };
        uint[] rows = [3554, 0, 3556, 0, 3554];
        XaiverPositionalNeed[] needs = [XaiverPositionalNeed.Flank, XaiverPositionalNeed.None,
            XaiverPositionalNeed.Rear, XaiverPositionalNeed.None, XaiverPositionalNeed.Flank];
        for (var i = 0; i < previous.Length; i++)
        {
            var next = XaiverPositionalForecast.DragoonCurrentPositional(100, previous[i], null);
            var row = XaiverPositionalForecast.DragoonPositionalRow(next);
            if (row != rows[i] || XaiverPositional.ForAction(next) != needs[i] ||
                XaiverPositionalForecast.IsDragoonClawOrWheel(row) != (row != 0))
                throw new Exception("Dragoon native lane must switch flank/rear and clear on the non-positional step.");
        }

        if (!XaiverBossModPositionalPolicy.IsSameOwnedRoute(77, "Rear", 77, "Rear") ||
            XaiverBossModPositionalPolicy.IsSameOwnedRoute(77, "Rear", 77, "Flank") ||
            XaiverBossModPositionalPolicy.IsSameOwnedRoute(77, "Flank", 77, "Rear") ||
            XaiverBossModPositionalPolicy.IsSameOwnedRoute(77, "Rear", 78, "Rear") ||
            XaiverBossModPositionalPolicy.IsSameOwnedRoute(0, null, 77, "Rear"))
            throw new Exception("A DRG flank/rear handoff must not reuse the previous side or target path.");

        // The Balance 7.5 base loop: first rear, another rear, then flank; the
        // neutral GCDs don't erase the next positional or become positionals.
        var timeline = new (string Prior, bool? Power, string Expected)[]
        {
            ("True Thrust", true, "Chaotic Spring"),
            ("Spiral Blow", null, "Chaotic Spring"),
            ("Chaotic Spring", null, "Wheeling Thrust"),
            ("Wheeling Thrust", null, "Fang and Claw"),
            ("Drakesbane", false, "Fang and Claw"),
            ("Raiden Thrust", false, "Fang and Claw"),
            ("Lance Barrage", false, "Fang and Claw"),
            ("Heavens' Thrust", null, "Fang and Claw"),
            ("Fang and Claw", null, "Chaotic Spring"),
            ("Drakesbane", true, "Chaotic Spring"),
        };
        foreach (var (prior, power, expected) in timeline)
            if (XaiverPositionalForecast.DragoonUpcomingPositional(100, prior, power, false) != expected)
                throw new Exception($"Dragoon view after {prior} must point to {expected}.");
        if (XaiverPositionalForecast.DragoonUpcomingPositional(100, "Fang and Claw", null, true) is not null ||
            XaiverPositionalForecast.DragoonUpcomingPositional(60, "Fang and Claw", null, false) is not null ||
            XaiverPositionalForecast.DragoonUpcomingPositional(100, "Drakesbane", null, false) is not null)
            throw new Exception("Dragoon forecast must not guess an AoE, synced, or unobserved route.");

        var rearAfterFlank = XaiverPositionalForecast.DragoonUpcomingPositional(100, "Fang and Claw", null, false);
        var flankAfterRear = XaiverPositionalForecast.DragoonUpcomingPositional(100, "Wheeling Thrust", null, false);
        if (XaiverPositionalForecast.DragoonMovementApproach(rearAfterFlank, true, false, true) != XaiverPositionalNeed.Rear ||
            XaiverPositionalForecast.DragoonMovementApproach(flankAfterRear, true, false, true) != XaiverPositionalNeed.Flank ||
            XaiverPositionalForecast.DragoonMovementApproach(flankAfterRear, false, false, true) != XaiverPositionalNeed.None ||
            XaiverPositionalForecast.DragoonMovementApproach(flankAfterRear, true, true, true) != XaiverPositionalNeed.None ||
            XaiverPositionalForecast.DragoonMovementApproach(rearAfterFlank, true, false, false) != XaiverPositionalNeed.None ||
            XaiverPositionalForecast.DragoonMovementApproach("Drakesbane", true, false, true) != XaiverPositionalNeed.None)
            throw new Exception("Dragon AI approach should match the next positional during neutral links, only for a permitted single-target route.");

        if (XaiverHotbarTeachingPolicy.CanShowDragoonFallback(75, 100, true, 3556) ||
            XaiverHotbarTeachingPolicy.CanShowDragoonFallback(16479, 100, true, 25771) ||
            XaiverHotbarTeachingPolicy.CanShowDragoonFallback(86, 100, true, 7397) ||
            !XaiverHotbarTeachingPolicy.CanShowDragoonFallback(36952, 100, true, 3556) ||
            !XaiverHotbarTeachingPolicy.CanShowDragoonFallback(16479, 100, true, 36952) ||
            !XaiverHotbarTeachingPolicy.CanShowDragoonFallback(75, 100, false, 3556) ||
            !XaiverHotbarTeachingPolicy.CanShowDragoonFallback(75, 50, true, 84))
            throw new Exception("Dragoon teaching must show valid fallbacks between live frames without guessing a combo reset.");

        var scope = new XaiverPositionalRouteScope(10, 20, 30);
        var route = new[] { Vector3.UnitX, Vector3.UnitX + Vector3.UnitZ };
        XaiverPositionalRouteProgress New() => new(scope, Vector3.Zero, route, 100);
        void Check(XaiverPositionalRouteState expected, XaiverPositionalRouteState actual)
        {
            if (expected != actual) throw new Exception($"Positional route replay: expected {expected}, got {actual}.");
        }

        var preview = New();
        Check(XaiverPositionalRouteState.Following, preview.Observe(scope, new(.5f, 0, 0), 200, true));
        Check(XaiverPositionalRouteState.Following, preview.Observe(scope, new(.9f, 0, 0), 400, true));
        if (preview.Next != 1) throw new Exception("Preview must only display the remaining route.");
        Check(XaiverPositionalRouteState.Following, preview.Observe(scope, new(1, 0, .5f), 1500, true));
        Check(XaiverPositionalRouteState.Arrived, preview.Observe(scope, route[1], 2000, true));

        var external = New();
        Check(XaiverPositionalRouteState.Following, external.Observe(scope, new(.4f, 0, 0), 800, true, providerNext: 0));
        Check(XaiverPositionalRouteState.Following, external.Observe(scope, new(1, 0, .35f), 1300, true, providerNext: 1));
        Check(XaiverPositionalRouteState.Arrived, external.Observe(scope, new(1, 0, .95f), 1900, true, providerNext: 1));

        var stall = New();
        Check(XaiverPositionalRouteState.Following, stall.Observe(scope, new(.11f, 0, 0), 850, true, providerNext: 0));
        Check(XaiverPositionalRouteState.Stalled, stall.Observe(scope, new(.10f, 0, 0), 950, true, providerNext: 0));
        Check(XaiverPositionalRouteState.Stalled, stall.Observe(scope, route[1], 960, true, providerNext: 1));
        var regression = New();
        Check(XaiverPositionalRouteState.Following, regression.Observe(scope, route[0], 400, true, providerNext: 1));
        Check(XaiverPositionalRouteState.OffRoute, regression.Observe(scope, route[0], 550, true, providerNext: 0));

        foreach (var changed in new[] { scope with { Territory = 11 }, scope with { Actor = 21 }, scope with { Target = 31 } })
            Check(XaiverPositionalRouteState.ScopeChanged, New().Observe(changed, route[0], 200, true, providerNext: 0));
        Check(XaiverPositionalRouteState.OffRoute, New().Observe(scope, Vector3.UnitZ, 200, true));
        Check(XaiverPositionalRouteState.Unsafe, New().Observe(scope, route[0], 200, false, providerNext: 0));
        Check(XaiverPositionalRouteState.Paused, New().Observe(scope, route[0], 200, true, manualOverride: true));
        Check(XaiverPositionalRouteState.Expired, New().Observe(scope, route[0], 3_101, true, providerNext: 0));
        Check(XaiverPositionalRouteState.Expired, New().Observe(scope, route[0], 6_101, true));
        Check(XaiverPositionalRouteState.Expired, New().Observe(scope, route[0], 99, true));
    }
}
