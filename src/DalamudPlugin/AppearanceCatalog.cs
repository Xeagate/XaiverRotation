using System;
using System.Collections.Generic;
using System.Linq;

namespace Xaiver.Dalamud;

internal sealed record AppearanceGroup(string Label, IReadOnlyList<string> Presets);

internal static class AppearanceCatalog
{
    internal const string Amethyst = "Amethyst Gold";
    internal const int Original = 0;
    internal const int Day = 1;
    internal const int Night = 2;

    internal static IReadOnlyList<AppearanceGroup> Groups { get; } = Array.AsReadOnly<AppearanceGroup>(
    [
        new("簡約", ["Neutral", "Classic", "Minimal"]),
        new("流光", ["Liquid"]),
        new("黑金紫晶", [Amethyst]),
        new("艾奧澤亞", ["Eorzea"]),
        new("極光", ["Aurora"]),
        new("高對比", ["High contrast"]),
        new("復古", ["Retro"]),
        new("柔霧", ["Lavender Mist", "Winter Mist"]),
        new("透明色系", ["Clear Blue", "Clear Grey", "Clear Green", "Clear Pink"]),
    ]);

    // Xaiver originals: each pair supplies a dark/light canvas and accent.
    private static readonly (string Family, uint Dark, uint Light, uint DarkAccent, uint LightAccent)[] Palettes =
    [
        ("Neutral", 0x1A2029u, 0xF1F3F7u, 0x98AADB, 0x495F9E),
        ("Liquid", 0x171E31, 0xEAF1FD, 0xA9BAED, 0x3C62B4),
        ("Eorzea", 0x192621, 0xF5F0DA, 0xDBBA79, 0x73502E),
        ("Aurora", 0x152429, 0xE8F8F4, 0x80D9BD, 0x217765),
        ("Classic", 0x202528, 0xF3EEE5, 0xDEBA80, 0x845824),
        ("Minimal", 0x191B20, 0xF7F7F9, 0xACB7C6, 0x555F74),
        ("High contrast", 0x101318, 0xFFFFFF, 0xF3D870, 0x00507D),
        ("Retro", 0x251F29, 0xF6E8DD, 0xE9A283, 0x8A4632),
        ("Lavender Mist", 0x252136, 0xF4EBFA, 0xC9A7EB, 0x74468C),
        ("Winter Mist", 0x1C2833, 0xEDF4F7, 0x90C8E2, 0x34677F),
        ("Clear Blue", 0x16233D, 0xE7F1FF, 0x82B9F3, 0x255C9F),
        ("Clear Grey", 0x222830, 0xEEF1F4, 0xBAC9DA, 0x4A596C),
        ("Clear Green", 0x192B27, 0xE5F4EB, 0x9BD4A9, 0x2B6B49),
        ("Clear Pink", 0x2D2033, 0xFAEDF4, 0xDCA8D3, 0x924A77),
        (Amethyst, 0x1B121F, 0xF5EAE1, 0xCA88F4, 0x7834A0)
    ];

    internal static IReadOnlyList<XaiverLook> Looks { get; } = Array.AsReadOnly(Palettes
        .SelectMany(p => new[] { Create(p.Family, false, p.Dark, p.DarkAccent),
            Create(p.Family, true, p.Light, p.LightAccent) }).ToArray());

    private static XaiverLook Create(string family, bool light, uint canvas, uint accentRgb)
    {
        var baseColor = XaiverColor.FromHex(canvas);
        var accent = XaiverColor.FromHex(accentRgb);
        var neutralInk = light ? XaiverColor.FromHex(0x182132) : XaiverColor.FromHex(0xF5F0F7);
        var secondary = XaiverColor.Lerp(baseColor, light ? XaiverColor.White : accent, light ? .46f : .09f);
        var tertiary = XaiverColor.Lerp(secondary, accent, light ? .17f : .18f);
        var separator = family == Amethyst ? XaiverColor.FromHex(light ? 0x9E6D36u : 0xD8AC78u) :
            XaiverColor.Lerp(baseColor, accent, .57f);
        return new(family + (light ? " Light" : ""), light, baseColor, secondary, tertiary,
            neutralInk, XaiverColor.Lerp(neutralInk, baseColor, .21f), accent.WithAlpha(.26f), separator.WithAlpha(.84f),
            accent, ContrastInk(accent));
    }

    private static XaiverColor ContrastInk(XaiverColor bg) =>
        XaiverColor.ContrastRatio(XaiverColor.White, bg) >= XaiverColor.ContrastRatio(XaiverColor.Black, bg)
            ? XaiverColor.White : XaiverColor.Black;

    internal static string FamilyOf(string name) =>
        name.EndsWith(" Light", StringComparison.OrdinalIgnoreCase) ? name[..^6] : name;

    internal static AppearanceGroup GroupFor(string? saved)
    {
        var family = FamilyOf(Resolve(saved).Name);
        return Groups.FirstOrDefault(g => g.Presets.Contains(family, StringComparer.OrdinalIgnoreCase)) ?? Groups[0];
    }

    internal static string SelectFamily(string family, string? previous, int variant)
    {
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
        var background = XaiverColor.Lerp(look.Background, chosen, .23f);
        var secondary = XaiverColor.Lerp(look.SecondaryBackground, chosen, .28f);
        var tertiary = XaiverColor.Lerp(look.TertiaryBackground, chosen, .31f);
        var ink = XaiverColor.ContrastRatio(look.Label, tertiary) >= 4.5f ? look.Label : ContrastInk(tertiary);
        return look with { Background = background, SecondaryBackground = secondary, TertiaryBackground = tertiary,
            Label = ink, SecondaryLabel = XaiverColor.Lerp(ink, background, .20f), Accent = chosen,
            Fill = chosen.WithAlpha(.25f), Separator = XaiverColor.Lerp(look.Separator, chosen, .24f).WithAlpha(.84f),
            OnAccent = ContrastInk(chosen) };
    }

    internal static XaiverLook Resolve(string? name)
    {
        // Serialized aliases let a configuration from earlier versions choose the nearest new Xaiver preset.
        if (name is not null)
        {
            var family = FamilyOf(name);
            var mapped = family.ToUpperInvariant() switch
            {
                "CATPPUCCIN" => "Lavender Mist",
                "NORD" => "Winter Mist",
                _ => family,
            };
            if (mapped != family) name = mapped + (name.Length != family.Length ? " Light" : "");
        }
        return Looks.FirstOrDefault(look => string.Equals(look.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Looks[0];
    }
}
