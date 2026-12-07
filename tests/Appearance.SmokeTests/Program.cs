using System.Text.Json;
using XaiverRotation.Engine;
using Xaiver.Dalamud;

var appearances = AppearanceCatalog.Looks;
if (appearances.Count != 30 || appearances.Select(look => look.Name).Distinct(StringComparer.Ordinal).Count() != appearances.Count)
    throw new InvalidOperationException("The Appearance dropdown must retain 30 distinct, named variants.");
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
if (presetLabels.Distinct(StringComparer.Ordinal).Count() != 30 ||
    appearances.Zip(presetLabels).Any(pair => pair.First.Name == pair.Second))
    throw new InvalidOperationException($"A theme lost its Traditional Chinese label: {string.Join(", ", appearances.Zip(presetLabels).Where(p => p.First.Name == p.Second).Select(p => p.First.Name))}.");
var groupedFamilies = AppearanceCatalog.Groups.SelectMany(g => g.Presets).ToArray();
var persistedFamilies = appearances.Select(x => AppearanceCatalog.FamilyOf(x.Name)).Distinct(StringComparer.OrdinalIgnoreCase);
if (!groupedFamilies.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(persistedFamilies) ||
    groupedFamilies.Distinct(StringComparer.OrdinalIgnoreCase).Count() != groupedFamilies.Length ||
    AppearanceCatalog.Groups.Count >= groupedFamilies.Length ||
    AppearanceCatalog.GroupFor("Classic Light").Label != "簡約" ||
    AppearanceCatalog.GroupFor("Clear Pink").Label != "透明色系" ||
    AppearanceCatalog.GroupFor("Clear Blue").Label != "透明色系" ||
    AppearanceCatalog.GroupFor("Nord Light").Label != "柔霧" ||
    AppearanceCatalog.SelectFamily("Clear Green", "Clear Pink Light", AppearanceCatalog.Original) != "Clear Green Light")
    throw new InvalidOperationException("Theme groups must retain legacy keys and combine visibly similar variants.");

var modes = new[] { AppearanceCatalog.Original, AppearanceCatalog.Day, AppearanceCatalog.Night };
foreach (var previous in appearances)
    foreach (var family in groupedFamilies)
        foreach (var mode in modes)
        {
            var selected = AppearanceCatalog.SelectFamily(family, previous.Name, mode);
            var expectLight = mode == AppearanceCatalog.Day || (mode == AppearanceCatalog.Original && previous.IsLight);
            var expected = AppearanceCatalog.Resolve(family + (expectLight ? " Light" : ""));
            if (AppearanceCatalog.ResolveDisplay(selected, mode, 0) != expected)
                throw new InvalidOperationException($"From {previous.Name}: unable to switch to {family} in mode {mode}.");
            var pinned = AppearanceCatalog.ResolveDisplay(selected, mode, 0xBEA6F4);
            if (pinned.Name != expected.Name || pinned.Accent != XaiverColor.FromHex(0xBEA6F4))
                throw new InvalidOperationException($"Custom accent did not survive switching to {family} in mode {mode}.");
        }

const uint legacyPanel = 0xFF130D14u;
var visiblePanels = new HashSet<uint>();
foreach (var preset in appearances)
{
    var selected = AppearanceCatalog.ResolveDisplay(preset.Name, AppearanceCatalog.Original, 0);
    var panel = AppearanceCatalog.FloatingColor(true, legacyPanel, selected.Background, 1f);
    if (!visiblePanels.Add(panel) || panel != selected.Background.ToAbgr() ||
        AppearanceCatalog.FloatingColor(false, legacyPanel, selected.Background, 1f) != legacyPanel)
        throw new InvalidOperationException($"Floating theme following failed for {preset.Name}.");
}
Console.WriteLine("PASS: every family switch in all three modes, independent custom accent, and 30 distinct floating panel colors when following.");

var amethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0);
var lightAmethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Day, 0);
var tinted = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0xBEA6F4);
if (amethyst.IsLight || !lightAmethyst.IsLight ||
    AppearanceCatalog.GroupFor(lightAmethyst.Name).Label != "黑金紫晶" ||
    tinted.Name != amethyst.Name || tinted.Background == amethyst.Background ||
    XaiverColor.ContrastRatio(amethyst.Label, amethyst.Background) < 4.5f ||
    XaiverColor.ContrastRatio(lightAmethyst.Label, lightAmethyst.Background) < 4.5f)
    throw new InvalidOperationException("Black/gold/amethyst must remain a named adaptive palette in both rendering modes.");
if (AppearanceCatalog.Resolve("Nord Light").Name != "Winter Mist Light" ||
    AppearanceCatalog.Resolve("Catppuccin").Name != "Lavender Mist" ||
    XaiverColor.FromHex(0xA55724).WithAlpha(.5f).ToAbgr() != 0x802457A5)
    throw new InvalidOperationException("Saved appearance migration or ImGui color byte order failed.");
Console.WriteLine("PASS: independent palettes, day/night variants, legacy migration, and contrast.");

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
        var look = AppearanceCatalog.ResolveDisplay(theme.Name, AppearanceCatalog.Original, accent);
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
Console.WriteLine("PASS: queue palette follows all 30 presets and maintains contrast with custom accents.");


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
