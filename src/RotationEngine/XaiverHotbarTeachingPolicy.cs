using System.Numerics;

namespace XaiverRotation.Engine;

public enum XaiverTeachingEffect { Glass, Neon, Breath, Spectrum, Gold }

/// <summary>Filters advice and visible hotbar slots independently of the action sender.</summary>
public static class XaiverHotbarTeachingPolicy
{
    public const uint DefaultColor = 0xff48f46a;
    public const long HintAgeMilliseconds = 250;
    private const float OriginalBorderWidth = 2.5f;
    public const float DefaultBorderMultiplier = 2.5f;
    public const float MinimumBorderMultiplier = 1f;
    public const float MaximumBorderMultiplier = 4f;

    public static float NormalizeBorderMultiplier(float value) => float.IsFinite(value)
        ? Math.Clamp(value, MinimumBorderMultiplier, MaximumBorderMultiplier)
        : DefaultBorderMultiplier;

    public static bool CanDraw(bool enabled, bool hasPlan, bool inCombat, bool pvp, uint playerJob, uint runningJob,
        bool hasPreviewTarget = false) =>
        enabled && hasPlan && (inCombat || hasPreviewTarget) && !pvp && playerJob != 0 && playerJob == runningJob;

    // Real automatic/manual-target rotation owns the advice lane in combat. A
    // separate read-only probe may have different resource/sequence state; it
    // must never replace an authoritative missing or rejected live proposal.
    public static XaiverActionTraceEntry? ChooseRecommendation(bool controllerOwns,
        XaiverActionTraceEntry? live, XaiverActionTraceEntry? preview) =>
        live ?? (controllerOwns ? null : preview);

    // A manual/independent probe may briefly propose a starter while the
    // current combo continues. Restrict only the filler, not valid abilities.
    public static bool CanShowDragoonFallback(uint row, int level, bool comboActive, uint previous) =>
        row != 0 && (!comboActive || row is not (75 or 16479 or 86 or 25770) ||
            !(previous switch
            {
                75 or 16479 => level >= 4,
                78 or 36954 => level >= 26,
                87 or 36955 => level >= 50,
                84 or 25771 => level >= 56,
                88 or 25772 => level >= 58,
                3554 or 3556 => level >= 64,
                86 or 25770 => level >= 62,
                7397 => level >= 72,
                _ => false,
            }));

    public readonly record struct Border(Vector2 Min, Vector2 Max, float Radius, float Width);

    public static bool TryFitBorder(Vector2 min, Vector2 max, out Border border,
        float multiplier = DefaultBorderMultiplier)
    {
        border = default;
        var extent = max - min;
        if (!float.IsFinite(extent.X) || !float.IsFinite(extent.Y) ||
            extent.X is < 8 or > 240 || extent.Y is < 8 or > 240) return false;
        var edge = MathF.Min(extent.X, extent.Y);
        var width = MathF.Min(OriginalBorderWidth * NormalizeBorderMultiplier(multiplier), edge / 4);
        // The stroke is centred on the ImGui path; inset by half so its outside follows the game frame.
        var inset = new Vector2(width / 2);
        border = new(min + inset, max - inset, MathF.Max(0, edge / 10 - inset.X), width);
        return true;
    }

    public static bool MatchesAction(uint hint, bool isActionSlot, uint apparent, uint adjusted) =>
        isActionSlot && hint != 0 && hint == (adjusted != 0 ? adjusted : apparent);

    // Once the Paladin planner proves the PvE action, its assigned parent slot remains
    // reliable even if the displayed hotbar row has not caught up after a confirmed cast.
    public static bool MatchesPaladinHint(uint hint, bool isActionSlot, uint command, uint apparent, uint adjusted)
    {
        if (!isActionSlot || hint == 0 || command == 0) return false;
        if (command == hint) return true;
        return hint switch
        {
            16459 or 25748 or 25749 or 25750 => command == 16459, // Confiteor / blade combo
            16460 or 36918 or 36919 => command == 16460, // Atonement / Supplication / Sepulchre
            7383 or 36921 or 36922 => command is 7383 or 36921, // Requiescat / Imperator / Blade of Honor
            21 or 3539 => command is 21 or 3539, // Rage of Halone / Royal Authority (level sync)
            29 or 25747 => command is 29 or 25747, // Spirits Within / Expiacion (level sync)
            _ => MatchesAction(hint, true, apparent, adjusted),
        };
    }

