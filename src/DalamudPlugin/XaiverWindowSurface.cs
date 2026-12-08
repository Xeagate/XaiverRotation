using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Xaiver.Dalamud;

internal static class XaiverWindowSurface
{
    internal const float NativeRadius = 24f;
    internal const float TacticalRadius = 4f;
    // This scope exists only during Xaiver's own window-system draw.
    internal static bool TacticalChrome { get; set; }

    internal static bool ControlButton(string label, bool primary = false)
    {
        if (TacticalChrome && primary)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.HeaderActive));
            try { return ImGui.Button(label, new Vector2(-1, 36)); }
            finally { ImGui.PopStyleColor(); }
        }
        if (TacticalChrome || !Plugin.UsesNativeGlass)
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
        uint? customBackground = null)
    {
        var translucent = Plugin.UsesNativeGlass;
        if (!translucent && customBackground is null) return ImGui.BeginChild(id, size, border);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, translucent
            ? WithOpacity(ImGui.GetColorU32(ImGuiCol.FrameBg), nativeOpacity)
            : customBackground.GetValueOrDefault());
        if (translucent)
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, TacticalChrome ? ImGui.GetStyle().WindowRounding : Math.Clamp(ImGui.GetStyle().WindowRounding * .58f, 4, 18));
        try { return ImGui.BeginChild(id, size, border || translucent); }
        finally
        {
            if (translucent) ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }
    }

    internal static void ResourceBar(float value, string label, float height = 0)
    {
        if (TacticalChrome && height > 0)
        {
            // The GCD meter passes its configured height; its caption and gauge data stay unchanged.
            ImGui.TextWrapped(label);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 0f);
            try { ImGui.ProgressBar(value, new Vector2(-1, Math.Clamp(height * .18f, 1f, 4f)), string.Empty); }
            finally { ImGui.PopStyleVar(); }
            return;
        }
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

    internal static void DrawGlass(XaiverAppearance appearance, float amount)
    {
        var look = appearance.Look;
        var scale = appearance.Scale;
        var start = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 2 || size.Y <= 2)
            return;

        var strength = float.IsFinite(amount) ? Math.Clamp(amount, 0, 1) : .75f;
        var fillOpacity = Plugin.UsesNativeGlass ? appearance.PanelOpacity() : Math.Max(.9f, appearance.PanelOpacity());
        var amethyst = AppearanceCatalog.FamilyOf(look.Name) == AppearanceCatalog.Amethyst;
        var end = start + size;
        var radius = Math.Clamp(ImGui.GetStyle().WindowRounding, 0, MathF.Min(size.X, size.Y) * .5f);
        var draw = ImGui.GetWindowDrawList();
        // This window's body clip stays in force; the title bar and adjacent windows remain untouched.
        draw.AddRectFilled(start, end, look.Background.WithAlpha(look.IsTactical ? appearance.PanelOpacity() : fillOpacity).ToAbgr(), radius);
        if (look.IsTactical)
        {
            DrawRim(start, end, look.Separator.ToAbgr(), radius, 1f, 1f);
            return;
        }
        var edge = look.Separator.WithAlpha(amethyst ? .86f : .52f).ToAbgr();
        DrawRim(start, end, edge, radius, MathF.Max(1, scale), MathF.Max(1, scale));
        if (amethyst)
            DrawRim(start, end, look.Separator.WithAlpha(.34f).ToAbgr(), radius, 4 * scale, MathF.Max(1, scale));

        var top = ImGui.GetCursorScreenPos().Y - MathF.Max(0, ImGui.GetStyle().WindowPadding.Y - 2 * scale);
        var inset = Math.Clamp(radius * .6f, 5 * scale, size.X * .48f > 5 * scale ? size.X * .48f : 5 * scale);
        if (size.X > 2 * inset && top >= start.Y && top + 8 * scale < end.Y)
        {
            var gleam = amethyst ? look.Separator : look.Accent;
            // Four thin lines create a quiet edge sheen; no sampling or shader is involved.
            for (var i = 0; i < 4; i++)
            {
                var alpha = (.16f + strength * .18f) * (1 - i / 4f);
                var y = top + i * scale;
                draw.AddLine(new Vector2(start.X + inset, y), new Vector2(end.X - inset, y),
                    gleam.WithAlpha(alpha).ToAbgr(), MathF.Max(1, scale));
            }
        }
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
