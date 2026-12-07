using System.Numerics;

namespace BossMod;

// Isolated geometry descriptors for replay, matching the pinned normalized dot-product predicate.
internal static class SuppressionGeometry
{
    public readonly record struct ConeAngle(float Radians);
    public static ConeAngle Degrees(this float degrees) => new(degrees * (MathF.PI / 180f));
    public static Vector2 DirectionTo(this Actor source, Actor target) => (target.Position - source.Position).Normalized();
    public static bool InCone(this Vector2 point, Vector2 origin, Vector2 direction, ConeAngle halfAngle) =>
        Vector2.Dot((point - origin).Normalized(), direction) >= (float)Math.Cos(halfAngle.Radians);
}