    // Presses describe an action already accepted by the game, not a prediction. A Ninja
    // button can morph back (or to the next mudra) before the next Draw and repeated pulses.
    // Resolve only known aliases against its actual assigned command, not a different
    // button that now happens to expose the same adjusted ID.
    public static bool MatchesPress(uint accepted, bool isActionSlot, uint command, uint apparent, uint adjusted)
    {
        if (!isActionSlot || accepted == 0) return false;
        var root = accepted switch
        {
            18805 => 2259u, 18806 => 2261u, 18807 => 2263u, // Ten / Chi / Jin while chaining
            2265 or 2266 or 2267 or 2269 or 2270 or 2271 or 2272 or 16491 or 16492 => 2260u,
            3566 => 2246u, // Dream Within a Dream / Assassinate
            36957 => 2248u, 36958 => 2258u, // Dokumori / Mug; Kunai's Bane / Trick Attack
            25774 => 16493u, // Phantom Kamaitachi / Bunshin
            36959 => 7401u, 36960 => 7402u, 36961 => 7403u, // Proc follow-ups
            _ => XaiverNinjaTenChiJin.Slot(accepted),
        };
        return root != 0
            ? command == root || command == accepted
            : MatchesAction(accepted, true, apparent, adjusted);
    }

    public const uint SamuraiIaijutsuRoot = 7867;

    // The concrete three-Sen actions are not separately assigned to the hotbar.
    // Only accept the actual Iaijutsu command, and require its native morph to match the hint.
    public static bool MatchesSamuraiSnowMoonFlower(uint hint, bool isActionSlot, uint command,
        uint apparent, uint adjustedIaijutsu) =>
        isActionSlot && command == SamuraiIaijutsuRoot && hint is 7487 or 36966 &&
        hint == adjustedIaijutsu && apparent is 0 or SamuraiIaijutsuRoot or 7487 or 36966 or 7488 or 7489 or 36965;

    // The expanded cross hotbar shows one half of a 16-slot cross set.
    public static int ResolveSlotIndex(int visibleIndex, bool expanded, bool rightHalf, int slotCount)
    {
        if (visibleIndex < 0 || visibleIndex >= (expanded ? 8 : 16)) return -1;
        var slotIndex = visibleIndex + (expanded && rightHalf ? 8 : 0);
        return slotIndex < slotCount ? slotIndex : -1;
    }

    // Recommendation state is visual only. Repeated frames keep the same phase;
    // clearing the hint (or disabling the effect) makes the next hint light up afresh.
    public struct BreathClock
    {
        private uint row;
        private long started;

        public long Update(uint next, long now)
        {
            if (row != next || now < started)
            {
                row = next;
                started = now;
            }
            return row == 0 ? 0 : now - started;
        }
    }

    public readonly record struct BreathHalo(uint Near, uint Middle, uint Outer, float Spread);

    public static BreathHalo OuterBreath(uint abgr, long elapsed)
    {
        const float beatMilliseconds = 2350;
        const float settleMilliseconds = 420;
        var age = Math.Max(0L, elapsed);
        // Start bright, settle rather than strobe, then gently breathe.
        var start = MathF.Max(0, 1f - age / settleMilliseconds);
        var wave = .5f - .5f * MathF.Cos(MathF.Tau * (age % (long)beatMilliseconds) / beatMilliseconds);
        var level = MathF.Min(1f, .44f + .42f * wave + .52f * start * start);
        var color = SafeColor(abgr);
        var strength = (color >> 24) * level;
        return new(WithAlpha(Lighten(color, 30), (uint)(strength * .88f)),
            WithAlpha(Lighten(color, 20), (uint)(strength * .48f)),
            WithAlpha(color, (uint)(strength * .22f)), .62f + .60f * level);
    }

