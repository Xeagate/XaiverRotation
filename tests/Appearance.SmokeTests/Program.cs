using System.Text.Json;
using XaiverRotation.Engine;
using Xaiver.Dalamud;

var appearances = AppearanceCatalog.Looks;
if (appearances.Count != 20 || appearances.Select(look => look.Name).Distinct(StringComparer.Ordinal).Count() != appearances.Count)
    throw new InvalidOperationException("The Appearance dropdown must offer all ten distinct day/night families.");
if (AppearanceCatalog.Resolve(null) != appearances[0] ||
    AppearanceCatalog.Resolve("missing") != appearances[0] ||
    AppearanceCatalog.Resolve("Neutral") != appearances[0])
    throw new InvalidOperationException("Missing or older configuration must open to Neutral.");
foreach (var appearance in appearances)
{
    var saved = JsonSerializer.Serialize(appearance.Name);
    if (AppearanceCatalog.Resolve(JsonSerializer.Deserialize<string>(saved)) != appearance)
        throw new InvalidOperationException($"Theme {appearance.Name} did not restore by its saved name.");
}
Console.WriteLine($"PASS: {appearances.Count} distinct Appearance presets, default migration, and selection persistence by name.");

var presetLabels = appearances.Select(x => UiZhTw.LookName(x.Name)).ToArray();
if (presetLabels.Distinct(StringComparer.Ordinal).Count() != 20 ||
    appearances.Zip(presetLabels).Any(pair => pair.First.Name == pair.Second))
    throw new InvalidOperationException($"A theme lost its Traditional Chinese label: {string.Join(", ", appearances.Zip(presetLabels).Where(p => p.First.Name == p.Second).Select(p => p.First.Name))}.");
var groupedFamilies = AppearanceCatalog.Themes.Select(t => t.Family).ToArray();
var persistedFamilies = appearances.Select(x => AppearanceCatalog.FamilyOf(x.Name)).Distinct(StringComparer.OrdinalIgnoreCase);
if (groupedFamilies.Length != 10 || !groupedFamilies.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(persistedFamilies) ||
    groupedFamilies.Distinct(StringComparer.OrdinalIgnoreCase).Count() != groupedFamilies.Length ||
    AppearanceCatalog.ThemeFor("Classic Light").Family != "Neutral" ||
    AppearanceCatalog.ThemeFor("Clear Pink").Family != AppearanceCatalog.Amethyst ||
    AppearanceCatalog.ThemeFor("Clear Blue").Family != "Aurora" ||
    AppearanceCatalog.ThemeFor("Nord Light").Family != "Aurora" ||
    AppearanceCatalog.ResolveDisplay("Clear Pink Light", 0, 0).IsLight != true ||
    AppearanceCatalog.SelectFamily("Clear Green", "Clear Pink Light", 0) != "Aurora Light")
    throw new InvalidOperationException("Legacy families must migrate to the nearest of five themes without losing day/night.");

var modes = new[] { 0, AppearanceCatalog.Day, AppearanceCatalog.Night };
foreach (var previous in appearances)
    foreach (var family in groupedFamilies)
        foreach (var mode in modes)
        {
            var selected = AppearanceCatalog.SelectFamily(family, previous.Name, mode);
            var expectLight = mode == AppearanceCatalog.Day || (mode == 0 && previous.IsLight);
            var expected = AppearanceCatalog.Resolve(family + (expectLight ? " Light" : ""));
            if (AppearanceCatalog.ResolveDisplay(selected, mode, 0) != expected)
                throw new InvalidOperationException($"From {previous.Name}: unable to switch to {family} in mode {mode}.");
            var pinned = AppearanceCatalog.ResolveDisplay(selected, mode, 0xBEA6F4);
            if (pinned.Name != expected.Name || pinned.Accent != XaiverColor.FromHex(0xBEA6F4) ||
                pinned.Background == expected.Background || pinned.SecondaryBackground == expected.SecondaryBackground ||
                pinned.TertiaryBackground == expected.TertiaryBackground || pinned.Separator == expected.Separator)
                throw new InvalidOperationException($"Custom accent did not survive switching to {family} in mode {mode}.");
        }

