using System.Numerics;
using System.Text.Json;
using XaiverRotation.Engine;
using Xaiver.Dalamud;

var appearances = AppearanceCatalog.Looks;
if (appearances.Count != 28 || appearances.Select(look => look.Name).Distinct(StringComparer.Ordinal).Count() != appearances.Count)
    throw new InvalidOperationException("The Appearance dropdown must offer 14 distinct day/night families.");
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

// Actual Noto Sans CJK TC Regular (TTC index 3) measurements from Pillow/FreeType:
// XaiverRotation, Auto (High HP %), 目前：手動・群體關… and tallest measured CJK bbox.
// Retain these measured fixtures so CI does not depend on the host's installed fonts.
var cjkSizes = new (float Em, float Title, float Auto, float Manual, float Bbox)[]
{
    (13,88.9219f,103.7344f,130,15), (16,109.4844f,127.6875f,160,17),
    (18,123.0938f,143.625f,180,19), (21,143.625f,167.5781f,210,23),
    (24,164.125f,191.4844f,240,26), (32,218.8281f,255.3438f,320,33),
    (40,273.5625f,319.1719f,400,43),
};
var cjkCases = 0;
foreach (var look in appearances)
foreach (var sample in cjkSizes)
{
    var scale = Math.Clamp(sample.Em/16f,.75f,2.5f);
    var labelWidth = Math.Max(sample.Title+16*scale, Math.Max(sample.Auto,sample.Manual))+2*scale;
    var padding = 9*scale;
    var layout = XaiverFloatingLayout.Measure(false,scale,padding,padding,
        look.ControlHeightSmall,look.ControlHeight,look.MinHit,fontPixels:sample.Em,headerLabelWidth:labelWidth);
    foreach (var requested in new[]{240*scale,410*scale,700*scale})
    {
        var size=layout.Clamp(new Vector2(requested,layout.Minimum.Y));
        var available=size.X-2*padding;
        var (brand,command)=layout.ExpandedHeader(available,labelWidth);
        var textWidth=brand-layout.ExpandedTextOffset-layout.ExpandedTextEndPadding;
        var title = new Vector2(layout.ExpandedTextOffset,layout.HeaderHeight*.26f);
        var fit=XaiverFloatingRunLight.Title(title,sample.Title,textWidth,1,scale);
        if (textWidth+.01f < sample.Manual || textWidth+.01f < labelWidth || Math.Abs(fit.FontScale-1)>.001f ||
            fit.Lamp.X+XaiverFloatingRunLight.TitleHaloMaximum*scale > brand ||
            command+.01f<32*scale || Math.Abs(brand+3*command+layout.Gap-available)>.01f ||
            layout.HeaderHeight*.48f+.01f < sample.Bbox)
            throw new InvalidOperationException($"CJK header overlaps at {look.Name}, {sample.Em}px, {requested}px.");
        cjkCases++;
    }
    const string manual="目前：手動・群體關…";
    float Measure(string s) => System.Globalization.StringInfo.ParseCombiningCharacters(s).Length*sample.Em;
    foreach(var available in new[]{0f,sample.Em*.5f,sample.Em*3.5f,sample.Manual,sample.Manual+1})
    {
        var fitted=XaiverReadableText.FitWithEllipsis(manual,available,Measure);
        if(Measure(fitted)>available+.01f || (available>=sample.Manual && fitted!=manual) ||
            (fitted.Length>0 && fitted!=manual && !fitted.EndsWith("…")))
            throw new InvalidOperationException("Narrow CJK caption did not preserve glyph readability.");
    }
}
if(XaiverReadableText.FitWithEllipsis("áb́ć",2,s=>System.Globalization.StringInfo.ParseCombiningCharacters(s).Length)!="á…")
    throw new InvalidOperationException("Ellipsis must not split grapheme clusters.");
