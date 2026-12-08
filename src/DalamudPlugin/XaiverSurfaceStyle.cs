using System;

namespace Xaiver.Dalamud;

/// <summary>Presentation-only values. No scene capture or render hooks.</summary>
internal static class XaiverSurfaceStyle
{
    internal const int DefaultDensityPercent = 65;

    internal static float Density(int percent) => Math.Clamp(percent, 0, 100) / 100f;

    internal static float PanelOpacity(float density, bool light)
    {
        var unit = float.IsFinite(density) ? Math.Clamp(density, 0, 1) : Density(DefaultDensityPercent);
        return (light ? .78f : .74f) + unit * (light ? .19f : .23f);
    }

    internal const float MatteWashOpacity = .075f;

    internal static XaiverColor MatteTint(XaiverLook look) => look.IsLight
        ? XaiverColor.Lerp(look.Background, XaiverColor.White, .7f)
        : XaiverColor.Lerp(look.Background, look.Separator, .65f);

    internal static float MattePanelOpacity(XaiverLook look, float density)
    {
        if (!look.IsMetallic) return PanelOpacity(density, look.IsLight);
        var d = float.IsFinite(density) ? Math.Clamp(density, 0, 1) : .4f;
        if (d >= 1) return 1;
        var low = (look.IsLight ? .77f : .71f) + d * (look.IsLight ? .23f : .29f);
        if (Legible(low)) return low;

        // Test the worst scene endpoint and the strongest wash. The monotone
        // blend lies between those tested colors; use a little rounding headroom.
        var high = 1f;
        for (var i = 0; i < 12; i++)
        {
            var mid = (low + high) * .5f;
            if (Legible(mid)) high = mid;
            else low = mid;
        }
        return high;

        bool Legible(float alpha)
        {
            var scene = look.IsLight ? XaiverColor.Black : XaiverColor.White;
            var fill = Composite(look.Background, scene, alpha);
            var wash = Composite(MatteTint(look), fill, MatteWashOpacity);
            return Readable(fill) && Readable(wash);
        }

        bool Readable(XaiverColor bg) =>
            XaiverColor.ContrastRatio(look.Label, bg) >= 4.55f &&
            XaiverColor.ContrastRatio(look.SecondaryInk, bg) >= 4.55f;
    }

    internal static float ControlOpacity(float density, bool light) =>
        Math.Min(.98f, PanelOpacity(density, light) + .095f);

    internal static XaiverColor Composite(XaiverColor paint, XaiverColor background, float opacity) =>
        XaiverColor.Lerp(background, paint, opacity).WithAlpha(1);
}