    public static BreathHalo? OuterEffect(uint abgr, bool enabled, XaiverTeachingEffect effect, long now, long elapsed)
    {
        if (!enabled) return null;
        var mode = NormalizeEffect(effect);
        if (mode == XaiverTeachingEffect.Breath) return OuterBreath(abgr, elapsed);
        var tint = EffectColors(abgr, true, mode, now).Tint;
        var alpha = SafeColor(abgr) >> 24;
        return mode switch
        {
            XaiverTeachingEffect.Glass => new BreathHalo(WithAlpha(Lighten(tint, 30), alpha * 46 / 100),
                WithAlpha(tint, alpha * 22 / 100), WithAlpha(tint, alpha * 10 / 100), .53f),
            XaiverTeachingEffect.Neon => new BreathHalo(WithAlpha(Lighten(tint, 48), alpha * 94 / 100),
                WithAlpha(tint, alpha * 52 / 100), WithAlpha(tint, alpha * 23 / 100), 1.02f),
            XaiverTeachingEffect.Spectrum => new BreathHalo(WithAlpha(Lighten(tint, 30), alpha * 88 / 100),
                WithAlpha(tint, alpha * 45 / 100), WithAlpha(tint, alpha * 18 / 100), .95f),
            _ => new BreathHalo(WithAlpha(Lighten(tint, 50), alpha * 85 / 100),
                WithAlpha(tint, alpha * 35 / 100), WithAlpha(tint, alpha * 12 / 100), .79f),
        };
    }

    public static float HaloSpacing(float iconEdge, float spread, XaiverTeachingEffect effect)
    {
        if (!float.IsFinite(iconEdge) || !float.IsFinite(spread) || iconEdge < 8 || iconEdge > 240) return 0;
        // Breath uses a visibly larger, proportionate diffuse glow. At a 75px icon
        // three concentric rings plus half their stroke extend roughly 9–12px.
        return NormalizeEffect(effect) == XaiverTeachingEffect.Breath
            ? Math.Clamp(iconEdge / 25f, .55f, 3.5f) * Math.Clamp(spread, .6f, 1.3f)
            : Math.Clamp(iconEdge / 34f, .55f, 1.6f) * Math.Clamp(spread, .5f, 1.3f);
    }

    public readonly record struct GlassPalette(uint Tint, uint InnerRim, uint Sheen);
    public readonly record struct HighlightLayers(uint Outline, GlassPalette Effects);

    public static HighlightLayers Layers(uint abgr, bool outline, bool effects, XaiverTeachingEffect effect, long now) =>
        new(outline ? SafeColor(abgr) : 0, effects ? EffectColors(abgr, true, effect, now) : default);


    public static GlassPalette GlassColors(uint abgr)
    {
        var color = SafeColor(abgr);
        var alpha = color >> 24;
        return new(WithAlpha(color, alpha * 87 / 100),
            WithAlpha(Lighten(color, 24), alpha * 68 / 100),
            WithAlpha(Lighten(color, 62), alpha * 98 / 100));
    }

    public static XaiverTeachingEffect NormalizeEffect(XaiverTeachingEffect effect) => effect switch
    {
        XaiverTeachingEffect.Glass or XaiverTeachingEffect.Neon or XaiverTeachingEffect.Breath or
            XaiverTeachingEffect.Spectrum or XaiverTeachingEffect.Gold => effect,
        _ => XaiverTeachingEffect.Glass,
    };

    public static GlassPalette EffectColors(uint abgr, bool enabled, XaiverTeachingEffect effect, long now)
    {
        var color = SafeColor(abgr);
        if (!enabled) return new(color, 0, 0); // Keep a plain configured outline, not a second teaching switch.
        var alpha = color >> 24;
        switch (NormalizeEffect(effect))
        {
            case XaiverTeachingEffect.Neon:
                return new(WithAlpha(color, alpha * 96 / 100), WithAlpha(Lighten(color, 50), alpha * 88 / 100),
                    WithAlpha(Lighten(color, 82), alpha));
            case XaiverTeachingEffect.Breath:
                return GlassColors(color); // The steady inner edge complements the separate outer halo.
            case XaiverTeachingEffect.Spectrum:
                return GlassColors(SpectrumEdge(color, now, 0));
            case XaiverTeachingEffect.Gold:
                return new(WithAlpha(0x0039bcff, alpha * 94 / 100), WithAlpha(0x008ee2ff, alpha * 79 / 100),
                    WithAlpha(0x00d6f8ff, alpha * 98 / 100));
            default:
                return GlassColors(color);
        }
    }

    // The effect has its own fitted geometry; a user's basic-outline setting never hides it.
    public readonly record struct EffectBorder(Vector2 Min, Vector2 Max, float Radius, float Width, float KeylineWidth);