Console.WriteLine($"PASS: {cjkCases} real CJK metric/theme/width layouts, full font size, title lamp, no label-command overlap, narrow fallback.");
var compactCases=0;
foreach(var look in appearances)
{
    const float one=1f;
    foreach(var collapsed in new[]{false,true})
    {
        // Actual measured 16px vs 18px Noto CJK TC fixtures above; new
        // 112% main -> 100% overlay baseline, existing 32px touch floor.
        var compact=XaiverFloatingLayout.Measure(collapsed,one,9*.7f,9*.7f,
            look.ControlHeightSmall,look.ControlHeight,look.MinHit,fontPixels:16,headerLabelWidth:162);
        var old=XaiverFloatingLayout.Measure(collapsed,one,9,9,
            look.ControlHeightSmall,look.ControlHeight,look.MinHit,fontPixels:18,headerLabelWidth:182);
        if(compact.Minimum.X>old.Minimum.X||compact.Minimum.Y>=old.Minimum.Y||compact.HeaderHeight<32||compact.RailHeight<32)
            throw new Exception("Compact overlay must actually shrink, not lose desktop hit targets.");
        foreach(var requested in new[]{240f,410f,700f})
        {
            var size=compact.Clamp(new(requested,compact.Minimum.Y));
            if(!collapsed)
            {
                var available=size.X-2*9*.7f;
                var (brand,command)=compact.ExpandedHeader(available,162);
                if(command<32||brand-compact.ExpandedTextOffset-compact.ExpandedTextEndPadding+.01f<162||
                   compact.HeaderHeight*.48f+.01f<17)
                    throw new Exception("Compact CJK overlay label or command clipping.");
            }
            if(compact.Clamp(size)!=size)throw new Exception("Compact geometry clamp instability.");
            compactCases++;
        }
    }
    // Combat grid minimum still reserves the full measured label and every
    // row, including five-row PLD linked subcontrols.
    foreach(var buttons in new[]{3,15,18,24})
    {
        var old=XaiverJobCombatWindowFit.Measure(buttons,3,1.82f,18,180,126,220,1,
            new(8*.82f),new(4*.78f),new(3),4,12,new(32),1);
        var compact=XaiverJobCombatWindowFit.Measure(buttons,3,XaiverJobCombatWindowFit.ButtonHeightEm,16,160,112,195,1,
            new(8*.74f),new(4*.7f),new(3*.85f),4*.8f,12,new(32),1);
        var required=3*(112+.4f*16+2*(4*.7f+3*.85f))+2*8*.74f+12;
        if(compact.X+.01f<required||compact.X>=old.X||compact.Y>=old.Y)
            throw new Exception("Combat compact grid clipped a measured label or did not shrink.");
        compactCases++;
    }
}
Console.WriteLine($"PASS {compactCases} 28-theme compact overlay and combat-grid dimensions, actual CJK metrics, narrow/wide hit targets.");


var presetLabels = appearances.Select(x => UiZhTw.LookName(x.Name)).ToArray();
if (presetLabels.Distinct(StringComparer.Ordinal).Count() != 28 ||
    appearances.Zip(presetLabels).Any(pair => pair.First.Name == pair.Second))
    throw new InvalidOperationException($"A theme lost its Traditional Chinese label: {string.Join(", ", appearances.Zip(presetLabels).Where(p => p.First.Name == p.Second).Select(p => p.First.Name))}.");
var groupedFamilies = AppearanceCatalog.Themes.Select(t => t.Family).ToArray();
string[] expectedPrimary = [AppearanceCatalog.Amethyst, "Abyssal Sapphire", "Emerald Sanctuary",
    "Crimson Sovereign", "Lunar Frost", "Amber Eclipse", "Aurora Terminal", "Carbon Pulse",
    "Quantum Violet", "Titanium Orbit"];
if (AppearanceCatalog.PrimaryThemeCount != 10 ||
    !groupedFamilies.Take(AppearanceCatalog.PrimaryThemeCount).SequenceEqual(expectedPrimary) ||
    !expectedPrimary.Skip(6).Select(AppearanceCatalog.TechnologyTrim).SequenceEqual([1, 2, 3, 4]) ||
    expectedPrimary.Take(6).Any(x => AppearanceCatalog.TechnologyTrim(x) != 0))
    throw new InvalidOperationException("The ten featured cards must match Issue #63 in order and have four distinct technology treatments.");
