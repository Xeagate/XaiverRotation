using System;
using System.Numerics;

namespace Xaiver.Dalamud;

/// <summary>Four-column editor sizing in logical Dalamud units; clamp before placing.</summary>
internal static class XaiverTimelineWindowFit
{
    internal static Vector2 Measure(Vector2 viewport, float em, float scale)
    {
        scale = float.IsFinite(scale) && scale > 0 ? scale : 1f;
        em = float.IsFinite(em) && em > 0 ? em : 16f * scale;
        var available = Vector2.Max(new Vector2(1), viewport - new Vector2(24));
        var desired = new Vector2(MathF.Max(1560 * scale, 81 * em + 108 * scale),
            MathF.Max(870 * scale, 43 * em + 110 * scale));
        return Vector2.Min(available, desired) / scale;
    }
}
