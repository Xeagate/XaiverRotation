using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.ManagedFontAtlas;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class FloatingControlWindow : Window
{
    private const string Title = "XaiverRotation";
    private const string AutoTargetPopup = "##XaiverAutoTargetChoices";
    private static readonly string VersionLabel = "v" + (typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "?");
    private uint Gold => Palette(0xFF6CA6C5, appearance.Look.Separator, .9f);
    private uint SoftGold => Palette(0xAA497C9D, appearance.Look.Separator, .52f);
    private uint Lavender => Palette(0xFFECC6DB, Metallic && appearance.Look.IsLight ? appearance.Look.Label : appearance.Look.Accent, .94f);
    private uint Ink => Palette(0xFFF6EDF2, appearance.Look.Label, 1f);
    private uint MutedInk => Palette(0xFFE6C8DA,
        XaiverColor.Lerp(appearance.Look.SecondaryInk, appearance.Look.Label, .28f), 1f);
    private float SurfaceDensity => XaiverFloatingGlass.Density(configuration.FloatingControlDensity);
    private bool Metallic => configuration.FloatingFollowTheme && appearance.Look.IsMetallic;
    private bool Ornate => !configuration.FloatingFollowTheme;

    private uint Palette(uint legacy, XaiverColor color, float alpha) =>
        AppearanceCatalog.FloatingColor(configuration.FloatingFollowTheme, legacy, color, alpha);

    private static uint WithOpacity(uint color, float alpha) =>
        (color & 0x00FFFFFFu) | ((uint)MathF.Round(Math.Clamp(alpha, 0, 1) * 255) << 24);

    private static readonly string[] Modes = ["自動", "手動", "關閉"];
    private static readonly XaiverTargetPriority[] HeaderPriorities =
    [
        XaiverTargetPriority.HighestHp, XaiverTargetPriority.LowestHp,
        XaiverTargetPriority.HighestHpPercent, XaiverTargetPriority.LowestHpPercent,
    ];
    private readonly Configuration configuration;
    private readonly CombatAutoRotation rotation;
    private readonly XaiverAppearance appearance;
    private readonly Action<bool> startRotation;
    private readonly Action openSettings;
    private readonly Action hide;
    internal IFontHandle? OverlayFont { private get; set; }
    private IFontHandle? pushedFont;
    private XaiverFloatingLayout? preparedLayout;
    private bool preparedCollapsed;
    private uint autoTargetPopupJob;
    private XaiverFloatingDrag drag;

    internal FloatingControlWindow(Configuration configuration, CombatAutoRotation rotation, XaiverAppearance appearance,
        Action<bool> startRotation, Action openSettings, Action hide) : base(Title + "###XaiverFloatingControl")
    {
        this.configuration = configuration;
        this.rotation = rotation;
        this.appearance = appearance;
        this.startRotation = startRotation;
        this.openSettings = openSettings;
        this.hide = hide;
        Flags = ImGuiWindowFlags.NoTitleBar |
                ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoBackground;
        UpdateInteractionFlags();
    }

    public override void PreDraw()
    {
        if (OverlayFont is { Available: true } font)
        {
            font.Push();
            pushedFont = font;
        }
        var style = ImGui.GetStyle();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, style.WindowPadding * .7f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * .8f);
        var collapsed = configuration.FloatingControlCollapsed;
        var layout = Measure(collapsed, appearance.Scale, ImGui.GetStyle().WindowPadding);
        ApplyConstraints(layout);
        // Apply the size before Begin so a mode change reserves and clips to the right height,
        // even while locked, without allowing the previous layout's bounds to win for a frame.
        Size = preparedLayout != layout || preparedCollapsed != collapsed ? SavedSize(layout, collapsed) / ValidGlobalScale() : null;
        SizeCondition = ImGuiCond.Always;
        preparedLayout = layout;
        preparedCollapsed = collapsed;
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(2);
        pushedFont?.Pop();
        pushedFont = null;
    }

    public override bool DrawConditions() => XaiverOverlayVisibilityCondition.Allows(configuration.FloatingVisibility, IsOpen);

    public override void Draw()
    {
        if (preparedLayout is not { } layout) return;
        var locked = configuration.FloatingControlLocked;
        if (drag.Update(ImGui.GetMousePos(), ImGui.IsMouseDown(ImGuiMouseButton.Left), locked) is { } position)
        {
            ImGui.SetWindowPos(position, ImGuiCond.Always);
        }

        var collapsed = preparedCollapsed;
        if (!locked && !ImGui.IsMouseDown(ImGuiMouseButton.Left) && !collapsed)
            SaveExpandedSize(layout);

        DrawFrame(layout);

        var left = ImGui.GetCursorPosX();
        var top = ImGui.GetCursorPosY() + layout.ContentTopInset(ImGui.GetWindowSize().Y);
        ImGui.SetCursorPosY(top);
        if (collapsed)
        {
            DrawCompactRow(layout);
            if (IsOpen && configuration.FloatingControlCollapsed)
                DrawRunIndicator(null, layout.Scale);
            return;
        }

        DrawExpandedHeader(layout, out var lamp);
        if (IsOpen && !configuration.FloatingControlCollapsed)
        {
            var headerBottom = top + layout.HeaderHeight;
            ImGui.SetCursorPos(new Vector2(left, layout.RailTop(headerBottom)));
            DrawModes(layout, ImGui.GetContentRegionAvail().X, expanded: true);
            DrawRunIndicator(lamp, layout.Scale);
        }
    }

    private void DrawFrame(XaiverFloatingLayout layout)
    {
        var scale = layout.Scale;
        var draw = ImGui.GetWindowDrawList();
        using var chrome = XaiverWindowSurface.OpenWindowChromeClip(draw);
        if (!chrome.Active) return;
        var start = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var end = start + size;
        var radius = Math.Min(23 * scale, size.Y * .45f);
        var panelMin = start + new Vector2(2 * scale);
        var panelMax = end - new Vector2(2 * scale);
        var panelTint = Palette(0xFF130D14u, appearance.Look.Background, 1f);
        // The small panel uses an independent alpha; no capture, opaque wash, or global UI fade.
        draw.AddRectFilled(panelMin, panelMax, WithOpacity(panelTint, XaiverFloatingGlass.Panel(SurfaceDensity)), radius);
        var outerInset = new Vector2(3 * scale);
        var innerInset = new Vector2(7 * scale);
        var outerMin = start + outerInset;
        var outerMax = end - outerInset;
        var innerMin = start + innerInset;
        var innerMax = end - innerInset;
        // A dark keyline behind both rims works without sampling the scene or changing the panel bounds.
        if (!Metallic) Outline(outerMin, outerMax, 0xDF0B070Du, radius, 3.2f * scale);
        Outline(outerMin, outerMax, Gold, radius, 1.25f * scale);
        if (!Metallic) Outline(innerMin, innerMax, 0x9E0B070Du, radius - 4 * scale, 2.4f * scale);
        Outline(innerMin, innerMax, SoftGold, radius - 4 * scale, scale);
        if (Metallic)
            XaiverWindowSurface.DrawTechnologyTrim(draw, panelMin, panelMax, radius, scale,
                appearance.Look, start.Y + 7 * scale);
        var middle = start.X + size.X * .5f;
        if (Ornate)
        {
            Ornament(new Vector2(middle, start.Y + 7 * scale), scale, size.X);
            Ornament(new Vector2(middle, end.Y - 7 * scale), scale, size.X);
        }
        else
        {
            var contentTop = ImGui.GetCursorPosY() + layout.ContentTopInset(size.Y);
            var (inset, unit, stroke) = XaiverFloatingCrest.Fit(layout, preparedCollapsed, size, contentTop);
            if (unit == 0) return;
            var look = appearance.Look;
            var paths = XaiverFloatingCrest.For(AppearanceCatalog.FamilyOf(look.Name));
            // Preserve the theme hue while darkening pale accents on light surfaces.
            var accent = XaiverColor.Lerp(look.Accent, look.Label, look.IsLight ? .38f : .10f);
            var edge = XaiverColor.Lerp(look.Separator, accent, .4f);
            var primary = accent.WithAlpha(.96f).ToAbgr();
            var secondary = edge.WithAlpha(.86f).ToAbgr();
            for (var i = 0; i < paths.Length; i++)
            {
                var path = paths[i];
                var color = i == 0 ? primary : secondary;
                for (var j = 1; j < path.Length; j++)
                {
                    var a = path[j - 1] * unit;
                    var b = path[j] * unit;
                    draw.AddLine(new Vector2(middle + a.X, start.Y + inset + a.Y),
                        new Vector2(middle + b.X, start.Y + inset + b.Y), color, stroke);
                    draw.AddLine(new Vector2(middle + a.X, end.Y - inset - a.Y),
                        new Vector2(middle + b.X, end.Y - inset - b.Y), color, stroke);
                }
            }
        }
    }

    // Paint last, after all three buttons can change the mode and outside the body clip.
    // No widgets, hit regions, or changes to the floating layout.
    private void DrawRunIndicator(Vector2? titleLamp, float scale)
    {
        var draw = ImGui.GetWindowDrawList();
        using var chrome = XaiverWindowSurface.OpenWindowChromeClip(draw);
        if (!chrome.Active) return;
        var start = ImGui.GetWindowPos();
        var enabled = rotation.IsEnabled;
        var mode = enabled ? rotation.SelectedMode : XaiverFloatingMode.Off;
        var time = ImGui.GetTime();
        var pulse = XaiverFloatingRunLight.Pulse(enabled, time);
        var (color, opacity) = XaiverFloatingRunLight.Lamp(mode, pulse);
        Span<Vector2> edge = stackalloc Vector2[XaiverFloatingRunLight.Samples];
        var stroke = XaiverFloatingRunLight.Trace(edge, ImGui.GetWindowSize(), scale, mode, time);
        if (stroke > 0)
        {
            // Three nested strokes yield a fading wake and a crisp bright leading edge.
            // No whole-frame flash; the main mode tint remains readable on every theme.
            var keyline = mode switch
            {
                XaiverFloatingMode.Manual => 0xDC0B0B16u,
                XaiverFloatingMode.Auto => 0xDC0B160Cu,
                _ => 0xDC0C0C0Cu,
            };
            for (var i = 1; i < edge.Length; i++)
            {
                var (wake, core, head) = XaiverFloatingRunLight.Trail(i / (float)(edge.Length - 1));
                var a = start + edge[i - 1];
                var b = start + edge[i];
                draw.AddLine(a, b, WithOpacity(keyline, wake * .7f), stroke + 1.6f * scale);
                draw.AddLine(a, b, WithOpacity(color, wake), stroke * (.48f + .52f * core));
                if (head > 0)
                    draw.AddLine(a, b, WithOpacity(0xFFFFFFFFu, head), Math.Max(.95f, .85f * scale));
            }
        }

        if (titleLamp is not { } lamp) return;
        var (haloRadius, rimRadius, coreRadius) = XaiverFloatingRunLight.TitleRadii(pulse, scale);
        if (enabled)
            draw.AddCircleFilled(lamp, haloRadius, WithOpacity(color, .15f + .22f * pulse), 20);
        draw.AddCircleFilled(lamp, rimRadius, 0xF4121513u, 20);
        draw.AddCircleFilled(lamp, coreRadius, WithOpacity(color, opacity), 20);
    }

    private void DrawCompactRow(XaiverFloatingLayout layout)
    {
        var railWidth = layout.AvailableCompactRailWidth(ImGui.GetContentRegionAvail().X);
        if (DrawCompactIcon(layout) || !IsOpen) return;

        ImGui.SameLine(0, layout.Gap);
        DrawModes(layout, railWidth);
        // The last mode's hit rect ends at the inside edge of the rail.
        ImGui.SameLine(0, layout.Gap + layout.ModeRailInset);
        DrawCompactPullToggle(layout);
        ImGui.SameLine(0, layout.Gap);
        DrawLockToggle(layout);
    }

    private bool DrawCompactIcon(XaiverFloatingLayout layout)
    {
        var start = ImGui.GetCursorScreenPos();
        var hitSize = new Vector2(layout.CompactIconWidth, layout.HeaderHeight);
        var clicked = ImGui.InvisibleButton("##CompactExpand", hitSize);
        CaptureHeaderDrag();

        // The square art uses the same hit area as before; the visible border follows
        // its edges without clipping the corners or intruding into the mode rail.
        var center = start + hitSize * .5f;
        var halfArtwork = new Vector2(layout.CompactArtworkSide * .5f);
        var halfFrame = new Vector2(XaiverFloatingRunLight.PortraitHalfFrame(layout));
        var draw = ImGui.GetWindowDrawList();
        var mode = rotation.IsEnabled ? rotation.SelectedMode : XaiverFloatingMode.Off;
        var pulse = XaiverFloatingRunLight.Pulse(rotation.IsEnabled, ImGui.GetTime());
        var (tint, opacity) = XaiverFloatingRunLight.Lamp(mode, pulse);
        var rim = WithOpacity(tint, opacity);
        // The opaque inner square and artwork are painted last, masking the entire centre.
        var backing = ImGui.IsItemHovered() || ImGui.IsItemFocused() ? 0xFF594054u : 0xFF160F18u;
        draw.AddRectFilled(center - halfFrame, center + halfFrame, backing);
        draw.AddRectFilled(center - halfFrame, center + halfFrame, rim);
        draw.AddRectFilled(center - halfArtwork, center + halfArtwork,
            Palette(0xFF281A2Au, appearance.Look.SecondaryBackground, 1));
        DrawArtwork(center, layout.CompactArtworkSide);
        if (ImGui.IsItemHovered())
            Tooltip(configuration.FloatingControlLocked ? "點擊圖示展開；右鍵可開啟設定。" :
                "點擊圖示展開；也可拖曳移動，或按右鍵開啟設定。");
        DrawHeaderMenu();
        if (!clicked || drag.WasDragged) return false;
        SetCollapsed(false, layout);
        return true;
    }

    private void DrawExpandedHeader(XaiverFloatingLayout layout, out Vector2 lamp)
    {
        const float preferredTitle = 1f, preferredStatus = 1f;
        var titleWidth = ImGui.CalcTextSize(Title).X;
        var labelWidth = HeaderLabelWidth(layout.Scale);
        var (brand, command) = layout.ExpandedHeader(ImGui.GetContentRegionAvail().X, labelWidth);
        var start = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton("XaiverRotation##Move", new Vector2(brand, layout.HeaderHeight));
        CaptureHeaderDrag();

        var middle = start.Y + layout.HeaderHeight * .5f;
        var side = layout.ExpandedArtworkSide;
        DrawArtwork(new Vector2(start.X + side * .5f, middle), side);
        var textX = start.X + layout.ExpandedTextOffset;
        var textWidth = brand - layout.ExpandedTextOffset - layout.ExpandedTextEndPadding;
        var title = new Vector2(textX, middle - layout.HeaderHeight * .24f);
        var fit = XaiverFloatingRunLight.Title(title, titleWidth, textWidth, preferredTitle, layout.Scale);
        lamp = fit.Lamp;
        DrawLeft(Title, title, Ink, fit.FontScale);
        var selectedMode = rotation.SelectedMode;
        var isAuto = selectedMode == XaiverFloatingMode.Auto;
        var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var canUseStatus = job != 0 && rotation.ActiveJob == job &&
            Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.Transitioning && !Plugin.ViewingCutscene;
        var canCyclePriority = isAuto && canUseStatus;
        var isManual = selectedMode == XaiverFloatingMode.Manual;
        var canCycleArea = isManual && canUseStatus &&
            XaiverRoleLab.Find(job).Capability == XaiverJobCapability.ManualStart && configuration.RotationEnabledFor(job);
        var hovered = ImGui.IsItemHovered();
        var mouse = ImGui.GetMousePos();
        var overAutoStatus = canCyclePriority && hovered && mouse.X >= textX && mouse.Y >= middle;
        var overManualStatus = canCycleArea && hovered && mouse.X >= textX && mouse.Y >= middle;
        var priority = Plugin.AutoTargetPriority;
        if (clicked && overAutoStatus && !drag.WasDragged)
        {
            var next = XaiverFloatingTargetStatus.Next(priority, configuration.TargetOptionsFor(job));
            if (rotation.TrySetAutoTargetPriority(job, next)) priority = next;
        }
        // A status click changes the shared AoE permission, never the targeting mode.
        if (clicked && overManualStatus && !drag.WasDragged)
            rotation.TrySetAreaPreference(configuration, job, !rotation.AreaPreferenceFor(configuration, job));
        var modeText = isAuto ? XaiverFloatingTargetStatus.Label(priority) : "目前：" + Modes[(int)selectedMode];
        if (canCycleArea)
            modeText += "・" + (rotation.AreaPreferenceFor(configuration, job) ? "群體開" : "群體關") +
                (rotation.PendingAreaMode.HasValue ? "…" : "");
        // A forced narrower external viewport may constrain the window despite its minimum.
        // Keep the CJK font readable in that exceptional case, with a full text tooltip.
        var visibleMode = FitReadableLabel(modeText, textWidth);
        DrawLeft(visibleMode, new Vector2(textX, middle + layout.HeaderHeight * .24f),
            overAutoStatus || overManualStatus ? Lavender : MutedInk, preferredStatus);
        if (hovered && visibleMode != modeText)
            Tooltip(modeText);
        else if (overAutoStatus)
            Tooltip("點一下切換選敵優先順序。");
        else if (overManualStatus)
            Tooltip(rotation.PendingAreaMode.HasValue ? "待套用：目前動作結束後切換。再次點擊可更改選擇。" :
                "點一下開關全職業群體功能：3 個以上有效敵人才自動群攻，不改變手動選敵。");
        else if (hovered)
            Tooltip(configuration.FloatingControlLocked ? $"{Title} {VersionLabel}\n{rotation.Status}\n位置與大小已鎖定。" :
                $"{Title} {VersionLabel}\n{rotation.Status}\n拖曳標題可移動；可拖曳右下角縮放。");
        DrawHeaderMenu();

        ImGui.SameLine(0, layout.Gap);
        DrawCommandGroup(layout, command);
    }

    private void DrawCommandGroup(XaiverFloatingLayout layout, float commandWidth)
    {
        var scale = layout.Scale;
        var start = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        var inset = layout.ExpandedCommandInset;
        var min = start + new Vector2(0, inset);
        var max = start + new Vector2(3 * commandWidth, layout.HeaderHeight - inset);
        var radius = (max.Y - min.Y) * .5f;
        DrawControlFill(min, max, radius, Palette(0xAF281A2Au, appearance.Look.SecondaryBackground, .66f), scale);
        DrawControlRim(min, max, Gold, radius, scale);
        for (var i = 0; i < 3; i++)
        {
            if (i > 0)
            {
                ImGui.SameLine(0, 0);
                var x = start.X + i * commandWidth;
                draw.AddLine(new Vector2(x, min.Y + 6 * scale), new Vector2(x, max.Y - 6 * scale), SoftGold, scale);
            }

            var size = new Vector2(commandWidth, layout.HeaderHeight);
            var at = ImGui.GetCursorScreenPos();
            ImGui.PushID(i);
            var clicked = ImGui.InvisibleButton("##FloatingCommand", size);
            ImGui.PopID();
            var hovered = ImGui.IsItemHovered() || ImGui.IsItemFocused();
            var center = at + size * .5f;
            if (hovered)
            {
                draw.AddRectFilled(at + new Vector2(3 * scale, 7 * scale), at + size - new Vector2(3 * scale, 7 * scale),
                    Palette(0x8848384Bu, appearance.Look.TertiaryBackground, .85f), 6 * scale);
                Tooltip(i == 0 ? "設定（右鍵可鎖定位置）" : i == 1 ? "縮小" : "關閉懸浮窗");
            }
            var ink = Ink;
            DrawGlyphBacking(center, scale, ink);
            if (i == 0)
            {
                DrawGear(center, scale, ink);
                DrawHeaderMenu("##FloatingCommandOptions");
                if (clicked) openSettings();
            }
            else if (i == 1)
            {
                draw.AddTriangleFilled(center + new Vector2(-5 * scale, -2.5f * scale),
                    center + new Vector2(5 * scale, -2.5f * scale), center + new Vector2(0, 3.5f * scale), ink);
                if (clicked) SetCollapsed(true, layout);
            }
            else
            {
                var offset = new Vector2(6 * scale);
                var other = new Vector2(offset.X, -offset.Y);
                draw.AddLine(center - offset, center + offset, ink, 2.1f * scale);
                draw.AddLine(center - other, center + other, ink, 2.1f * scale);
                if (clicked) hide();
            }
        }
    }

    private static void DrawGear(Vector2 center, float scale, uint ink)
    {
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircle(center, 5.6f * scale, ink, 24, 3.2f * scale);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.PI / 4;
            var ray = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * scale;
            draw.AddLine(center + ray * 5.8f, center + ray * 8.5f, ink, 3.4f * scale);
        }
    }

    // Independent from Auto/Manual/Off. Include the job in the ID so a switch mid-click cancels it.
    private void DrawCompactPullToggle(XaiverFloatingLayout layout)
    {
        var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var active = configuration.SelectedPullFor(job);
        var allowed = job != 0 && (active || rotation.MayConfigureAutoTarget(job));
        var scale = layout.Scale;
        Vector2 center;
        ImGui.BeginDisabled(!allowed);
        try
        {
            if (Pill("主動攻擊##FloatingSelectedPull" + job, layout.ActionWidth, layout.HeaderHeight, scale, out center)
                && allowed && Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == job)
            {
                configuration.SetSelectedPullFor(job, !active);
                active = configuration.SelectedPullFor(job);
            }
        }
        finally { ImGui.EndDisabled(); }

        var draw = ImGui.GetWindowDrawList();
        var color = active ? Lavender : allowed ? MutedInk : WithOpacity(MutedInk, .45f);
        var line = Math.Max(1f, 1.6f * scale);
        DrawGlyphBacking(center, scale, color);
        draw.AddCircle(center, 6.3f * scale, color, 24, line);
        for (var i = 0; i < 4; i++)
        {
            var ray = (i % 2 == 0 ? Vector2.UnitX : Vector2.UnitY) * (i < 2 ? scale : -scale);
            draw.AddLine(center + 4.4f * ray, center + 8.5f * ray, color, line);
        }
        if (active)
            draw.AddCircleFilled(center, 2.5f * scale, color, 16);
        else
        {
            var slash = new Vector2(6.6f, 6.6f) * scale;
            draw.AddLine(center - slash, center + slash, color, line);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Tooltip($"主動攻擊（主動開怪）：{(active ? "開啟" : "關閉")}\n" +
                "依職業記住設定。循環啟動後，每場只對你已選的敵人開怪，倒數時等待。" +
                (!allowed ? "\n目前無法啟用。" : Plugin.IsTraining ? "\n練習模式只提示，不會出手。" : ""));
    }

    private void DrawLockToggle(XaiverFloatingLayout layout)
    {
        var scale = layout.Scale;
        if (Pill("##FloatingLock", layout.ActionWidth, layout.HeaderHeight, scale, out var lockCenter))
        {
            ToggleLock();
        }
        DrawLock(lockCenter, layout.CompactUtilityGlyphScale, configuration.FloatingControlLocked);
        if (ImGui.IsItemHovered())
            Tooltip(configuration.FloatingControlLocked ? "解除位置與大小鎖定" : "鎖定位置與大小");
    }

    private void DrawHeaderMenu(string id = "##FloatingHeaderOptions")
    {
        if (!ImGui.BeginPopupContextItem(id)) return;
        if (ImGui.MenuItem("開啟設定")) openSettings();
        if (ImGui.MenuItem(configuration.FloatingControlLocked ? "解除位置與大小鎖定" : "鎖定位置與大小")) ToggleLock();
        if (ImGui.MenuItem("隱藏懸浮窗")) hide();
        ImGui.EndPopup();
    }

    private void ToggleLock()
    {
        configuration.FloatingControlLocked = !configuration.FloatingControlLocked;
        UpdateInteractionFlags();
        configuration.Save();
    }

    private void SetCollapsed(bool collapsed, XaiverFloatingLayout layout)
    {
        if (collapsed && !configuration.FloatingControlLocked) SaveExpandedSize(layout);
        configuration.FloatingControlCollapsed = collapsed;
        configuration.Save();
    }

    private void DrawArtwork(Vector2 center, float side)
    {
        var radius = new Vector2(side * .5f);
        if (Plugin.Textures.GetFromManifestResource(typeof(Plugin).Assembly, Plugin.BrandArtworkResource)
                .TryGetWrap(out var icon, out _))
            ImGui.GetWindowDrawList().AddImage(icon.Handle, center - radius, center + radius,
                Vector2.Zero, Vector2.One, 0xFFFFFFFFu);
        else
            DrawCentered("X", center, Lavender);
    }

    private void DrawModes(XaiverFloatingLayout layout, float width, bool expanded = false)
    {
        var scale = layout.Scale;
        var start = ImGui.GetCursorScreenPos();
        var height = layout.RailHeight;
        var end = start + new Vector2(width, height);
        DrawControlFill(start, end, height * .5f, Palette(0xA4211423u, appearance.Look.SecondaryBackground, .64f), scale);
        DrawControlRim(start, end, Gold, height * .5f, scale);

        var selected = rotation.SelectedMode;
        var inset = layout.ModeRailInset;
        var cellWidth = Math.Max(1, (width - 2 * inset) / Modes.Length);
        for (var i = 0; i < Modes.Length; ++i)
        {
            if (i > 0) ImGui.SameLine(0, 0);
            else ImGui.SetCursorPosX(ImGui.GetCursorPosX() + inset);
            var min = ImGui.GetCursorScreenPos();
            var max = min + new Vector2(cellWidth, height);
            var mode = (XaiverFloatingMode)i;
            var leftClicked = ImGui.InvisibleButton(Modes[i] + "##Mode", new Vector2(cellWidth, height));
            var rightClicked = mode == XaiverFloatingMode.Auto && ImGui.IsItemClicked(ImGuiMouseButton.Right);
            if (leftClicked && mode != selected)
            {
                if (mode == XaiverFloatingMode.Off) rotation.Stop();
                else startRotation(mode == XaiverFloatingMode.Auto);
                selected = rotation.SelectedMode;
            }
            if (rightClicked && Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId is uint job &&
                rotation.MayConfigureAutoTarget(job))
            {
                autoTargetPopupJob = job;
                ImGui.OpenPopup(AutoTargetPopup);
            }
            var highlight = mode == selected;
            DrawRailSegment(min, max, height, cellWidth, scale, inset, highlight, ImGui.IsItemHovered(), ImGui.IsItemFocused(),
                neutral: mode == XaiverFloatingMode.Off);
            var center = (min + max) * .5f;
            var color = highlight ? SelectedRailInk(mode == XaiverFloatingMode.Off) : MutedInk;
            if (!expanded)
            {
                if (!highlight) DrawGlyphBacking(center, scale, color);
                DrawCompactMode(mode, center, scale, color);
            }
            else
            {
                var labelScale = FitLabel(Modes[i], cellWidth - 8 * scale, 1.04f);
                var textWidth = ImGui.CalcTextSize(Modes[i]).X * labelScale;
                var powerScale = 1.22f * scale;
                var iconWidth = 12 * powerScale;
                var gap = 6 * scale;
                if (mode == XaiverFloatingMode.Off && cellWidth >= textWidth + iconWidth + gap + 8 * scale)
                {
                    DrawPower(center - new Vector2((textWidth + gap) * .5f, 0), powerScale, color);
                    center.X += (iconWidth + gap) * .5f;
                }
                DrawCentered(Modes[i], center, color, labelScale);
            }
            if (ImGui.IsItemHovered())
            {
                var help = mode switch
                {
                    XaiverFloatingMode.Auto => "左鍵切換為自動；右鍵開啟選敵選單。進戰後保留有效目標，確認原敵人超出最大射程、死亡、消失或不可選時才重拾已交戰的敵人。",
                    XaiverFloatingMode.Manual => "進入 PvE 戰鬥後，對你選取的敵對目標施放循環技能。",
                    _ => "解除預備並停止自動施放循環技能。",
                };
                if (!expanded) help = $"{Modes[i]}：{help}";
                Tooltip(highlight && mode != XaiverFloatingMode.Off ? $"{rotation.Status}\n{help} 戰前開怪由「主動攻擊」另外控制。" : help);
            }
        }

        DrawAutoTargetChoices();
    }

    // Draw-only marks: the existing invisible buttons still own left/right clicks, focus and help.
    private static void DrawCompactMode(XaiverFloatingMode mode, Vector2 center, float scale, uint color)
    {
        var draw = ImGui.GetWindowDrawList();
        Vector2 At(float x, float y) => center + new Vector2(x, y) * scale;
        switch (mode)
        {
            case XaiverFloatingMode.Auto:
                draw.AddTriangleFilled(At(-5, -8), At(8, 0), At(-5, 8), color);
                break;
            case XaiverFloatingMode.Manual:
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    var factor = sign * scale;
                    foreach (var point in XaiverManualIcon.Arc)
                        draw.PathLineTo(center + point * factor);
                    draw.PathStroke(color, ImDrawFlags.None, XaiverManualIcon.Weight * scale);
                    draw.AddTriangleFilled(center + XaiverManualIcon.Tip * factor, center + XaiverManualIcon.Inner * factor,
                        center + XaiverManualIcon.Outer * factor, color);
                }
                break;
            case XaiverFloatingMode.Off:
                DrawPower(center, 1.22f * scale, color);
                break;
        }
    }

    private void DrawAutoTargetChoices()
    {
        if (!ImGui.BeginPopup(AutoTargetPopup)) return;
        try
        {
            var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
            if (job == 0 || job != autoTargetPopupJob || !rotation.MayConfigureAutoTarget(job))
            {
                ImGui.CloseCurrentPopup();
                return;
            }

            ImGui.TextUnformatted("自動選敵");
            ImGui.TextDisabled("首次或未選敵時依此排序；勾選啟用，點名稱切換");
            ImGui.Separator();
            foreach (var (priority, label) in XaiverSettingsChoices.AutoTargetChoices)
            {
                var options = configuration.TargetOptionsFor(job);
                var enabled = XaiverAutoTargetPolicy.Allows(options, priority);
                var lastEnabled = enabled && !XaiverAutoTargetPolicy.TryChange(options, priority, false, out _);
                ImGui.PushID((int)priority);
                ImGui.BeginDisabled(lastEnabled);
                if (ImGui.Checkbox("##啟用", ref enabled))
                    rotation.TrySetAutoTargetOption(job, priority, enabled);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Tooltip(lastEnabled ? "至少保留一種選敵方式。" : $"啟用或關閉：{label}");
                ImGui.EndDisabled();

                ImGui.SameLine();
                var current = Plugin.AutoTargetPriority;
                var rowEnabled = XaiverAutoTargetPolicy.Allows(configuration.TargetOptionsFor(job), priority);
                ImGui.BeginDisabled(!rowEnabled);
                if (ImGui.Selectable(label, priority == current))
                    rotation.TrySetAutoTargetPriority(job, priority);
                ImGui.EndDisabled();
                ImGui.PopID();
            }
        }
        finally { ImGui.EndPopup(); }
    }

    private void DrawRailSegment(Vector2 min, Vector2 max, float height, float cellWidth, float scale, float inset,
        bool highlight, bool hovered, bool focused, bool neutral = false)
    {
        var draw = ImGui.GetWindowDrawList();
        if (highlight || hovered || focused)
        {
            var pillMin = min + new Vector2(2 * scale, inset);
            var pillMax = max - new Vector2(2 * scale, inset);
            if (Metallic)
            {
                var look = appearance.Look;
                var radius = height * .5f;
                var fillToken = neutral ? XaiverColor.FromHex(look.IsLight ? 0xCDCDCDu : 0x383838u)
                    : highlight ? look.Accent : look.TertiaryBackground;
                var rim = neutral ? XaiverColor.FromHex(look.IsLight ? 0x848484u : 0x6D6D6Du)
                    : highlight || focused ? look.Separator : look.Separator.WithAlpha(.45f);
                draw.AddRectFilled(pillMin, pillMax, fillToken.WithAlpha(highlight
                    ? XaiverFloatingGlass.Selection(SurfaceDensity) : XaiverFloatingGlass.Hover(SurfaceDensity)).ToAbgr(), radius);
                Outline(pillMin, pillMax, rim.ToAbgr(), radius);
                return;
            }
            var highlightBackground = XaiverColor.Lerp(appearance.Look.TertiaryBackground, appearance.Look.Accent, .40f);
            var fill = highlight
                ? Palette(0xDB864C73u, highlightBackground, .86f)
                : Palette(0x99413244, appearance.Look.Fill, .58f);
            if (highlight)
                DrawControlFill(pillMin, pillMax, height * .5f, fill, scale, selected: true);
            else
                draw.AddRectFilled(pillMin, pillMax, WithOpacity(fill, XaiverFloatingGlass.Hover(SurfaceDensity)), height * .5f);
            if (highlight)
            {
                Outline(pillMin - new Vector2(scale), pillMax + new Vector2(scale), Palette(0x887F3CF0, appearance.Look.Accent, .43f), height * .5f, 3 * scale);
                Outline(pillMin, pillMax, Palette(0xFFF388E9, appearance.Look.Accent, .95f), height * .5f, 1.4f * scale);
                draw.AddLine(new Vector2(pillMin.X + cellWidth * .26f, pillMax.Y - scale),
                    new Vector2(pillMin.X + cellWidth * .68f, pillMax.Y - scale), Palette(0xAAFAD1FF, appearance.Look.Label, .63f), scale);
            }
            else if (focused) Outline(pillMin, pillMax, Lavender, height * .5f);
        }
    }

    private uint SelectedRailInk(bool neutral = false) =>
        Metallic && !neutral ? appearance.Look.OnAccent.ToAbgr() : Ink;

    private bool Pill(string id, float width, float height, float scale, out Vector2 center)
    {
        var start = ImGui.GetCursorScreenPos();
        var size = new Vector2(width, height);
        var pressed = ImGui.InvisibleButton(id, size);
        center = start + size * .5f;
        var min = start + new Vector2(0, 4 * scale);
        var max = start + size - new Vector2(0, 4 * scale);
        var radius = (max.Y - min.Y) * .5f;
        var fill = ImGui.IsItemActive() ? 0xDF422641u : ImGui.IsItemHovered() ? 0xC7372637u : 0xAA281A2Au;
        var token = ImGui.IsItemActive() || ImGui.IsItemHovered() ? appearance.Look.TertiaryBackground : appearance.Look.SecondaryBackground;
        DrawControlFill(min, max, radius, Palette(fill, token, .65f), scale);
        DrawControlRim(min, max, ImGui.IsItemFocused() ? Lavender : Gold, radius, scale);
        return pressed;
    }

    // A thin highlight defines the material without a backdrop capture or extra render pass.
    private void DrawControlFill(Vector2 min, Vector2 max, float radius, uint fill, float scale, bool selected = false)
    {
        if (max.X <= min.X || max.Y <= min.Y) return;
        var draw = ImGui.GetWindowDrawList();
        var alpha = (fill >> 24) / 255f;
        var opacity = selected ? XaiverFloatingGlass.Selection(SurfaceDensity) : XaiverFloatingGlass.Control(SurfaceDensity, alpha);
        draw.AddRectFilled(min, max, WithOpacity(fill, opacity), radius);
        var halfWidth = (max.X - min.X) * .5f;
        var inset = MathF.Min(radius * .8f + scale, halfWidth * .85f);
        var y = min.Y + MathF.Min(3 * scale, (max.Y - min.Y) * .24f);
        draw.AddLine(new Vector2(min.X + inset, y), new Vector2(max.X - inset, y),
            Palette(0x407D6985u, appearance.Look.Label, .18f), MathF.Max(1, scale));
    }

    private void DrawControlRim(Vector2 min, Vector2 max, uint rim, float radius, float scale)
    {
        if (!Metallic) Outline(min, max, 0xBE0D080Fu, radius, 2.65f * scale);
        Outline(min, max, rim, radius, 1.12f * scale);
    }

    private void Ornament(Vector2 at, float scale, float windowWidth)
    {
        var draw = ImGui.GetWindowDrawList();
        var wing = Math.Min(66 * scale, windowWidth * .18f);
        foreach (var sign in new[] { -1f, 1f })
        {
            var tip = at + new Vector2(sign * wing, 0);
            var shoulder = at + new Vector2(sign * 20 * scale, -3 * scale);
            draw.AddLine(tip, shoulder, Gold, Math.Max(1, scale));
            draw.AddLine(shoulder, at + new Vector2(sign * 6 * scale, 0), Gold, Math.Max(1, scale));
            draw.AddLine(tip, at + new Vector2(sign * 10 * scale, 2 * scale), SoftGold, Math.Max(1, scale));
        }
        Diamond(at, scale);
    }

    private static void DrawPower(Vector2 center, float scale, uint color)
    {
        var draw = ImGui.GetWindowDrawList();
        for (var i = 0; i < 12; i++)
        {
            var a = -MathF.PI / 3 + i * MathF.PI * 5 / 36;
            var b = a + MathF.PI * 5 / 36;
            draw.AddLine(center + 5 * scale * new Vector2(MathF.Cos(a), MathF.Sin(a)),
                center + 5 * scale * new Vector2(MathF.Cos(b), MathF.Sin(b)), color, 1.2f * scale);
        }
        draw.AddLine(center, center - new Vector2(0, 6 * scale), color, 1.2f * scale);
    }

    private void Diamond(Vector2 at, float scale)
    {
        var draw = ImGui.GetWindowDrawList();
        var x = new Vector2(7 * scale, 0);
        var y = new Vector2(0, 6 * scale);
        const uint keyline = 0xED100912u;
        var stroke = Math.Max(1, 2.2f * scale);
        draw.AddLine(at - x, at - y, keyline, stroke);
        draw.AddLine(at - y, at + x, keyline, stroke);
        draw.AddLine(at + x, at + y, keyline, stroke);
        draw.AddLine(at + y, at - x, keyline, stroke);
        draw.AddTriangleFilled(at - x, at - y, at + x, Lavender);
        draw.AddTriangleFilled(at - x, at + x, at + y,
            Palette(0xFF956791, XaiverColor.Lerp(appearance.Look.Background, appearance.Look.Accent, .65f), 1f));
        draw.AddLine(at - y, at + y, Palette(0xFFD1A6D2, appearance.Look.Label, .75f), Math.Max(1, scale));
    }

    private void DrawLock(Vector2 center, float scale, bool locked)
    {
        var draw = ImGui.GetWindowDrawList();
        var ink = locked ? Lavender : Gold;
        DrawGlyphBacking(center, scale, ink);
        var shackle = center + new Vector2(locked ? 0 : 3 * scale, -3 * scale);
        Outline(shackle - new Vector2(4 * scale, 5 * scale), shackle + new Vector2(4 * scale, 4 * scale),
            ink, 4 * scale, 1.3f * scale);
        var min = center + new Vector2(-6 * scale, -1 * scale);
        var max = center + new Vector2(6 * scale, 8 * scale);
        draw.AddRectFilled(min, max, Palette(0xFF2C1B2A, appearance.Look.SecondaryBackground, 1f), 2 * scale);
        Outline(min, max, ink, 2 * scale, 1.3f * scale);
        draw.AddCircleFilled(center + new Vector2(0, 3 * scale), 1.2f * scale, ink);
    }

    private static float HeaderLabelWidth(float scale)
    {
        // Stable width across changing target and mode labels. Measure the actual font, not Latin character counts.
        var longest = ImGui.CalcTextSize(Title).X + 16 * scale;
        foreach (var priority in HeaderPriorities)
            longest = Math.Max(longest, ImGui.CalcTextSize(XaiverFloatingTargetStatus.Label(priority)).X);
        foreach (var mode in Modes)
            longest = Math.Max(longest, ImGui.CalcTextSize("目前：" + mode).X);
        return Math.Max(longest, Math.Max(ImGui.CalcTextSize("目前：手動・群體關…").X,
            ImGui.CalcTextSize("目前：手動・群體開…").X)) + 2 * scale;
    }

    private static string FitReadableLabel(string text, float width) =>
        XaiverReadableText.FitWithEllipsis(text, width, label => ImGui.CalcTextSize(label).X);

    private static float FitLabel(string text, float width, float preferred = 1) =>
        Math.Min(preferred, Math.Max(.50f, width / Math.Max(1, ImGui.CalcTextSize(text).X)));

    private static void DrawLeft(string text, Vector2 centerLeft, uint color, float fontScale)
    {
        var fontPixels = ImGui.GetFontSize() * fontScale;
        DrawOutlinedText(text, centerLeft - new Vector2(0, fontPixels * .5f), color, fontPixels);
    }

    private static void DrawCentered(string text, Vector2 center, uint color, float fontScale = 1)
    {
        var measured = ImGui.CalcTextSize(text) * fontScale;
        DrawOutlinedText(text, center - measured * .5f, color, ImGui.GetFontSize() * fontScale);
    }

    private static uint ContrastBacking(uint ink, float opacity)
    {
        var brightness = .2126f * (ink & 0xFF) + .7152f * ((ink >> 8) & 0xFF) +
            .0722f * ((ink >> 16) & 0xFF);
        return WithOpacity(brightness > 127 ? 0xFF08080Au : 0xFFF8F8FAu, opacity);
    }

    // Preserve readability on bright and dark game scenes without obscuring the full panel.
    private static void DrawGlyphBacking(Vector2 center, float scale, uint ink) =>
        ImGui.GetWindowDrawList().AddCircleFilled(center, 10f * scale,
            ContrastBacking(ink, XaiverFloatingGlass.GlyphBackingOpacity), 24);

    private static void DrawOutlinedText(string text, Vector2 position, uint color, float pixels)
    {
        var draw = ImGui.GetWindowDrawList();
        var font = ImGui.GetFont();
        var edge = ContrastBacking(color, .92f);
        var step = Math.Max(1f, pixels * .055f);
        draw.AddText(font, pixels, position - new Vector2(step, 0), edge, text.AsSpan());
        draw.AddText(font, pixels, position + new Vector2(step, 0), edge, text.AsSpan());
        draw.AddText(font, pixels, position - new Vector2(0, step), edge, text.AsSpan());
        draw.AddText(font, pixels, position + new Vector2(0, step), edge, text.AsSpan());
        draw.AddText(font, pixels, position, color, text.AsSpan());
    }

    private static void Outline(Vector2 min, Vector2 max, uint color, float radius, float thickness = 1)
    {
        var size = max - min;
        if (size.X <= 0 || size.Y <= 0) return;
        var boundedRadius = Math.Clamp(radius, 0, .5f * Math.Min(size.X, size.Y));
        ImGui.GetWindowDrawList().AddRect(min, max, color, boundedRadius, ImDrawFlags.RoundCornersAll,
            Math.Max(1, thickness));
    }

    private void CaptureHeaderDrag()
    {
        if (ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            drag.Begin(ImGui.GetMousePos(), ImGui.GetWindowPos(), configuration.FloatingControlLocked);
    }

    private void UpdateInteractionFlags()
    {
        const ImGuiWindowFlags lockedFlags = ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        if (configuration.FloatingControlLocked) Flags |= lockedFlags;
        else Flags &= ~lockedFlags;
    }

    private XaiverFloatingLayout Measure(bool collapsed, float scale, Vector2 padding)
    {
        var look = appearance.Look;
        return XaiverFloatingLayout.Measure(collapsed, scale, padding.X, padding.Y,
            Plugin.UsesNativeGlass ? look.ControlHeightSmall : 27, look.ControlHeight, look.MinHit, XaiverFloatingMode.Off,
            ImGui.GetFontSize(), collapsed ? 0 : HeaderLabelWidth(scale));
    }

    // WindowHost multiplies Size and SizeConstraints by GlobalScale on Begin.
    // The measured font and style dimensions already represent ImGui pixels.
    private static float ValidGlobalScale() => ImGuiHelpers.GlobalScale is var scale &&
        float.IsFinite(scale) && scale > 0 ? scale : 1;

    private void ApplyConstraints(XaiverFloatingLayout layout)
    {
        var scale = ValidGlobalScale();
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = layout.Minimum / scale,
            MaximumSize = layout.Maximum / scale,
        };
    }

    private Vector2 SavedSize(XaiverFloatingLayout layout, bool collapsed) =>
        collapsed ? layout.CompactEntrySize : layout.RestoreExpandedSize(new Vector2(
            configuration.FloatingExpandedWidth, configuration.FloatingExpandedHeight));

    private void SaveExpandedSize(XaiverFloatingLayout layout)
    {
        var actual = ImGui.GetWindowSize();
        // A font/DPI/theme-driven minimum is not a user resize; retain their original requested dimensions.
        if (Vector2.Distance(actual, SavedSize(layout, false)) < 1) return;
        var size = layout.PersistExpandedSize(actual);
        if (Math.Abs(configuration.FloatingExpandedWidth - size.X) < 1 &&
            Math.Abs(configuration.FloatingExpandedHeight - size.Y) < 1)
            return;
        configuration.FloatingExpandedWidth = size.X;
        configuration.FloatingExpandedHeight = size.Y;
        configuration.Save();
    }

    private static void Tooltip(string text)
    {
        ImGui.BeginTooltip();
        ImGui.TextUnformatted(text);
        ImGui.EndTooltip();
    }
}
