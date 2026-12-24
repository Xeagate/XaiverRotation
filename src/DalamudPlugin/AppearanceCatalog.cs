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
    internal const int PrimaryThemeCount = 10;

    internal static int ThemeCardColumns(float width, float minimum, float gap) =>
        !float.IsFinite(width) || !float.IsFinite(minimum) || !float.IsFinite(gap) || minimum <= 0 || gap < 0
            ? 1 : (int)Math.Clamp(MathF.Floor((width + gap) / (minimum + gap)), 1f, 5f);

    internal static int TechnologyTrim(string family) => family switch
    {
        "Aurora Terminal" => 1, "Carbon Pulse" => 2, "Quantum Violet" => 3, "Titanium Orbit" => 4,
        _ => 0,
    };

    internal static IReadOnlyList<AppearanceTheme> Themes { get; } = Array.AsReadOnly<AppearanceTheme>(
    [
        new(Amethyst, "深紫面板搭金色邊框，保留 Xaiver 的黑金招牌。"),
        new("Abyssal Sapphire", "深海藍玻璃、鉑金銀細框與亮藍選取色。"),
        new("Emerald Sanctuary", "墨綠玻璃與古金的雙層細邊。"),
        new("Crimson Sovereign", "深絳紅面板、玫瑰金細邊與柔光。"),
        new("Lunar Frost", "月白冰藍銀；晝出保留原始明亮色碼。"),
        new("Amber Eclipse", "曜石黑暖色玻璃與琥珀金。"),
        new("Aurora Terminal", "冷鋼灰藍霧面與兩段冰青導光細線，區別海洋藍綠。"),
        new("Carbon Pulse", "中性碳黑、消光灰雙層框與短萊姆刻線。"),
        new("Quantum Violet", "深靛面板、冷紫內框及上下錯開的短線。"),
        new("Titanium Orbit", "霧面鈦白、暖灰框及工業橙飾線。"),
        new("Neutral", "石墨灰、銀白與低彩度的冷灰邊框。"),
        new("Aurora", "深海藍綠面板搭薄荷亮色，晝出轉為海玻璃。"),
        new("Eorzea", "暖棕與琥珀，晝出像羊皮紙，夜幕像皮革。"),
        new("High contrast", "深藍底搭亮黃提示；晝出改為冷白底搭高對比鈷藍。"),
    ]);

    private readonly record struct Palette(uint Background, uint Panel, uint Hover, uint Accent, uint Edge);

    // Base, raised panel, hover, accent and border are composed separately for each theme.
    private static readonly (string Family, Palette Dark, Palette Light)[] Palettes =
    [
        ("Neutral", new(0x242527, 0x3B3E42, 0x51565C, 0xD3D8DB, 0x9CA3AA),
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

    // Background, panel, edge, accent, foreground, secondary foreground, selected foreground.
    private readonly record struct MetalPalette(uint Background, uint Panel, uint Edge, uint Accent, uint Text, uint Muted, uint Selected);

    // The exact first-edition Issue #63 palettes are dark except Lunar Frost, which is light.
    // The complementary variants retain a visibly related hue without sacrificing text contrast.
    private static readonly (string Family, MetalPalette Dark, MetalPalette Light)[] MetallicPalettes =
    [
        ("Abyssal Sapphire", new(0x101C30, 0x1C2D46, 0x829FBE, 0x70B8FF, 0xE8F3FF, 0x9AADC5, 0x102239),
            new(0xCCDFF2, 0xE0EDFA, 0x587FA7, 0x79B5ED, 0x142940, 0x365875, 0x102239)),
        ("Emerald Sanctuary", new(0x10241F, 0x1B352D, 0xA5AD79, 0x65D6AA, 0xE7F5ED, 0x9CB9AB, 0x10291F),
            new(0xCDE4D6, 0xE2F3E8, 0x75834C, 0x7BCDAF, 0x152F26, 0x385D4B, 0x10291F)),
        ("Crimson Sovereign", new(0x27131D, 0x3C202C, 0xC29583, 0xE37791, 0xFFEAF0, 0xC3A3AE, 0x35121E),
            new(0xEBCFD6, 0xF7E3E8, 0xA2736C, 0xE88FA4, 0x451C2B, 0x694452, 0x35121E)),
        ("Lunar Frost", new(0x202936, 0x303D50, 0xA0B5CC, 0x9DBDE2, 0xE8F1FE, 0xBAC8DC, 0x102238),
            new(0xE5EBF4, 0xF5F8FC, 0x8DA5BE, 0x789DC9, 0x24374D, 0x60758F, 0x102238)),
        ("Amber Eclipse", new(0x1C1915, 0x302820, 0xB49865, 0xE7B35C, 0xFFF2D9, 0xBDAE95, 0x30200D),
            new(0xEDDDC4, 0xF9EFDB, 0x947336, 0xE5B36A, 0x352619, 0x665034, 0x30200D)),
        ("Aurora Terminal", new(0x0B111A, 0x202A35, 0x54C5E4, 0x4FDDFF, 0xEAF7FC, 0xA9BED1, 0x071A24),
            new(0xD5E6F1, 0xF1F6FC, 0x398FA9, 0x3FC4F1, 0x152638, 0x37556C, 0x071A24)),
        ("Carbon Pulse", new(0x171A1C, 0x292E30, 0x626E65, 0xB7D96A, 0xEDF1E8, 0xA5AFA5, 0x202B12),
            new(0xD7DCD2, 0xE9ECE4, 0x667366, 0xA6BF66, 0x292E30, 0x48564B, 0x202B12)),
        ("Quantum Violet", new(0x1B1634, 0x302849, 0x766BA9, 0xB2A0FF, 0xF0EBFF, 0xB0A8CE, 0x231A43),
            new(0xDDD5F0, 0xF1ECF9, 0x7465A0, 0xB5A3F2, 0x302849, 0x564B72, 0x231A43)),
        // Orange + white is below 4.5:1. Keep the specified fill and use an eligible dark selected ink.
        ("Titanium Orbit", new(0x2C3230, 0x3A423F, 0x899591, 0xD56B37, 0xF1F3EF, 0xBDC9C1, 0x201611),
            new(0xDCE0DF, 0xF1F3EF, 0x899591, 0xD56B37, 0x293532, 0x54645D, 0x201611)),
    ];

    internal static IReadOnlyList<XaiverLook> Looks { get; } = Array.AsReadOnly(Palettes
        .SelectMany(p => new[] { Create(p.Family, false, p.Dark), Create(p.Family, true, p.Light) })
        .Concat(MetallicPalettes.SelectMany(p => new[] { CreateMetallic(p.Family, false, p.Dark), CreateMetallic(p.Family, true, p.Light) }))
        .ToArray());

    private static XaiverLook CreateMetallic(string family, bool light, MetalPalette p)
    {
        var background = XaiverColor.FromHex(p.Background);
        var panel = XaiverColor.FromHex(p.Panel);
        var accent = XaiverColor.FromHex(p.Accent);
        return new(family + (light ? " Light" : ""), light, background, panel,
            XaiverColor.Lerp(panel, accent, light ? .10f : .12f), XaiverColor.FromHex(p.Text), XaiverColor.FromHex(p.Muted),
            accent.WithAlpha(.26f), XaiverColor.FromHex(p.Edge), accent, XaiverColor.FromHex(p.Selected))
            { IsMetallic = true };
    }

    private static XaiverLook Create(string family, bool light, Palette p)
    {
        var background = XaiverColor.FromHex(p.Background);
        var accent = XaiverColor.FromHex(p.Accent);
        var ink = light ? XaiverColor.FromHex(0x182132) : XaiverColor.FromHex(0xF5F0F7);
        return new(family + (light ? " Light" : ""), light, background, XaiverColor.FromHex(p.Panel),
            XaiverColor.FromHex(p.Hover), ink, XaiverColor.Lerp(ink, background, .17f), accent.WithAlpha(.26f),
            XaiverColor.FromHex(p.Edge).WithAlpha(family == Amethyst ? .88f : 1f), accent, ContrastInk(accent))
            { IsMetallic = family != Amethyst };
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
            Separator = edge, Accent = chosen, Fill = chosen.WithAlpha(look.IsMetallic ? .26f : .25f), OnAccent = ContrastInk(chosen) };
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
            // Read-time aliases only: keep saved density, tint, variant, teaching and other settings unchanged.
            "ABYSSAL SAPPHIRE" or "GHOST PROTOCOL" => "Abyssal Sapphire",
            "EMERALD SANCTUARY" or "WASTELAND" => "Emerald Sanctuary",
            "CRIMSON SOVEREIGN" or "NEON SHADOW" => "Crimson Sovereign",
            "LUNAR FROST" or "SILVER TERMINAL" => "Lunar Frost",
            "AMBER ECLIPSE" or "NIGHT CITY" => "Amber Eclipse",
            "AURORA TERMINAL" => "Aurora Terminal",
            "CARBON PULSE" => "Carbon Pulse",
            "QUANTUM VIOLET" => "Quantum Violet",
            "TITANIUM ORBIT" => "Titanium Orbit",
            _ => "Neutral",
        };
        var normalized = mapped + (name.Length != family.Length ? " Light" : "");
        return Looks.First(x => x.Name == normalized);
    }
}
