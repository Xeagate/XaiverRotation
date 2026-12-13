using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTrainingHintTests
{
    internal static void Run()
    {
        // Actual shared/own clocks, in seconds. Only project to an already existing slot.
        static bool Fits(float elapsed, bool weave = false, float animationLock = .5f,
            float sharedElapsed = 1, int charges = 1, float interval = 0, float ownTotal = 40) =>
            XaiverHotbarTeachingPolicy.OwnRecastFitsSlot(weave, 2.5f, sharedElapsed,
                animationLock, ownTotal, elapsed, charges, interval);

        if (!Fits(38.5f) || Fits(38.49f) || Fits(39.5f, sharedElapsed: 2.25f) ||
            Fits(39.9f, animationLock: .6f, sharedElapsed: 2) ||
            !Fits(39.5f, weave: true) || Fits(39.49f, weave: true) ||
            Fits(39.9f, weave: true, animationLock: 0) ||
            Fits(39.9f, weave: true, sharedElapsed: 1.3f) ||
            Fits(39.9f, weave: true, animationLock: 1.1f, sharedElapsed: 0))
            throw new Exception("Never forecast a tool after the shared slot or an ability past a legal unlock.");

        if (!Fits(19f, charges: 2, interval: 20) || Fits(18f, charges: 2, interval: 20) ||
            Fits(20.5f, charges: 2, interval: 20) || Fits(19f, charges: 2, interval: 19.5f) ||
            Fits(39.9f, charges: 0) || Fits(40) || Fits(-1) || Fits(float.NaN) ||
            Fits(39.9f, sharedElapsed: float.NaN) || Fits(39.9f, sharedElapsed: 2.5f) ||
            Fits(39.9f, animationLock: float.PositiveInfinity) ||
            XaiverHotbarTeachingPolicy.OwnRecastFitsSlot(false, 5, 1, 0, 40, 39, 1, 0))
            throw new Exception("Require coherent native recast/charge clocks and a bounded shared slot.");

        const uint iaijutsu = XaiverHotbarTeachingPolicy.SamuraiIaijutsuRoot;
        bool Snow(uint hint, bool action, uint command, uint apparent, uint morph) =>
            XaiverHotbarTeachingPolicy.MatchesSamuraiSnowMoonFlower(hint, action, command, apparent, morph);
        if (!Snow(7487, true, iaijutsu, iaijutsu, 7487) ||
            !Snow(36966, true, iaijutsu, 0, 36966) ||
            !Snow(36966, true, iaijutsu, 7487, 36966) ||
            Snow(7487, true, iaijutsu, iaijutsu, 36966) ||
            Snow(36966, true, 16483, iaijutsu, 36966) ||
            Snow(36966, true, iaijutsu, 25781, 36966) ||
            Snow(36966, false, iaijutsu, iaijutsu, 36966) ||
            Snow(36968, true, iaijutsu, iaijutsu, 36968))
            throw new Exception("Snow Moon Flower must highlight only the real Iaijutsu button and its exact native morph.");


        if (!XaiverHotbarTeachingPolicy.CanDraw(true, true, true, false, 22, 22) ||
            XaiverHotbarTeachingPolicy.CanDraw(false, true, true, false, 22, 22) ||
            XaiverHotbarTeachingPolicy.CanDraw(true, true, true, true, 22, 22) ||
            XaiverHotbarTeachingPolicy.CanDraw(true, true, true, false, 22, 39) ||
            XaiverHotbarTeachingPolicy.CanDraw(true, true, false, false, 22, 22) ||
            !XaiverHotbarTeachingPolicy.MatchesAction(25772, true, 88, 25772) ||
            XaiverHotbarTeachingPolicy.MatchesAction(88, true, 88, 25772) ||
            XaiverHotbarTeachingPolicy.MatchesAction(25772, false, 88, 25772) ||
            !XaiverHotbarTeachingPolicy.MatchesAction(9, true, 9, 0) ||
            XaiverHotbarTeachingPolicy.MatchesAction(0, true, 0, 0) ||
            XaiverHotbarTeachingPolicy.SafeColor(0x0000ff00) != 0x4000ff00 ||
            XaiverHotbarTeachingPolicy.SafeColor(XaiverHotbarTeachingPolicy.DefaultColor) != XaiverHotbarTeachingPolicy.DefaultColor)
            throw new Exception("Only a fresh eligible native skill may highlight; respect upgrades, PvE context, and visible custom color.");

        if (!XaiverHotbarTeachingPolicy.CanDraw(true, true, false, false, 31, 31, hasPreviewTarget: true) ||
            XaiverHotbarTeachingPolicy.CanDraw(true, true, false, true, 31, 31, hasPreviewTarget: true) ||
            XaiverHotbarTeachingPolicy.CanDraw(true, false, false, false, 31, 31, hasPreviewTarget: true))
            throw new Exception("Only valid PvE previews with a plan may highlight before combat.");

        (uint Hint, uint Assigned)[] paladinMorphs =
        [
            (25748, 16459), (25749, 16459), (25750, 16459),
            (36918, 16460), (36919, 16460), (36922, 36921), (36922, 7383),
            (7383, 36921), (36921, 7383), (3539, 21), (21, 3539), (25747, 29), (29, 25747),
        ];
        foreach (var (actionHint, assigned) in paladinMorphs)
            if (!XaiverHotbarTeachingPolicy.MatchesPaladinHint(actionHint, true, assigned, assigned, assigned) ||
                XaiverHotbarTeachingPolicy.MatchesPaladinHint(actionHint, false, assigned, assigned, assigned) ||
                XaiverHotbarTeachingPolicy.MatchesPaladinHint(actionHint, true, 7384, actionHint, actionHint))
                throw new Exception("Paladin hints follow only the verified action family when the hotbar morph is late.");
        if (!XaiverHotbarTeachingPolicy.MatchesPaladinHint(7384, true, 7384, 0, 0) ||
            XaiverHotbarTeachingPolicy.MatchesPaladinHint(7384, true, 0, 7384, 7384) ||
            XaiverHotbarTeachingPolicy.MatchesPaladinHint(0, true, 16460, 16460, 16460))
            throw new Exception("An assigned spell may recover a late icon read; empty hints and empty slots never light.");

        var frameMin = new Vector2(100, 200);
        var frameMax = frameMin + new Vector2(44, 36);
        if (!XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, frameMax, out var border) ||
            border.Width != 2.5f * 2.5f ||
            border.Min - new Vector2(border.Width / 2) != frameMin ||
            border.Max + new Vector2(border.Width / 2) != frameMax ||
            XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, new Vector2(float.NaN, 240), out _) ||
            !XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, frameMin + new Vector2(8), out var tiny) ||
            tiny.Width >= border.Width)
            throw new Exception("Teaching strokes should fit inside the native outer bounds, including reduced HUD scale.");

        if (!XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, frameMax, out var narrow, 1f) ||
            !XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, frameMax, out var thick, 9f) ||
            !XaiverHotbarTeachingPolicy.TryFitBorder(frameMin, frameMax, out var fallback, float.NaN) ||
            narrow.Width != 2.5f || thick.Width != 9f || fallback.Width != border.Width ||
            XaiverHotbarTeachingPolicy.NormalizeBorderMultiplier(9f) != 4f)
            throw new Exception("Thickness must be adjustable, clamp to safe geometry, and default to 2.5×.");

        var glass = XaiverHotbarTeachingPolicy.GlassColors(0xff112244);
        var transparentGlass = XaiverHotbarTeachingPolicy.GlassColors(0x80112244);
        if ((glass.Tint & 0xffffff) != 0x112244 || glass.Tint >> 24 is <= 0 or >= 255 ||
            glass.InnerRim >> 24 >= glass.Tint >> 24 || glass.Sheen >> 24 <= glass.Tint >> 24 ||
            transparentGlass.Tint >> 24 >= glass.Tint >> 24)
            throw new Exception("Keep the user's tint and opacity while layering translucent glass highlights.");

        const uint tint = 0x80112244;
        if (XaiverHotbarTeachingPolicy.EffectColors(tint, false, XaiverTeachingEffect.Spectrum, 1000) != new XaiverHotbarTeachingPolicy.GlassPalette(tint, 0, 0) ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, (XaiverTeachingEffect)999, 0) != transparentGlass ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Neon, 0) == transparentGlass ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Gold, 0) == transparentGlass ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Breath, 0) != transparentGlass ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Breath, 1175) != transparentGlass ||
            XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Spectrum, 0) ==
                XaiverHotbarTeachingPolicy.EffectColors(tint, true, XaiverTeachingEffect.Spectrum, 1600))
            throw new Exception("Teaching effects must honor the separate off switch, preserve a legible outline, and animate smoothly.");

        var clock = new XaiverHotbarTeachingPolicy.BreathClock();
        if (clock.Update(2265, 1000) != 0 || clock.Update(2265, 1530) != 530 ||
            clock.Update(3566, 1540) != 0 || clock.Update(0, 1600) != 0 ||
            clock.Update(3566, 1620) != 0 || clock.Update(3566, 1619) != 0)
            throw new Exception("New recommendations and cleared hints restart the halo, not repeated preview frames.");

        var arrival = XaiverHotbarTeachingPolicy.OuterBreath(tint, 0);
        var settled = XaiverHotbarTeachingPolicy.OuterBreath(tint, 420);
        var trough = XaiverHotbarTeachingPolicy.OuterBreath(tint, 2350);
        var peak = XaiverHotbarTeachingPolicy.OuterBreath(tint, 3525);
        if (arrival.Near >> 24 <= settled.Near >> 24 || peak.Near >> 24 <= trough.Near >> 24 ||
            trough.Outer >> 24 == 0 || peak.Outer >> 24 >= peak.Middle >> 24 ||
            peak.Middle >> 24 >= peak.Near >> 24 || peak.Spread <= trough.Spread ||
            XaiverHotbarTeachingPolicy.OuterBreath(tint, -1) != arrival)
            throw new Exception("The first glow fades into a smooth, visible, outward-softening breath.");

        foreach (var effect in Enum.GetValues<XaiverTeachingEffect>())
        {
            if (XaiverHotbarTeachingPolicy.OuterEffect(tint, false, effect, 1000, 2350) is not null)
                throw new Exception("Selecting a visual mode must not enable an otherwise disabled outer effect.");
            var active = XaiverHotbarTeachingPolicy.OuterEffect(tint, true, effect, 1000, 2350);
            if (effect == XaiverTeachingEffect.Glass ? active is not null : active is null || active.Value.Near >> 24 == 0)
                throw new Exception("The steady glass border and the exterior effects must be distinct.");
        }
        if (XaiverHotbarTeachingPolicy.OuterEffect(tint, true, XaiverTeachingEffect.Breath, 1000, 2350) ==
            XaiverHotbarTeachingPolicy.OuterEffect(tint, true, XaiverTeachingEffect.Breath, 1000, 3525) ||
            XaiverHotbarTeachingPolicy.OuterEffect(tint, true, XaiverTeachingEffect.Spectrum, 1000, 2350) ==
            XaiverHotbarTeachingPolicy.OuterEffect(tint, true, XaiverTeachingEffect.Spectrum, 2200, 2350))
            throw new Exception("Breathing changes opacity and Spectrum changes exterior color on the shared preview path.");

        foreach (var outline in new[] { false, true })
        foreach (var effects in new[] { false, true })
        {
            var layers = XaiverHotbarTeachingPolicy.Layers(tint, outline, effects, XaiverTeachingEffect.Spectrum, 1000);
            if (layers.Outline != (outline ? tint : 0u) ||
                (effects ? layers.Effects.Tint == 0 || layers.Effects.Sheen == 0 : layers.Effects != default))
                throw new Exception("All four toggle combinations must keep base outline and animation genuinely independent.");
            if (layers.Outline != XaiverHotbarTeachingPolicy.Layers(tint, outline, effects, XaiverTeachingEffect.Gold, 2200).Outline)
                throw new Exception("Switching effects mode or phase must never change a separate base outline.");
        }

        if (!XaiverActionCadence.WaitingForConfirmation(25, 24, 100) ||
            XaiverActionCadence.WaitingForConfirmation(25, 25, 64) ||
            XaiverActionCadence.WaitingForConfirmation(25, 24, 120) ||
            XaiverActionCadence.ProjectWeaveRemaining(2f, .5f) != 1.5f ||
            XaiverActionCadence.ProjectWeaveRemaining(.45f, .5f) != 0 ||
            !float.IsNaN(XaiverActionCadence.ProjectWeaveRemaining(2f, float.NaN)) ||
            !XaiverWeaveBudget.CanWeave(0, XaiverActionCadence.ProjectWeaveRemaining(2f, .5f), false) ||
            XaiverWeaveBudget.CanWeave(0, XaiverActionCadence.ProjectWeaveRemaining(1f, .4f), false))
            throw new Exception("Advance teachable weaves only after subtracting the current animation lock; bound native confirmations.");

        if (XaiverEncounterTiming.ReadTargetCast(.5f, 3f) != 2.5f ||
            XaiverEncounterTiming.ReadTargetCast(4f, 3f) is not null ||
            XaiverEncounterTiming.ReadCountdown(3f, 1000, 1500) != 2.5f ||
            XaiverEncounterTiming.ReadCountdown(float.MaxValue, 1000, 1500) is not null ||
            XaiverEncounterTiming.ReadCountdown(3f, 1000, 2201) is not null ||
            XaiverEncounterTiming.ReadCountdown(.1f, 1000, 1210) is not null ||
            XaiverEncounterTiming.ReadCountdown(3f, 2000, 1900) is not null)
            throw new Exception("Invalid, stale or elapsed native and optional BossMod timing must not be shown.");

        for (var index = 0; index < 16; index++)
        {
            var expandedLeft = XaiverHotbarTeachingPolicy.ResolveSlotIndex(index, true, false, 16);
            var expandedRight = XaiverHotbarTeachingPolicy.ResolveSlotIndex(index, true, true, 16);
            if (XaiverHotbarTeachingPolicy.ResolveSlotIndex(index, false, false, 16) != index ||
                expandedLeft != (index < 8 ? index : -1) ||
                expandedRight != (index < 8 ? index + 8 : -1))
                throw new Exception("Visible skill slots must use the correct half of the native cross set.");
        }

        if (XaiverHotbarTeachingPolicy.ResolveSlotIndex(-1, false, false, 16) != -1 ||
            XaiverHotbarTeachingPolicy.ResolveSlotIndex(16, false, false, 16) != -1 ||
            XaiverHotbarTeachingPolicy.ResolveSlotIndex(7, true, true, 15) != -1)
            throw new Exception("A stale visible index must not read past the native hotbar.");

        var hint = new XaiverTrainingHint();
        hint.BeginFrame();
        hint.Observe(0, "Invalid", 100);
        hint.Observe(9, "Fast Blade", 100);
        hint.Observe(15, "Riot Blade", 100);
        if (hint.Read(100)?.Row != 9 || hint.Read(99) is not null ||
            hint.Read(950)?.Name != "Fast Blade" || hint.Read(951) is not null)
            throw new Exception("Training hints must prefer the first admissible proposal and drop stale data.");
        hint.BeginFrame();
        hint.Observe(15, "Riot Blade", 200);
        if (hint.Read(200)?.Row != 15)
            throw new Exception("Training hint did not react to the next live frame.");
        hint.Clear();
        if (hint.Read(201) is not null)
            throw new Exception("Training hints survived session/target reset.");
    }
}