const uint legacyPanel = 0xFF130D14u;
var visiblePanels = new HashSet<uint>();
foreach (var preset in appearances)
{
    var selected = AppearanceCatalog.ResolveDisplay(preset.Name, 0, 0);
    var panel = AppearanceCatalog.FloatingColor(true, legacyPanel, selected.Background, 1f);
    if (!visiblePanels.Add(panel) || panel != selected.Background.ToAbgr() ||
        AppearanceCatalog.FloatingColor(false, legacyPanel, selected.Background, 1f) != legacyPanel)
        throw new InvalidOperationException($"Floating theme following failed for {preset.Name}.");
}
Console.WriteLine("PASS: every family switch including legacy mode, independent custom accent, and 20 distinct floating panel colors when following.");

var amethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0);
var lightAmethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Day, 0);
var tinted = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0xBEA6F4);
if (amethyst.IsLight || !lightAmethyst.IsLight ||
    AppearanceCatalog.ThemeFor(lightAmethyst.Name).Family != AppearanceCatalog.Amethyst ||
    tinted.Name != amethyst.Name || tinted.Background == amethyst.Background ||
    XaiverColor.ContrastRatio(amethyst.Label, amethyst.Background) < 4.5f ||
    XaiverColor.ContrastRatio(lightAmethyst.Label, lightAmethyst.Background) < 4.5f)
    throw new InvalidOperationException("Black/gold/amethyst must remain a named adaptive palette in both rendering modes.");
if (AppearanceCatalog.Resolve("Nord Light").Name != "Aurora Light" ||
    AppearanceCatalog.Resolve("Catppuccin").Name != AppearanceCatalog.Amethyst ||
    XaiverColor.FromHex(0xA55724).WithAlpha(.5f).ToAbgr() != 0x802457A5)
    throw new InvalidOperationException("Saved appearance migration or ImGui color byte order failed.");
Console.WriteLine("PASS: independent palettes, day/night variants, legacy migration, and contrast.");

static double ColorGap(XaiverColor a, XaiverColor b) =>
    Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

foreach (var light in new[] { false, true })
{
    var sameMode = appearances.Where(a => a.IsLight == light && !a.IsTactical).ToArray();
    for (var i = 0; i < sameMode.Length; i++)
    for (var j = i + 1; j < sameMode.Length; j++)
    {
        var a = sameMode[i];
        var b = sameMode[j];
        var surfaces = ColorGap(a.Background, b.Background) + ColorGap(a.SecondaryBackground, b.SecondaryBackground) +
            ColorGap(a.TertiaryBackground, b.TertiaryBackground) + ColorGap(a.Separator, b.Separator);
        if (surfaces < .32f || surfaces + ColorGap(a.Accent, b.Accent) < .55f)
            throw new InvalidOperationException($"Themes are too similar with or without a shared accent: {a.Name} and {b.Name}.");
    }
}

