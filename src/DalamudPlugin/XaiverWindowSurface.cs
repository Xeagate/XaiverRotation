using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Xaiver.Dalamud;

internal static class XaiverWindowSurface
{
    internal const float NativeRadius = 24f;

    internal static bool ControlButton(string label, bool primary = false)
    {
        if (!Plugin.UsesNativeGlass)
            return ImGui.Button(label, new Vector2(-1, 36));

        var rounding = Math.Clamp(ImGui.GetStyle().WindowRounding * .5f, 4, 16);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, rounding);
        ImGui.PushStyleColor(ImGuiCol.Button, WithOpacity(ImGui.GetColorU32(primary ? ImGuiCol.HeaderActive : ImGuiCol.Button), .72f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, WithOpacity(ImGui.GetColorU32(ImGuiCol.ButtonHovered), .92f));
        try { return ImGui.Button(label, new Vector2(-1, 36)); }
        finally
        {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar();
        }
    }

    // Child regions have their own palette tint and remain ordinary ImGui child windows.
    internal static bool BeginRegion(string id, Vector2 size, bool border, float nativeOpacity,
        uint? customBackground = null, ImGuiWindowFlags windowFlags = ImGuiWindowFlags.None)
    {
        var translucent = Plugin.UsesNativeGlass;
        if (!translucent && customBackground is null) return ImGui.BeginChild(id, size, border, windowFlags);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, translucent
            ? WithOpacity(ImGui.GetColorU32(ImGuiCol.FrameBg), nativeOpacity)
            : customBackground.GetValueOrDefault());
        if (translucent)
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Math.Clamp(ImGui.GetStyle().WindowRounding * .58f, 4, 18));
        try { return ImGui.BeginChild(id, size, border || translucent, windowFlags); }
        finally
        {
            if (translucent) ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }
    }

    internal static void ResourceBar(float value, string label, float height = 0)
    {
        var native = Plugin.UsesNativeGlass;
        var style = ImGui.GetStyle();
        // The progress bar clips its overlay text when a scaled caption no longer fits.
        var captionAbove = native || (height > 0 && height < ImGui.GetFrameHeight()) ||
            ImGui.CalcTextSize(label).X + 2 * style.FramePadding.X > ImGui.GetContentRegionAvail().X;
        if (captionAbove) ImGui.TextWrapped(label);
        if (!native)
        {
            ImGui.ProgressBar(value, new Vector2(-1, height), captionAbove ? string.Empty : label);
            return;
        }

        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 6);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, WithOpacity(ImGui.GetColorU32(ImGuiCol.FrameBg), .54f));
        try { ImGui.ProgressBar(value, new Vector2(-1, height), string.Empty); }
        finally
        {
            ImGui.PopStyleColor();
            ImGui.PopStyleVar();
        }
    }

    // ImGui's body clip is typically narrower than the window itself. Expand only the
    // decorative layer, in the same draw list and within this window and its viewport.
    internal static WindowChromeClip OpenWindowChromeClip(ImDrawListPtr draw)
    {
        var viewport = ImGui.GetMainViewport();
        var start = ImGui.GetWindowPos();
        var end = start + ImGui.GetWindowSize();
        var min = Vector2.Max(start, viewport.Pos);
        var max = Vector2.Min(end, viewport.Pos + viewport.Size);
        if (!float.IsFinite(min.X) || !float.IsFinite(min.Y) || !float.IsFinite(max.X) || !float.IsFinite(max.Y) ||
            max.X <= min.X || max.Y <= min.Y) return default;
        draw.PushClipRect(min, max, false);
        return new WindowChromeClip(draw);
    }

    internal readonly struct WindowChromeClip(ImDrawListPtr draw) : IDisposable
    {
        internal bool Active { get; } = true;
        public void Dispose() { if (Active) draw.PopClipRect(); }
    }

    internal static void DrawGlass(XaiverAppearance appearance, float amount, bool fullChrome = false, float minimumOpacity = 0f)
    {
        var look = appearance.Look;
        var scale = appearance.Scale;
        var start = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 2 || size.Y <= 2)
            return;

        var strength = float.IsFinite(amount) ? Math.Clamp(amount, 0, 1) : .75f;
        var fillOpacity = Plugin.UsesNativeGlass || look.IsMetallic
            ? appearance.PanelOpacity() : Math.Max(.9f, appearance.PanelOpacity());
        fillOpacity = Math.Max(fillOpacity, Math.Clamp(minimumOpacity, 0f, 1f));
        var metalRim = look.IsMetallic;
        var end = start + size;
        var radius = Math.Clamp(ImGui.GetStyle().WindowRounding, 0, MathF.Min(size.X, size.Y) * .5f);
        var draw = ImGui.GetWindowDrawList();
        using var chrome = fullChrome ? OpenWindowChromeClip(draw) : default;
        if (fullChrome && !chrome.Active) return;
        var fill = look.Background.WithAlpha(fillOpacity).ToAbgr();
        if (fullChrome)
        {
            // Begin already drew the native title, menu and X. Unclip the frame, not the fill beneath those controls.
            var bodyY = Math.Clamp(ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().WindowPadding.Y, start.Y, end.Y);
            draw.PushClipRect(new Vector2(start.X, bodyY), end, true);
            try { DrawBackground(); }
            finally { draw.PopClipRect(); }
        }
        else DrawBackground();
        var edge = look.Separator.WithAlpha(metalRim ? .86f : .52f).ToAbgr();
        DrawRim(start, end, edge, radius, MathF.Max(1, scale), MathF.Max(1, scale));
        if (metalRim)
            DrawRim(start, end, look.Separator.WithAlpha(.34f).ToAbgr(), radius, 4 * scale, MathF.Max(1, scale));

        var top = ImGui.GetCursorScreenPos().Y - MathF.Max(0, ImGui.GetStyle().WindowPadding.Y - 2 * scale);
        var inset = Math.Clamp(radius * .6f, 5 * scale, size.X * .48f > 5 * scale ? size.X * .48f : 5 * scale);
        if (!DrawTechnologyTrim(draw, start, end, radius, scale, look, top) &&
            size.X > 2 * inset && top >= start.Y && top + 8 * scale < end.Y)
        {
            var gleam = metalRim ? look.Separator : look.Accent;
            // Four thin lines create a quiet edge sheen; no sampling or shader is involved.
            for (var i = 0; i < 4; i++)
            {
                var alpha = (.16f + strength * .18f) * (1 - i / 4f);
                var y = top + i * scale;
                draw.AddLine(new Vector2(start.X + inset, y), new Vector2(end.X - inset, y),
                    gleam.WithAlpha(alpha).ToAbgr(), MathF.Max(1, scale));
            }
        }

        void DrawBackground()
        {
            draw.AddRectFilled(start, end, fill, radius);
            if (look.IsMetallic) DrawMatteWash(draw, start, end, radius, XaiverSurfaceStyle.MatteTint(look));
        }
    }

    // A passive, position-relative wash over the translucent body only.
    // It does not sample or blur the scene. Fade to zero before rounded corners.
    internal static void DrawMatteWash(ImDrawListPtr draw, Vector2 start, Vector2 end, float inset, XaiverColor tint)
    {
        var p = start + new Vector2(inset);
        var q = end - new Vector2(inset);
        if (q.X <= p.X + 1 || q.Y <= p.Y + 1) return;

        var cx = p.X + (q.X - p.X) * .64f;
        var cy = p.Y + (q.Y - p.Y) * .37f;
        var mid = new Vector2(cx, cy);
        var clear = tint.WithAlpha(0).ToAbgr();
        var haze = tint.WithAlpha(XaiverSurfaceStyle.MatteWashOpacity).ToAbgr();
        draw.AddRectFilledMultiColor(p, mid, clear, clear, haze, clear);
        draw.AddRectFilledMultiColor(new Vector2(cx, p.Y), new Vector2(q.X, cy), clear, clear, clear, haze);
        draw.AddRectFilledMultiColor(new Vector2(p.X, cy), new Vector2(cx, q.Y), clear, haze, clear, clear);
        draw.AddRectFilledMultiColor(mid, q, haze, clear, clear, clear);
    }

    internal static bool DrawTechnologyTrim(ImDrawListPtr draw, Vector2 start, Vector2 end,
        float radius, float scale, XaiverLook look, float top)
    {
        var style = AppearanceCatalog.TechnologyTrim(AppearanceCatalog.FamilyOf(look.Name));
        if (style == 0) return false;
        var width = end.X - start.X;
        var inset = MathF.Max(radius + 2 * scale, 10 * scale);
        if (width < 2 * inset + 12 * scale || top < start.Y || top + 5 * scale >= end.Y) return true;
        var left = start.X + inset;
        var right = end.X - inset;
        var span = MathF.Min(right - left, (style == 1 ? 41 : 27) * scale);
        var bottom = end.Y - MathF.Max(radius * .45f, 7 * scale);
        var color = look.Accent.WithAlpha(look.IsLight ? .74f : .62f).ToAbgr();
        void Line(float x, float y, float length) =>
            draw.AddLine(new Vector2(x, y), new Vector2(x + length, y), color, MathF.Max(1, scale));
        switch (style)
        {
            case 1: Line(left, top, span); Line(left, top + 2 * scale, span * .6f); break;
            case 2: Line(right - span, top, span * .53f); Line(right - span * .28f, top, span * .28f); break;
            case 3:
                Line(left, top, span);
                if (bottom > top + 6 * scale) Line(right - span, bottom, span);
                break;
            case 4: Line(right - span, top, span); Line(right - span, top + 2 * scale, span * .32f); break;
        }
        return true;
    }

    private static void DrawRim(Vector2 start, Vector2 end, uint color, float radius, float inset, float thickness)
    {
        var offset = new Vector2(inset);
        if (start.X + 2 * inset >= end.X || start.Y + 2 * inset >= end.Y) return;
        ImGui.GetWindowDrawList().AddRect(start + offset, end - offset, color,
            MathF.Max(0, radius - inset), ImDrawFlags.RoundCornersAll, thickness);
    }

    private static uint WithOpacity(uint color, float alpha) =>
        (color & 0x00FFFFFFu) | ((uint)MathF.Round(Math.Clamp(alpha, 0, 1) * 255) << 24);
}