    public static bool TryFitEffectBorder(Vector2 min, Vector2 max, XaiverTeachingEffect effect, out EffectBorder frame)
    {
        frame = default;
        if (!TryFitBorder(min, max, out _)) return false;
        var edge = MathF.Min(max.X - min.X, max.Y - min.Y);
        var (ratio, maximum) = NormalizeEffect(effect) switch
        {
            XaiverTeachingEffect.Glass => (.085f, 4.6f),
            XaiverTeachingEffect.Neon => (.115f, 6.2f),
            XaiverTeachingEffect.Breath => (.075f, 4.5f),
            XaiverTeachingEffect.Spectrum => (.095f, 5.0f),
            _ => (.090f, 4.8f),
        };
        var width = Math.Clamp(edge * ratio, .8f, maximum);
        var keyline = MathF.Min(width + 1.2f, edge * .24f);
        var inset = new Vector2(keyline * .5f);
        frame = new(min + inset, max - inset, MathF.Max(0, edge / 10 - inset.X), width, keyline);
        return true;
    }

    // A dark (for bright tints) or light (for dark tints) steady stroke separates
    // the colored line from light/dark icons without tinting the icon interior.
    public static uint ContrastKeyline(uint tint)
    {
        var brightness = .2126f * (tint & 0xFF) + .7152f * ((tint >> 8) & 0xFF) +
            .0722f * ((tint >> 16) & 0xFF);
        return WithAlpha(brightness > 127 ? 0x00110b08u : 0x00f9f5f0u, (tint >> 24) * 91 / 100);
    }

    // Four independent animations. Glass is intentionally the sole still style.
    // Each Neon corner receives one continuous wave per 3.6 seconds; there is no full-frame flash.
    public const int NeonCycleMilliseconds = 3600;
    public static float NeonCornerLevel(long now, int corner)
    {
        var wave = .5f + .5f * MathF.Cos(MathF.Tau * (Cycle(now, NeonCycleMilliseconds) - (corner & 3) * .25f));
        return .40f + .60f * wave * wave;
    }

    // Gold uses opposing horizontal glints, easing to a stop and reversing at both ends.
    // This is intentionally different from Spectrum's continuous perimeter travel.
    public const int GoldCycleMilliseconds = 5600;
    public static float GoldSweepPosition(long now) =>
        .5f - .5f * MathF.Cos(MathF.Tau * Cycle(now, GoldCycleMilliseconds));

    public static float GoldCornerLevel(long now, bool right, bool bottom)
    {
        var position = GoldSweepPosition(now);
        if (bottom) position = 1 - position;
        return .62f + .38f * (right ? position : 1 - position);
    }

    public static uint ScaleEffectAlpha(uint color, float level) =>
        WithAlpha(color, (uint)((color >> 24) * (float.IsFinite(level) ? Math.Clamp(level, 0, 1) : 1)));

    private static float Cycle(long now, int period) =>
        ((now % period + period) % period) / (float)period;

    public const int SpectrumCycleMilliseconds = 6500;
    public static float SpectrumCycle(long now) =>
        ((now % SpectrumCycleMilliseconds + SpectrumCycleMilliseconds) % SpectrumCycleMilliseconds) /
            (float)SpectrumCycleMilliseconds;

    public static uint SpectrumEdge(uint abgr, long now, int side)
    {
        var phase = MathF.Tau * (SpectrumCycle(now) + (side & 3) * .25f);
        uint Channel(float shift) => (uint)(160 + 95 * MathF.Sin(phase + shift));
        var color = Channel(0) | (Channel(MathF.Tau / 3) << 8) | (Channel(2 * MathF.Tau / 3) << 16);
        return WithAlpha(color, SafeColor(abgr) >> 24);
    }

    private static uint WithAlpha(uint color, uint alpha) => (color & 0x00ffffffu) | (alpha << 24);

    private static uint Lighten(uint color, uint white)
    {
        uint Channel(int shift)
        {
            var c = (color >> shift) & 0xffu;
            return c + (255 - c) * white / 100;
        }
        return Channel(0) | (Channel(8) << 8) | (Channel(16) << 16);
    }

    public static uint SafeColor(uint abgr) => (abgr & 0xff000000) < 0x40000000
        ? (abgr & 0x00ffffff) | 0x40000000 : abgr;
}