foreach (var (width, expected) in new (float, int)[] { (1000, 5), (590, 5), (589, 4), (350, 3), (230, 2), (160, 1), (80, 1), (float.NaN, 1) })
    if (AppearanceCatalog.ThemeCardColumns(width, 110, 10) != expected)
        throw new InvalidOperationException($"Theme cards must adapt to width {width}, expected {expected} columns.");
var persistedFamilies = appearances.Select(x => AppearanceCatalog.FamilyOf(x.Name)).Distinct(StringComparer.OrdinalIgnoreCase);
if (groupedFamilies.Length != 14 || !groupedFamilies.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(persistedFamilies) ||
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
    foreach (var accent in new uint[]{0,0xBEA6F4})
    foreach (var alpha in new[]{0f,.28f,.5f,1f})
    {
        var look=AppearanceCatalog.ResolveDisplay(preset.Name,0,accent);
        if (AppearanceCatalog.FloatingColor(true,legacyPanel,look.Background,alpha) != look.Background.WithAlpha(alpha).ToAbgr() ||
            AppearanceCatalog.FloatingColor(false,legacyPanel,look.Background,alpha) != legacyPanel)
            throw new InvalidOperationException($"Theme override/opacity failed for {preset.Name}.");
    }
}
Console.WriteLine("PASS: every family switch including legacy mode, independent custom accent, and 28 distinct floating panel colors when following.");

var amethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0);
var lightAmethyst = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Day, 0);
var tinted = AppearanceCatalog.ResolveDisplay(AppearanceCatalog.Amethyst, AppearanceCatalog.Night, 0xBEA6F4);
if (!amethyst.IsMetallic || !lightAmethyst.IsMetallic || amethyst.IsLight || !lightAmethyst.IsLight ||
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
    var sameMode = appearances.Where(a => a.IsLight == light && !a.IsMetallic).ToArray();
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

var metalSpecs = new (string Key, string Name, string Old, int Mode, uint Base, uint Panel, uint Edge, uint Accent, uint Text, uint Muted, uint Selected)[]
{
    ("Abyssal Sapphire", "深海藍曜", "GHOST PROTOCOL", AppearanceCatalog.Night, 0x101C30, 0x1C2D46, 0x829FBE, 0x70B8FF, 0xE8F3FF, 0x9AADC5, 0x102239),
    ("Emerald Sanctuary", "翡翠幻境", "WASTELAND", AppearanceCatalog.Night, 0x10241F, 0x1B352D, 0xA5AD79, 0x65D6AA, 0xE7F5ED, 0x9CB9AB, 0x10291F),
    ("Crimson Sovereign", "緋紅王座", "NEON SHADOW", AppearanceCatalog.Night, 0x301018, 0x491B29, 0xD98597, 0xEF8EAA, 0xFFEAF0, 0xC3A3AE, 0x35121E),
    ("Lunar Frost", "月白霜銀", "SILVER TERMINAL", AppearanceCatalog.Day, 0xE5EBF4, 0xF5F8FC, 0x8DA5BE, 0x789DC9, 0x24374D, 0x60758F, 0x102238),
    ("Amber Eclipse", "琥珀星燼", "NIGHT CITY", AppearanceCatalog.Night, 0x1C1915, 0x302820, 0xB49865, 0xE7B35C, 0xFFF2D9, 0xBDAE95, 0x30200D),
    ("Aurora Terminal", "極光終端", "Aurora Terminal", AppearanceCatalog.Night, 0x0B111A, 0x202A35, 0x54C5E4, 0x4FDDFF, 0xEAF7FC, 0xA9BED1, 0x071A24),
    ("Carbon Pulse", "碳纖脈衝", "Carbon Pulse", AppearanceCatalog.Night, 0x171A1C, 0x292E30, 0x626E65, 0xB7D96A, 0xEDF1E8, 0xA5AFA5, 0x202B12),
    ("Quantum Violet", "量子紫域", "Quantum Violet", AppearanceCatalog.Night, 0x1B1634, 0x302849, 0x766BA9, 0xB2A0FF, 0xF0EBFF, 0xB0A8CE, 0x231A43),
    ("Titanium Orbit", "星艦鈦白", "Titanium Orbit", AppearanceCatalog.Day, 0xDCE0DF, 0xF1F3EF, 0x899591, 0xD56B37, 0x293532, 0x54645D, 0x201611),
};
foreach (var p in metalSpecs)
{
    var exact = AppearanceCatalog.ResolveDisplay(p.Key, p.Mode, 0);
    if (UiZhTw.LookFamilyName(p.Key) != p.Name || exact.Background != XaiverColor.FromHex(p.Base) ||
        exact.SecondaryBackground != XaiverColor.FromHex(p.Panel) || exact.Separator != XaiverColor.FromHex(p.Edge) ||
        exact.Accent != XaiverColor.FromHex(p.Accent) || exact.Label != XaiverColor.FromHex(p.Text) ||
        exact.SecondaryLabel != XaiverColor.FromHex(p.Muted) || exact.OnAccent != XaiverColor.FromHex(p.Selected))
        throw new InvalidOperationException($"{p.Name}: approved palette colors were lost.");
    var night = AppearanceCatalog.ResolveDisplay(p.Key, AppearanceCatalog.Night, 0);
    var day = AppearanceCatalog.ResolveDisplay(p.Key, AppearanceCatalog.Day, 0);
    if (!night.IsMetallic || !day.IsMetallic || night.IsLight || !day.IsLight || night.RadiusMedium < 11 ||
        AppearanceCatalog.Resolve(p.Old) != night || AppearanceCatalog.Resolve(p.Old + " Light") != day)
        throw new InvalidOperationException($"{p.Name}: separate modes, rounded theme, or old-ID alias failed.");
    foreach (var v in new[] { night, day })
    {
        if (XaiverColor.ContrastRatio(v.OnAccent, v.Accent) < 4.5)
            throw new InvalidOperationException($"{v.Name}: insufficient selected-text contrast.");
        foreach (var panel in new[] { v.Background, v.SecondaryBackground, v.TertiaryBackground })
            if (XaiverColor.ContrastRatio(v.Label, panel) < 4.5 || XaiverColor.ContrastRatio(v.SecondaryInk, panel) < 4.5)
                throw new InvalidOperationException($"{v.Name}: insufficient contrast for rendered normal and secondary text.");
    }
}
foreach (var light in new[] { false, true })
{
    var looks = appearances.Where(a => a.IsLight == light && a.IsMetallic).ToArray();
    for (var i = 0; i < looks.Length; i++)
    for (var j = i + 1; j < looks.Length; j++)
        if (ColorGap(looks[i].Background, looks[j].Background) + ColorGap(looks[i].SecondaryBackground, looks[j].SecondaryBackground) +
            ColorGap(looks[i].Separator, looks[j].Separator) + ColorGap(looks[i].TertiaryBackground, looks[j].TertiaryBackground) < .27)
            throw new InvalidOperationException($"Metal palettes must differ independently of accent: {looks[i].Name}, {looks[j].Name}");
}
foreach (var family in AppearanceCatalog.Themes.Select(t => t.Family))
foreach (var mode in new[] { AppearanceCatalog.Day, AppearanceCatalog.Night })
{
    var look = AppearanceCatalog.ResolveDisplay(family, mode, 0);
    if (!look.IsMetallic || look.RadiusMedium != AppearanceCatalog.ResolveDisplay("Abyssal Sapphire", mode, 0).RadiusMedium)
        throw new InvalidOperationException($"{look.Name}: all fourteen themes must use modern glass chrome.");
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
Console.WriteLine("PASS: Approved theme colors, separate legible day/night palettes, and visible overall tint changes.");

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

// The approved matte layer preserves both text inks at the worst bright
// and dark scene endpoints, including manually pinned accents.
foreach (var preset in appearances)
foreach (var accent in new uint[] { 0, 0xFFFFFF, 0x000001, 0xF4BA11, 0x174FB2, 0xF0B5C6 })
{
    var look = AppearanceCatalog.ResolveDisplay(preset.Name, 0, accent);
    var opacity = XaiverSurfaceStyle.MattePanelOpacity(look, .4f);
    if (!look.IsMetallic)
    {
        if (opacity != XaiverSurfaceStyle.PanelOpacity(.4f, look.IsLight))
            throw new InvalidOperationException($"Matte spilled over to legacy theme {look.Name}.");
        continue;
    }
    if (opacity >= .97f || XaiverSurfaceStyle.MattePanelOpacity(look, 1) != 1)
        throw new InvalidOperationException($"Matte density lost transparency or its solid upper endpoint for {look.Name} (accent {accent:X}, base {opacity}, max {XaiverSurfaceStyle.MattePanelOpacity(look, 1)}).");
    var last = 0f;
    for (var n = 0; n <= 10; n++)
    {
        var alpha = XaiverSurfaceStyle.MattePanelOpacity(look, n / 10f);
        if (alpha < last - .0001f || alpha > 1)
            throw new InvalidOperationException($"Matte density is not monotone for {look.Name}.");
        last = alpha;
        foreach (var back in new[] { XaiverColor.Black, XaiverColor.White })
        {
            var fill = XaiverSurfaceStyle.Composite(look.Background, back, alpha);
            var wash = XaiverSurfaceStyle.Composite(XaiverSurfaceStyle.MatteTint(look), fill, XaiverSurfaceStyle.MatteWashOpacity);
            foreach (var paint in new[] { fill, wash })
                if (XaiverColor.ContrastRatio(look.Label, paint) < 4.5f ||
                    XaiverColor.ContrastRatio(look.SecondaryInk, paint) < 4.5f)
                    throw new InvalidOperationException($"Matte compromised the foreground inks for {look.Name}.");
        }
    }
}
Console.WriteLine("PASS: metallic matte background remains transparent, with density control and both text inks readable.");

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
Console.WriteLine("PASS: queue palette follows all 28 appearances and maintains contrast with custom accents.");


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


var crestShapes = new HashSet<string>();
foreach (var crestFamily in groupedFamilies)
{
    var paths = XaiverFloatingCrest.For(crestFamily).ToArray();
    if (paths.Length == 0 || !crestShapes.Add(string.Join("|", paths.Select(path => string.Join(";", path)))))
        throw new InvalidOperationException($"Missing or duplicate crest: {crestFamily}");
    if (paths.Any(path => path.Length < 2 || path.Any(p => MathF.Abs(p.X) > 30 || MathF.Abs(p.Y) > 3)))
        throw new InvalidOperationException($"Out-of-band geometry: {crestFamily}");
    foreach (var crestMode in new[] { AppearanceCatalog.Day, AppearanceCatalog.Night })
    {
        var themedLook = AppearanceCatalog.ResolveDisplay(crestFamily, crestMode, 0xB19CDF);
        if (XaiverFloatingCrest.For(AppearanceCatalog.FamilyOf(themedLook.Name)).Length != paths.Length)
            throw new InvalidOperationException($"Variant lost its crest: {themedLook.Name}");
    }
}

foreach (var compact in new[] { false, true })
foreach (var crestScale in new[] { .75f, 1f, 1.5f, 2.5f })
foreach (var modeForCrest in new[] { XaiverFloatingMode.Off, XaiverFloatingMode.Manual })
{
    var padding = 8 * crestScale;
    var panelLayout = XaiverFloatingLayout.Measure(compact, crestScale, padding, padding, 32, 36, 32, modeForCrest);
    foreach (var panelSize in new[] { panelLayout.Minimum, panelLayout.Maximum })
    {
        var y0 = padding + panelLayout.ContentTopInset(panelSize.Y);
        var (inset, unit, stroke) = XaiverFloatingCrest.Fit(panelLayout, compact, panelSize, y0);
        var extent = 3 * unit + stroke * .5f + 1;
        var y1 = y0 + panelLayout.HeaderHeight +
            (compact ? 0 : panelLayout.Gap + panelLayout.RailHeight + panelLayout.AreaRailRise);
        if (unit <= 0 || inset - extent < 2 * crestScale - .001f ||
            inset + extent > y0 + .001f || panelSize.Y - inset - extent < y1 - .001f)
            throw new InvalidOperationException("A floating crest must stay inside its rim and outside controls.");
        if (XaiverFloatingCrest.Fit(panelLayout, compact, panelSize, 0).Unit != 0 ||
            XaiverFloatingCrest.Fit(panelLayout, compact, panelSize, panelSize.Y).Unit != 0 ||
            XaiverFloatingCrest.Fit(panelLayout, compact, panelSize, float.NaN).Unit != 0)
            throw new InvalidOperationException("A clipped panel must skip decoration.");
    }
}
Console.WriteLine("PASS: floating crest coverage, day/night variants, control clearance, and clipped panels.");

CheckFloatingRunLight();
Console.WriteLine("PASS: outer runner continuity, Manual red / Auto green / Off gray, title lamp, portrait rim and static glyph clearance.");

static void CheckFloatingRunLight()
{
    if (XaiverFloatingRunLight.Pulse(false, 1.05) != 0 ||
        XaiverFloatingRunLight.Pulse(true, 1.05) < .99f ||
        XaiverFloatingRunLight.Pulse(true, 0) > .01f ||
        XaiverFloatingRunLight.IdlePeriod <= XaiverFloatingRunLight.ActivePeriod)
        throw new InvalidOperationException("Only active indicators should breathe. Stopped flow should slow down.");

    if (Math.Abs(XaiverFloatingRunLight.Period(XaiverFloatingMode.Auto) * 1.5 - 3.6) > 1e-6 ||
        XaiverFloatingRunLight.Period(XaiverFloatingMode.Manual) != 3.6 ||
        XaiverFloatingRunLight.Period(XaiverFloatingMode.Off) != 8.4)
        throw new InvalidOperationException("Only the Auto runner should accelerate.");
    var (manual, dim) = XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Manual, XaiverFloatingRunLight.Pulse(true, 0));
    var (auto, normal) = XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Auto, XaiverFloatingRunLight.Pulse(true, 0));
    var off = XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Off, 0);
    if (manual != 0xFF4749FFu || auto != 0xFF74EE64u || off.Color != XaiverFloatingRunLight.Gray ||
        off != XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Off, 1) || dim <= 0 || dim >= normal ||
        XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Manual, 1).Opacity - dim < .6f)
        throw new InvalidOperationException("Expected pulsing Manual red, Auto green, and steady gray while stopped.");

    foreach (var pulse in new[] { 0f, .5f, 1f })
    {
        if (XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Manual, pulse).Color != 0xFF4749FFu ||
            XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Auto, pulse).Color != 0xFF74EE64u ||
            XaiverFloatingRunLight.Lamp(XaiverFloatingMode.Off, pulse).Color != 0x9DB1B1B1u)
            throw new InvalidOperationException("Outer runner tint must follow the mode and not change with the title lamp's brightness.");
    }
    var points = new Vector2[XaiverFloatingRunLight.Samples];
    foreach (var compact in new[] { true, false })
    foreach (var scale in new[] { .5f, 1f, 1.5f, 3f })
    {
        var padding = 8 * scale;
        var layout = XaiverFloatingLayout.Measure(compact, scale, padding, padding, 32, 36, 32);
        foreach (var size in new[] { layout.Minimum, layout.Maximum })
        {
            var available = size.X - 2 * padding;
            if (compact)
            {
                var rail = layout.AvailableCompactRailWidth(available);
                var cell = (rail - 2 * layout.ModeRailInset) / 3;
                var used = layout.CompactIconWidth + rail + 2 * layout.ActionWidth + 3 * layout.Gap;
                var room = Math.Min(cell, layout.RailHeight) / 2 - layout.ModeRailInset;
                var portrait = XaiverFloatingRunLight.PortraitHalfFrame(layout);
                if (portrait <= layout.CompactArtworkSide / 2 || portrait >= layout.CompactIconWidth / 2 ||
                    portrait > layout.HeaderHeight / 2 + layout.EdgeClearance - 2 * scale)
                    throw new InvalidOperationException("Portrait rim must clear the controls and outer sweep.");
                var arc = XaiverManualIcon.Arc;
                if (Math.Abs(available - used) > .01f || cell < 48 * scale || arc.Length < 8 ||
                    XaiverManualIcon.Outer.Length() * scale >= room || XaiverManualIcon.Tip.X <= 0 ||
                    XaiverManualIcon.Inner.Y <= arc[^1].Y || XaiverManualIcon.Outer.Y >= arc[^1].Y ||
                    Vector2.Distance(-arc[0], XaiverManualIcon.Tip) < XaiverManualIcon.Weight)
                    throw new InvalidOperationException("Both manual arrows need visible heads and separation.");
                for (var i = 0; i < arc.Length; i++)
                {
                    var r = arc[i].Length();
                    if (r is < 7.3f or > 7.6f || (r + XaiverManualIcon.Weight / 2) * scale >= room ||
                        i > 0 && Vector2.Distance(arc[i - 1], arc[i]) > 1.7f)
                        throw new InvalidOperationException("Manual arrows must remain continuous circular arcs.");
                }
            }
            else
            {
                foreach (var width in new[] { 80f, 340f })
                {
                    var brand = layout.ExpandedHeader(available, width).BrandWidth;
                    var text = brand - layout.ExpandedTextOffset - layout.ExpandedTextEndPadding;
                    var start = new Vector2(layout.ExpandedTextOffset, 16);
                    var fit = XaiverFloatingRunLight.Title(start, width, text, 1, scale);
                    var (halo, rim, core) = XaiverFloatingRunLight.TitleRadii(1, scale);
                    if (Math.Abs(halo - XaiverFloatingRunLight.TitleHaloMaximum * scale) > .01f ||
                        Math.Abs(core - 2.45f * 1.25f * scale) > .01f || rim <= core || halo <= rim ||
                        fit.FontScale <= 0 || fit.Lamp.X + halo > brand || fit.Lamp.Y != start.Y ||
                        fit.Lamp.X - halo <= start.X + width * fit.FontScale)
                        throw new InvalidOperationException("Title lamp must clear both the label and commands.");
                }
            }
            var priorWake = -1f;
            for (var sample = 0; sample <= 32; sample++)
            {
                var progress = sample / 32f;
                var (wake, core, headGlow) = XaiverFloatingRunLight.Trail(progress);
                if (wake < priorWake || wake is < 0 or > 1 || core is < 0 or > 1 ||
                    headGlow is < 0 or > .58f || (progress <= .82f && headGlow != 0) ||
                    (sample == 0 && wake != 0) || (sample == 32 && (wake != 1 || headGlow < .57f)))
                    throw new InvalidOperationException("The floating highlight must have a fading tail and one bounded leading highlight.");
                priorWake = wake;
            }
            foreach (var mode in new[] { XaiverFloatingMode.Auto, XaiverFloatingMode.Manual, XaiverFloatingMode.Off })
            {
                var period = XaiverFloatingRunLight.Period(mode);
                var sides = 0;
                var first = Vector2.Zero;
                var previous = Vector2.Zero;
                for (var frame = 0; frame <= 256; frame++)
                {
                    var stroke = XaiverFloatingRunLight.Trace(points, size, scale, mode, period * frame / 256);
                    if (Math.Abs(stroke - Math.Max(2.3f, 3.1f * scale)) > .001f) throw new InvalidOperationException("All modes must display the same thicker runner.");
                    for (var i = 0; i < points.Length; i++)
                    {
                        var q = points[i];
                        var edge = Vector2.Min(q, size - q);
                        if (!float.IsFinite(q.X + q.Y) || Math.Min(edge.X, edge.Y) < stroke * .5f ||
                            i > 0 && Vector2.Distance(q, points[i - 1]) > 3.7f * scale)
                            throw new InvalidOperationException("Runner cut across the window, broke or reached the clip.");
                    }
                    var head = points[^1];
                    if (head.X < 3 * scale) sides |= 1;
                    if (head.Y < 3 * scale) sides |= 2;
                    if (head.X > size.X - 3 * scale) sides |= 4;
                    if (head.Y > size.Y - 3 * scale) sides |= 8;
                    if (frame == 0) first = head;
                    else if (Vector2.Distance(head, previous) > 7 * scale)
                        throw new InvalidOperationException("Runner jumped instead of following the rim.");
                    previous = head;
                }
                if (sides != 15 || Vector2.Distance(first, previous) > .01f)
                    throw new InvalidOperationException("The runner must travel all four sides and wrap smoothly.");
            }
        }
    }
}


