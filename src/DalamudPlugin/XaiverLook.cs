using System;

namespace Xaiver.Dalamud;

/// <summary>Xaiver UI palette only. Packed values are converted to ImGui's ABGR ordering.</summary>
internal readonly record struct XaiverColor(float R, float G, float B, float A = 1)
{
    public static XaiverColor White => new(1, 1, 1);
    public static XaiverColor Black => new(0, 0, 0);
    public static XaiverColor FromHex(uint rgb) =>
        new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

    public XaiverColor WithAlpha(float alpha) => this with { A = Math.Clamp(alpha, 0, 1) };

    public uint ToAbgr() => Channel(R) | Channel(G) << 8 | Channel(B) << 16 | Channel(A) << 24;

    private static uint Channel(float unit) => (uint)MathF.Round(Math.Clamp(unit, 0, 1) * 255);

    public static XaiverColor Lerp(XaiverColor start, XaiverColor end, float amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return new(start.R + (end.R - start.R) * t, start.G + (end.G - start.G) * t,
            start.B + (end.B - start.B) * t, start.A + (end.A - start.A) * t);
    }

    public static float ContrastRatio(XaiverColor a, XaiverColor b)
    {
        static float Linear(float x) => x <= .04045f ? x / 12.92f : MathF.Pow((x + .055f) / 1.055f, 2.4f);
        static float Luminance(XaiverColor c) => .2126f * Linear(c.R) + .7152f * Linear(c.G) + .0722f * Linear(c.B);
        var x = Luminance(a);
        var y = Luminance(b);
        return (Math.Max(x, y) + .05f) / (Math.Min(x, y) + .05f);
    }
}

internal sealed record XaiverLook(
    string Name, bool IsLight, XaiverColor Background, XaiverColor SecondaryBackground,
    XaiverColor TertiaryBackground, XaiverColor Label, XaiverColor SecondaryLabel,
    XaiverColor Fill, XaiverColor Separator, XaiverColor Accent, XaiverColor OnAccent)
{
    internal bool IsMetallic { get; init; }
    // Preserve the exact published swatch, but render stronger secondary ink when light chrome needs it.
    internal XaiverColor SecondaryInk => !IsMetallic ||
        Math.Min(XaiverColor.ContrastRatio(SecondaryLabel, Background),
            Math.Min(XaiverColor.ContrastRatio(SecondaryLabel, SecondaryBackground),
                XaiverColor.ContrastRatio(SecondaryLabel, TertiaryBackground))) >= 4.5f &&
        (AppearanceCatalog.TechnologyTrim(AppearanceCatalog.FamilyOf(Name)) == 0 ||
            XaiverColor.ContrastRatio(SecondaryLabel, XaiverSurfaceStyle.Composite(
                Background, IsLight ? XaiverColor.Black : XaiverColor.White, .94f)) >= 4.55f)
        ? SecondaryLabel : Label;
    public float RadiusMedium => IsMetallic ? 15f : 11f;
    public float ControlHeightSmall => 27f;
    public float ControlHeight => 33f;
    public float MinHit => 24f;
}


/// <summary>Resolve queue colors from the same live palette as the surrounding windows.</summary>
internal readonly record struct XaiverQueuePalette(
    XaiverColor CardFill, XaiverColor Border, XaiverColor TileFill, XaiverColor CardText,
    XaiverColor CardCaption, XaiverColor Label, XaiverColor Value, XaiverColor Attention, XaiverColor UsedSlot)
{
    internal static XaiverQueuePalette Resolve(XaiverLook look, float opacity)
    {
        var fill = Math.Clamp(opacity, .90f, 1f);
        var card = look.SecondaryBackground.WithAlpha(fill);
        var tile = look.TertiaryBackground.WithAlpha(1f);
        bool CardReadable(XaiverColor ink) =>
            XaiverColor.ContrastRatio(ink, XaiverSurfaceStyle.Composite(card, XaiverColor.Black, card.A)) >= 4.5f &&
            XaiverColor.ContrastRatio(ink, XaiverSurfaceStyle.Composite(card, XaiverColor.White, card.A)) >= 4.5f;
        bool TileReadable(XaiverColor ink) => XaiverColor.ContrastRatio(ink, tile) >= 4.5f;
        if (!CardReadable(XaiverColor.Black) && !CardReadable(XaiverColor.White))
            card = card.WithAlpha(1f);
        var cardText = CardReadable(look.Label) ? look.Label : CardReadable(XaiverColor.Black) ? XaiverColor.Black : XaiverColor.White;
        var value = TileReadable(look.Label) ? look.Label : TileReadable(XaiverColor.Black) ? XaiverColor.Black : XaiverColor.White;
        return new(card, look.Separator, tile, cardText, CardReadable(look.SecondaryLabel) ? look.SecondaryLabel : cardText,
            TileReadable(look.SecondaryLabel) ? look.SecondaryLabel : value, value,
            TileReadable(look.Accent) ? look.Accent : value, XaiverColor.Lerp(tile, look.Accent, .46f));
    }
}
