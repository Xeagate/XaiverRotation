using System;
using System.Collections.Generic;
using System.Linq;

namespace Xaiver.Dalamud;

internal sealed record AppearanceTheme(string Family, string Description);

internal static class AppearanceCatalog
{
    internal const string Amethyst = "Amethyst Gold";
    internal const int Day = 1;
    internal const int Night = 2;

    internal static IReadOnlyList<AppearanceTheme> Themes { get; } = Array.AsReadOnly<AppearanceTheme>(
    [
        new("Neutral", "石墨灰、銀白與低彩度的冷灰邊框。"),
        new(Amethyst, "深紫面板搭金色邊框，保留 Xaiver 的黑金招牌。"),
        new("Aurora", "深海藍綠面板搭薄荷亮色，日間轉為海玻璃。"),
        new("Eorzea", "暖棕與琥珀，日間像羊皮紙，夜間像皮革。"),
        new("High contrast", "深藍底搭亮黃提示；日間改為冷白底搭高對比鈷藍。"),
        new("NIGHT CITY", "消光石墨、舊金屬邊框與低亮度琥珀。"),
        new("GHOST PROTOCOL", "冷青軍用終端，藍綠細邊與灰青狀態燈。"),
        new("NEON SHADOW", "消光墨紫搭霧玫瑰，不使用霓虹發光。"),
        new("WASTELAND", "低彩度橄欖、灰苔與耐用軍綠面板。"),
        new("SILVER TERMINAL", "槍灰藍底、銀藍控制面板與冷灰分隔線。"),
    ]);

    private readonly record struct Palette(uint Background, uint Panel, uint Hover, uint Accent, uint Edge);

    // Base, raised panel, hover, accent and border are composed separately for each theme.
    private static readonly (string Family, Palette Dark, Palette Light)[] Palettes =
    [
        ("Neutral", new(0x181A1C, 0x292D30, 0x3D4449, 0xBAC8CC, 0x747C81),
            new(0xF0F1F2, 0xFFFFFF, 0xD8DDE1, 0x354D59, 0x71808A)),
        (Amethyst, new(0x21112A, 0x352046, 0x502B64, 0xDDA5FB, 0xD4AB62),
            new(0xF4E6F6, 0xFEF5FD, 0xE4C6EB, 0x6C2B91, 0x8E602D)),
        ("Aurora", new(0x082731, 0x0D3A45, 0x145665, 0x66E8D6, 0x438EA0),
            new(0xD9F5F1, 0xEDFFFB, 0xB6E5DC, 0x005E59, 0x478B86)),
        ("Eorzea", new(0x302114, 0x432E1E, 0x5C3B24, 0xF2B882, 0xB47749),
            new(0xF8E9CA, 0xFFF4DB, 0xECD0A6, 0x884522, 0x9A6B46)),
        ("High contrast", new(0x090E28, 0x111A3B, 0x203062, 0xFFF36A, 0x8797DA),
            new(0xF4F5FF, 0xFFFFFF, 0xCED6FF, 0x173FB5, 0x24468F)),
    ];

    // Approved Issue #63 night tokens. Day tones are derived separately for readability.
    private static readonly (string Family, uint Background, uint Panel, uint Edge, uint Accent, uint Text, uint Muted)[] TacticalPalettes =
    [
        ("NIGHT CITY",      0x191B1D, 0x262729, 0x625744, 0xC7A264, 0xE3DED5, 0xA6A09A),
        ("GHOST PROTOCOL",  0x141C20, 0x202C31, 0x405C64, 0x80BCC5, 0xDCE7E9, 0x92A5AD),
        ("NEON SHADOW",     0x201B23, 0x2C2630, 0x5D485B, 0xC28CA9, 0xE8DFE9, 0xAC9BAF),
        ("WASTELAND",       0x1C201D, 0x292E28, 0x555E49, 0xA7B58A, 0xE0E4D9, 0xA1A99A),
        ("SILVER TERMINAL", 0x1C2027, 0x2A3039, 0x525E70, 0xA0B5D0, 0xE2E8F1, 0x9DA8B8),
    ];

    internal static IReadOnlyList<XaiverLook> Looks { get; } = Array.AsReadOnly(Palettes
        .SelectMany(p => new[] { Create(p.Family, false, p.Dark), Create(p.Family, true, p.Light) })
        .Concat(TacticalPalettes.SelectMany(p => new[] { CreateTactical(p, false), CreateTactical(p, true) }))
        .ToArray());

    private static XaiverLook CreateTactical(
        (string Family, uint Background, uint Panel, uint Edge, uint Accent, uint Text, uint Muted) p, bool light)
    {
        var ng = XaiverColor.FromHex(p.Background);
        var np = XaiverColor.FromHex(p.Panel);
        var na = XaiverColor.FromHex(p.Accent);
        var ne = XaiverColor.FromHex(p.Edge);
        var background = light ? XaiverColor.Lerp(XaiverColor.FromHex(0xF8F8F7), np, .10f) : ng;
        var panel = light ? XaiverColor.Lerp(XaiverColor.White, ng, .06f) : np;
        var edge = light ? XaiverColor.Lerp(ne, XaiverColor.White, .20f) : ne;
        var accent = light ? XaiverColor.Lerp(na, XaiverColor.Black, .37f) : na;
        var text = XaiverColor.FromHex(light ? 0x202B33u : p.Text);
        var muted = XaiverColor.FromHex(light ? 0x44545Du : p.Muted);
        return new(p.Family + (light ? " Light" : ""), light, background, panel,
            XaiverColor.Lerp(panel, light ? na : accent, light ? .15f : .08f), text, muted, accent.WithAlpha(.16f),
            edge, accent, ContrastInk(accent)) { IsTactical = true };
    }

