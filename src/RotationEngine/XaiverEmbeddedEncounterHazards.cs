using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Opt-in-to-display cast shapes adapted from BSD-licensed BossModReborn 7.5.8.15.
/// Cast rules only: no predicted phases, knockback, line of sight or automatic movement.</summary>
public static class XaiverEmbeddedEncounterHazards
{
    public enum Shape { Circle, Rectangle, Cone, Donut }
    public readonly record struct Rule(Shape Kind, float Range, float WidthOrHalfAngle = 0, bool GroundTarget = false)
    {
        public bool? Contains(Vector3 viewer, Vector3 origin, float heading)
        {
            if (!Finite(viewer) || !Finite(origin) || MathF.Abs(viewer.Y - origin.Y) > 2 ||
                ((Kind is Shape.Rectangle or Shape.Cone) && !float.IsFinite(heading))) return null;
            var offset = new Vector2(viewer.X - origin.X, viewer.Z - origin.Z);
            if (Kind == Shape.Circle) return offset.LengthSquared() <= Range * Range;
            if (Kind == Shape.Donut) return offset.LengthSquared() >= WidthOrHalfAngle * WidthOrHalfAngle &&
                offset.LengthSquared() <= Range * Range;
            var forward = new Vector2(MathF.Sin(heading), MathF.Cos(heading));
            var longitudinal = Vector2.Dot(offset, forward);
            if (Kind == Shape.Rectangle)
                return longitudinal >= 0 && longitudinal <= Range &&
                    MathF.Abs(Vector2.Dot(offset, new(forward.Y, -forward.X))) <= WidthOrHalfAngle;
            var length = offset.Length();
            return length <= Range && longitudinal >= length * MathF.Cos(WidthOrHalfAngle);
        }

        private static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
    }

    public static bool IsSupported(uint duty) => duty is 56 or 57 or 58 or 539;

    // Join duty, caster base ID, and action row. Visual casts and actions with special mechanics
    // are not interchangeable with the effects; an unknown cast is never labelled safe.
    public static Rule? Find(uint duty, uint casterBaseId, uint action) => (duty, casterBaseId, action) switch
    {
        (56, 0x191, 733 or 734) => new(Shape.Circle, 8, GroundTarget: true),
        (57, 0x1B2, 973) => new(Shape.Circle, 6, GroundTarget: true),
        (57, 0xF6, 650) => new(Shape.Rectangle, 40, 3),
        (58, 0xEF, 659) => new(Shape.Cone, 11.7f, MathF.PI / 4),
        (58, 0xEF, 660) => new(Shape.Cone, 31.7f, MathF.PI / 3),
        (58, 0xEF, 661) => new(Shape.Circle, 24.7f),
        // UWU Garuda: only exact observed effects, no animation/status-based predictions.
        (539, 0x2212, 11091) => new(Shape.Cone, 11.7f, MathF.PI / 4),
        (539, 0x233C, 11085) => new(Shape.Circle, 3f, GroundTarget: true),
        (539, 0x233C, 11073) => new(Shape.Circle, 8f, GroundTarget: true),
        (539, 0x233C, 11090) => new(Shape.Donut, 25f, 12f),
        (539, 0x2216, 11078) => new(Shape.Circle, 6.5f),
        _ => null
    };
}