var tacticalSpecs = new (string Key, string Name, uint Base, uint Panel, uint Edge, uint Accent, uint Text, uint Muted)[]
{
    ("NIGHT CITY", "夜城琥珀", 0x191B1D, 0x262729, 0x625744, 0xC7A264, 0xE3DED5, 0xA6A09A),
    ("GHOST PROTOCOL", "幽靈協議", 0x141C20, 0x202C31, 0x405C64, 0x80BCC5, 0xDCE7E9, 0x92A5AD),
    ("NEON SHADOW", "霓虹殘影", 0x201B23, 0x2C2630, 0x5D485B, 0xC28CA9, 0xE8DFE9, 0xAC9BAF),
    ("WASTELAND", "荒原軍武", 0x1C201D, 0x292E28, 0x555E49, 0xA7B58A, 0xE0E4D9, 0xA1A99A),
    ("SILVER TERMINAL", "銀翼終端", 0x1C2027, 0x2A3039, 0x525E70, 0xA0B5D0, 0xE2E8F1, 0x9DA8B8),
};
foreach (var p in tacticalSpecs)
{
    var night = AppearanceCatalog.ResolveDisplay(p.Key, AppearanceCatalog.Night, 0);
    var day = AppearanceCatalog.ResolveDisplay(p.Key, AppearanceCatalog.Day, 0);
    if (!night.IsTactical || !day.IsTactical || night.IsLight || !day.IsLight || night.RadiusMedium != 4 ||
        UiZhTw.LookFamilyName(p.Key) != p.Name || night.Background != XaiverColor.FromHex(p.Base) ||
        night.SecondaryBackground != XaiverColor.FromHex(p.Panel) || night.Separator != XaiverColor.FromHex(p.Edge) ||
        night.Accent != XaiverColor.FromHex(p.Accent) || night.Label != XaiverColor.FromHex(p.Text) ||
        night.SecondaryLabel != XaiverColor.FromHex(p.Muted) ||
        Math.Abs(night.Fill.A - .16f) > .001f || Math.Abs(day.Fill.A - .16f) > .001f)
        throw new InvalidOperationException($"{p.Name}: exact issue colors or independent display modes were lost.");
    foreach (var v in new[] { night, day })
        foreach (var panel in new[] { v.Background, v.SecondaryBackground, v.TertiaryBackground })
            if (XaiverColor.ContrastRatio(v.Label, panel) < 4.5 || XaiverColor.ContrastRatio(v.SecondaryLabel, panel) < 4.5)
                throw new InvalidOperationException($"{v.Name}: insufficient contrast for normal and secondary text.");
}
foreach (var mode in new[] { AppearanceCatalog.Day, AppearanceCatalog.Night })
{
    var pink = AppearanceCatalog.ResolveDisplay("High contrast", mode, 0xF0B5C6);
    var green = AppearanceCatalog.ResolveDisplay("High contrast", mode, 0x9ED5A9);
    var original = AppearanceCatalog.ResolveDisplay("High contrast", mode, 0);
    if (ColorGap(pink.Background, green.Background) < .12 || ColorGap(pink.SecondaryBackground, green.SecondaryBackground) < .12 ||
        ColorGap(pink.Separator, green.Separator) < .08 || original == green || original == pink)
        throw new InvalidOperationException("Pink and green must visibly change the whole interface, not just the selected button.");
}
Console.WriteLine("PASS: Issue #63 exact dark colors, separate legible day palettes, and visible overall tint changes.");

if (XaiverSurfaceStyle.Density(-1) != 0 || XaiverSurfaceStyle.Density(101) != 1 ||
    XaiverSurfaceStyle.PanelOpacity(float.NaN, false) !=
    XaiverSurfaceStyle.PanelOpacity(XaiverSurfaceStyle.Density(XaiverSurfaceStyle.DefaultDensityPercent), false))
    throw new InvalidOperationException("Surface density must be bounded and recover default for invalid input.");
foreach (var look in appearances)
{
    var faint = XaiverSurfaceStyle.PanelOpacity(0, look.IsLight);
    var dense = XaiverSurfaceStyle.PanelOpacity(1, look.IsLight);
    if (faint >= dense || dense >= 1 || XaiverSurfaceStyle.ControlOpacity(1, look.IsLight) < dense)
        throw new InvalidOperationException("Panel density must scale monotonically with readable controls.");
    foreach (var back in new[] { XaiverColor.Black, XaiverColor.White })
    {
        var filled = XaiverSurfaceStyle.Composite(look.Background, back, faint);
        if (XaiverColor.ContrastRatio(look.Label, filled) < 4.5f)
            throw new InvalidOperationException($"Insufficient contrast for '{look.Name}' at minimum density.");
    }
}
Console.WriteLine("PASS: bounded surface density and text contrast on dark and light reference backgrounds.");