    private static XaiverLook Create(string family, bool light, Palette p)
    {
        var background = XaiverColor.FromHex(p.Background);
        var accent = XaiverColor.FromHex(p.Accent);
        var ink = light ? XaiverColor.FromHex(0x182132) : XaiverColor.FromHex(0xF5F0F7);
        return new(family + (light ? " Light" : ""), light, background, XaiverColor.FromHex(p.Panel),
            XaiverColor.FromHex(p.Hover), ink, XaiverColor.Lerp(ink, background, .17f), accent.WithAlpha(.26f),
            XaiverColor.FromHex(p.Edge).WithAlpha(.88f), accent, ContrastInk(accent));
    }

    private static XaiverColor ContrastInk(XaiverColor bg) =>
        XaiverColor.ContrastRatio(XaiverColor.White, bg) >= XaiverColor.ContrastRatio(XaiverColor.Black, bg)
            ? XaiverColor.White : XaiverColor.Black;

    internal static string FamilyOf(string name) =>
        name.EndsWith(" Light", StringComparison.OrdinalIgnoreCase) ? name[..^6] : name;

    internal static AppearanceTheme ThemeFor(string? saved)
    {
        var family = FamilyOf(Resolve(saved).Name);
        return Themes.First(x => x.Family == family);
    }

    internal static string SelectFamily(string family, string? previous, int variant)
    {
        // Old saves with the now-hidden "original" value keep the light/dark name that they had.
        var light = variant == Day || (variant != Night && Resolve(previous).IsLight);
        return Resolve(family + (light ? " Light" : "")).Name;
    }

    internal static uint FloatingColor(bool followTheme, uint legacy, XaiverColor themed, float alpha) =>
        followTheme ? themed.WithAlpha(alpha).ToAbgr() : legacy;

    internal static XaiverLook ResolveDisplay(string? storedName, int variant, uint accent)
    {
        var look = Resolve(storedName);
        if (variant is Day or Night)
            look = Resolve(FamilyOf(look.Name) + (variant == Day ? " Light" : ""));
        if (accent is not (> 0 and <= 0xFFFFFF)) return look;
        var chosen = XaiverColor.FromHex(accent);
        // An overall swatch tints the entire interface, not just the checkboxes and selected labels.
        // Preserve daylight/darkness by using the swatch's hue at each surface's brightness.
        var min = MathF.Min(chosen.R, MathF.Min(chosen.G, chosen.B));
        var spread = MathF.Max(chosen.R, MathF.Max(chosen.G, chosen.B)) - min;
        XaiverColor Tone(float lower, float upper)
        {
            float Channel(float value) => spread < .015f ? (lower + upper) * .5f :
                lower + (upper - lower) * (value - min) / spread;
            return new(Channel(chosen.R), Channel(chosen.G), Channel(chosen.B));
        }
        var background = XaiverColor.Lerp(look.Background, look.IsLight ? Tone(.75f, .97f) : Tone(.06f, .31f), .55f);
        var panel = XaiverColor.Lerp(look.SecondaryBackground, look.IsLight ? Tone(.80f, .99f) : Tone(.10f, .35f), .55f);
        var hover = XaiverColor.Lerp(look.TertiaryBackground, look.IsLight ? Tone(.67f, .93f) : Tone(.15f, .43f), .50f);
        var edge = XaiverColor.Lerp(look.Separator, look.IsLight ? Tone(.30f, .55f) : Tone(.28f, .65f), .46f)
            .WithAlpha(look.Separator.A);
        return look with { Background = background, SecondaryBackground = panel, TertiaryBackground = hover,
            Separator = edge, Accent = chosen, Fill = chosen.WithAlpha(look.IsTactical ? .16f : .25f), OnAccent = ContrastInk(chosen) };
    }

    internal static XaiverLook Resolve(string? name)
    {
        if (name is null) return Looks[0];
        var family = FamilyOf(name);
        var mapped = family.ToUpperInvariant() switch
        {
            "NEUTRAL" or "CLASSIC" or "MINIMAL" or "CLEAR GREY" => "Neutral",
            "AMETHYST GOLD" or "CATPPUCCIN" or "LAVENDER MIST" or "CLEAR PINK" => Amethyst,
            "AURORA" or "LIQUID" or "NORD" or "WINTER MIST" or "CLEAR BLUE" or "CLEAR GREEN" => "Aurora",
            "EORZEA" or "RETRO" => "Eorzea",
            "HIGH CONTRAST" => "High contrast",
            "NIGHT CITY" or "GHOST PROTOCOL" or "NEON SHADOW" or "WASTELAND" or "SILVER TERMINAL" => family.ToUpperInvariant(),
            _ => "Neutral",
        };
        var normalized = mapped + (name.Length != family.Length ? " Light" : "");
        return Looks.First(x => x.Name == normalized);
    }
}
