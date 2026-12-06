using System.Numerics;

namespace XaiverRotation.Engine;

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

    // The expanded cross hotbar shows one half of a 16-slot cross set.
    public static int ResolveSlotIndex(int visibleIndex, bool expanded, bool rightHalf, int slotCount)
    {
        if (visibleIndex < 0 || visibleIndex >= (expanded ? 8 : 16)) return -1;
        var slotIndex = visibleIndex + (expanded && rightHalf ? 8 : 0);
        return slotIndex < slotCount ? slotIndex : -1;
    }

    public readonly record struct GlassPalette(uint Tint, uint InnerRim, uint Sheen);

    public static GlassPalette GlassColors(uint abgr)
    {
        var color = SafeColor(abgr);
        var alpha = color >> 24;
        return new(WithAlpha(color, alpha * 54 / 100),
            WithAlpha(Lighten(color, 24), alpha * 43 / 100),
            WithAlpha(Lighten(color, 62), alpha * 78 / 100));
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