foreach (var theme in AppearanceCatalog.Looks)
{
    foreach (var accent in new uint[] { 0, 0xFFFFFF, 0x000001, 0xF4BA11, 0x174FB2 })
    {
        var look = AppearanceCatalog.ResolveDisplay(theme.Name, 0, accent);
        var palette = XaiverQueuePalette.Resolve(look, .55f);
        foreach (var bg in new[] { XaiverSurfaceStyle.Composite(palette.CardFill, XaiverColor.Black, palette.CardFill.A),
            XaiverSurfaceStyle.Composite(palette.CardFill, XaiverColor.White, palette.CardFill.A) })
            foreach (var ink in new[] { palette.CardText, palette.CardCaption })
                if (XaiverColor.ContrastRatio(ink, bg) < 4.5f)
                    throw new InvalidOperationException($"Queue card text lacks contrast for {theme.Name}, accent {accent:X6}.");
        foreach (var ink in new[] { palette.Label, palette.Value, palette.Attention })
            if (XaiverColor.ContrastRatio(ink, palette.TileFill) < 4.5f)
                throw new InvalidOperationException($"Queue row text lacks contrast for {theme.Name}, accent {accent:X6}.");
        if (palette.CardFill.R != look.SecondaryBackground.R || palette.TileFill != look.TertiaryBackground ||
            palette.Border != look.Separator)
            throw new InvalidOperationException($"Queue palette stopped following the selected theme: {theme.Name}.");
    }
}
Console.WriteLine("PASS: queue palette follows all 20 appearances and maintains contrast with custom accents.");


var terms = XaiverRoleLab.Jobs.Select(x => x.Code)
    .Concat(Enum.GetNames<XaiverMachinistIntent>())
    .Concat(Enum.GetNames<XaiverDecisionLane>())
    .Concat(Enum.GetNames<XaiverTankIntent>())
    .Concat(Enum.GetNames<XaiverHealerIntent>())
    .Concat(Enum.GetNames<XaiverMeleeIntent>())
    .Concat(Enum.GetNames<XaiverCasterIntent>());
var ranges = UiZhTw.FontRanges();
foreach (var term in terms)
{
    var label = UiZhTw.Label(term);
    if (term == label || label.Any(ch => !ranges.Any(r => ch >= r.FirstCodePoint && ch < r.FirstCodePoint + r.Length)))
        throw new InvalidOperationException($"Missing Traditional Chinese text or font glyphs for {term}.");
}
Console.WriteLine("PASS: Traditional Chinese theme, all job labels, action labels and font glyph ranges.");


if (UiZhTw.Label("Double Check") != "雙將" || UiZhTw.Label("Automaton Queen") != "后型自走人偶" ||
    UiZhTw.Label("Excavator") != "掘地飛輪" || UiZhTw.Label("Writhing Snap") != "飛蛇之牙" ||
    UiZhTw.Label("Fan Dance") != "扇舞・序" || UiZhTw.PvpLabel("Fan Dance") != "扇舞" ||
    UiZhTw.Label("the Wanderer's Minuet") != "放浪神的小步舞曲" ||
    UiZhTw.Label("Double Standard Finish") != "標準舞步結束" ||
    UiZhTw.Label("quadruple technical finish") != "技巧舞步結束" ||
    UiZhTw.Label("fan dance") != "扇舞・序" || UiZhTw.PvpLabel("fan dance") != "扇舞" ||
    UiZhTw.Label("Rabbit Medium") != "通靈之術" ||
    UiZhTw.Label("UNMAPPED_NAME") != "UNMAPPED_NAME")
    throw new InvalidOperationException("Official names must render in the correct PvE/PvP display lane without an unverified fallback translation.");
Console.WriteLine("PASS: official action labels, separate PvE/PvP terminology, and unknown-name fallback.");
