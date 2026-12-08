using System.Numerics;

namespace BossMod
{
    // These adapters only capture single-floor descriptors; they cannot move actors.
    internal readonly record struct ReplayProximityGoal(Vector2 Spot, float Radius, float Weight);
    internal readonly record struct SDCone(Vector2 Center, float Radius, SisterGeometry.Degrees Heading,
        SuppressionGeometry.ConeAngle HalfAngle);
    internal static class Angle
    {
        public static readonly SuppressionGeometry.ConeAngle[] AnglesCardinals =
            [(-90.004f).Degrees(), (-0.003f).Degrees(), 180f.Degrees(), 89.999f.Degrees()];
        public static Vector2 ToDirection(this SuppressionGeometry.ConeAngle angle) =>
            new(MathF.Sin(angle.Radians), MathF.Cos(angle.Radians));
        public static Vector2 OrthoR(this Vector2 direction) => new(-direction.Y, direction.X);
        public static Vector2 OrthoL(this Vector2 direction) => new(direction.Y, -direction.X);
    }
}

namespace BossMod.Components
{
    internal abstract class GenericKnockback(BossModule module, uint aid) : CastCounter(module, aid)
    {
        public readonly record struct Knockback(Vector2 origin, float distance, DateTime activation, bool ignoreImmunes);
        public abstract ReadOnlySpan<Knockback> ActiveKnockbacks(int slot, Actor actor);
    }
}

namespace BossMod.Dawntrail.Ultimate.DMU
{
    // The isolated PulseWave class loads, but does not read, this settings object.
    internal sealed class DMUConfig;
}
