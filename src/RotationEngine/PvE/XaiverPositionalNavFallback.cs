using System.Numerics;

namespace XaiverRotation.Engine;

public static class XaiverPositionalNavFallback
{
    public const long ProviderHeadStartMs = 120;
    public const long MaximumPathAgeMs = 600;
    private const float MaximumPathLength = 9f;
    private const float SampleStep = .25f;

    // BMR deliberately reports no navigation destination during its configured reaction delay.
    // The fallback's extra head start belongs after that delay, not in place of it.
    public static long? ProviderHeadStart(double movementDelaySeconds) =>
        double.IsFinite(movementDelaySeconds) && movementDelaySeconds is >= 0 and <= 2
            ? ProviderHeadStartMs + (long)Math.Ceiling(movementDelaySeconds * 1000)
            : null;

    public static Vector3? Destination(Vector3 actor, Vector3 target, float rotation,
        float hitbox, XaiverPositionalNeed need)
    {
        if (need == XaiverPositionalNeed.None || !float.IsFinite(hitbox) || hitbox is < 0 or > 5 ||
            !XaiverBossModPositionalPolicy.HasUsableGeometry(actor, target, rotation) ||
            Math.Abs(actor.Y - target.Y) > 1f) return null;
        var offset = new Vector2(actor.X - target.X, actor.Z - target.Z);
        var distance = offset.Length();
        if (distance < hitbox + .25f || distance > hitbox + 3f) return null;
        if (XaiverBmrPositionalGeometry.Score(offset, rotation, need, hitbox) == 2) return null;
        var side = Vector2.Dot(offset, new Vector2(MathF.Cos(rotation), -MathF.Sin(rotation))) >= 0 ? 1f : -1f;
        var angle = rotation + side * (need == XaiverPositionalNeed.Rear ? 2.62f : 1.83f);
        var radius = hitbox + 1.35f;
        return new Vector3(target.X + MathF.Sin(angle) * radius, target.Y, target.Z + MathF.Cos(angle) * radius);
    }

    public static bool Validate(Vector3 from, Vector3 target, float hitbox, Vector3 destination,
        IReadOnlyList<Vector3> path, Func<Vector3, bool> isSafe, float heading, XaiverPositionalNeed need)
    {
        if (path.Count is < 1 or > 24 || Vector3.DistanceSquared(path[^1], destination) is not <= .20f) return false;
        var landing = path[^1] - target;
        if (XaiverBmrPositionalGeometry.Score(new(landing.X, landing.Z), heading, need, hitbox,
                cushion: XaiverBmrPositionalGeometry.LandingCushion) != 2) return false;
        var previous = from;
        var length = 0f;
        foreach (var next in path)
        {
            var segment = Vector3.Distance(previous, next);
            if (!float.IsFinite(segment) || Math.Abs(next.Y - previous.Y) > .7f ||
                Math.Abs(next.Y - target.Y) > 1f || (length += segment) > MaximumPathLength) return false;
            var samples = Math.Max(1, (int)MathF.Ceiling(segment / SampleStep));
            for (var i = 0; i <= samples; i++)
            {
                var point = Vector3.Lerp(previous, next, (float)i / samples);
                var radiusSquared = Vector2.DistanceSquared(new(point.X, point.Z), new(target.X, target.Z));
                if (radiusSquared < hitbox * hitbox || radiusSquared > (hitbox + 3.2f) * (hitbox + 3.2f) ||
                    !isSafe(point)) return false;
            }
            previous = next;
        }
        return true;
    }

    public static bool OwnsSuffix(IReadOnlyList<Vector3> issued, IReadOnlyList<Vector3> current)
    {
        if (current.Count == 0 || current.Count > issued.Count) return false;
        for (var i = 0; i < current.Count; i++)
            if (Vector3.DistanceSquared(current[i], issued[issued.Count - current.Count + i]) is not <= .0025f)
                return false;
        return true;
    }
}