// The default editor fits four visible columns at ordinary desktop sizes,
// clamps to the actual viewport on smaller displays, including scaled UI.
foreach (var (viewport, em, scale) in new (Vector2, float, float)[]
{
    (new(1920, 1080), 18, 1), (new(2560, 1440), 22, 1.25f),
    (new(1280, 720), 18, 1), (new(800, 600), 22, 1.5f)
})
{
    var logical = XaiverTimelineWindowFit.Measure(viewport, em, scale);
    var pixels = logical * scale;
    if (pixels.X > viewport.X - 24 || pixels.Y > viewport.Y - 24 ||
        pixels.X <= 0 || pixels.Y <= 0 ||
        (viewport.X >= 1920 && pixels.X < 81 * em + 108 * scale))
        throw new InvalidOperationException($"Default timeline window fit failed for {viewport} at {scale}.");
}
Console.WriteLine("PASS: timeline editor default four-column fit and viewport bounds.");

// Audit each family against every other family in both modes, including the
// trademark Amethyst skin and intentionally pinned overall swatch colors.
foreach (var mode in new[] { AppearanceCatalog.Day, AppearanceCatalog.Night })
foreach (var accent in new uint[] { 0, 0xBEA6F4, 0xFFFFFF, 0x000001, 0xF4BA11, 0x174FB2, 0xF0B5C6, 0x9ED5A9 })
{
    var presets = AppearanceCatalog.Themes.Select(t => AppearanceCatalog.ResolveDisplay(t.Family, mode, accent)).ToArray();
    double closest = double.MaxValue;
    string pair = "";
    for (var i = 0; i < presets.Length; i++)
    for (var j = i + 1; j < presets.Length; j++)
    {
        var a = presets[i]; var b = presets[j];
        var difference = ColorGap(a.Background, b.Background) + ColorGap(a.SecondaryBackground, b.SecondaryBackground)
            + ColorGap(a.TertiaryBackground, b.TertiaryBackground) + ColorGap(a.Separator, b.Separator);
        if (difference < closest) { closest = difference; pair = $"{a.Name} / {b.Name}"; }
        if (difference < (accent == 0 ? .34 : .17))
            throw new InvalidOperationException($"Themes lose distinction (mode {mode}, accent {accent:X6}): {pair}, {difference:F3}");
    }
    Console.WriteLine($"AUDIT: mode={mode}, pinned={accent:X6}: closest={pair}, delta={closest:F3}");
}

var titleContrastMin = double.MaxValue;
var titleContrastCase = "";
foreach (var preset in appearances)
foreach (var accent in new uint[] { 0, 0xBEA6F4, 0xFFFFFF, 0x000001, 0xF4BA11, 0x174FB2, 0xF0B5C6, 0x9ED5A9 })
foreach (var density in new[] { 0f, .4f, .65f, 1f })
{
    var themed = AppearanceCatalog.ResolveDisplay(preset.Name, 0, accent);
    foreach (var surface in new[] { themed.Background, themed.SecondaryBackground })
    foreach (var scene in new[] { XaiverColor.Black, XaiverColor.White })
    {
        var color = XaiverSurfaceStyle.Composite(surface, scene, XaiverSurfaceStyle.ControlOpacity(density, themed.IsLight));
        var contrast = XaiverColor.ContrastRatio(themed.Label, color);
        if (contrast >= titleContrastMin) continue;
        titleContrastMin = contrast;
        titleContrastCase = $"{preset.Name} accent={accent:X6} density={density:F2}";
    }
}
if (titleContrastMin < 4.5) throw new InvalidOperationException($"Title contrast below target: {titleContrastCase} ({titleContrastMin:F2})");
Console.WriteLine($"AUDIT: title contrast lowest {titleContrastMin:F2} for {titleContrastCase}");
