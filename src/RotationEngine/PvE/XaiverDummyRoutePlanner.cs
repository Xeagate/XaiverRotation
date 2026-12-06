using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Bounded read-only terrain route planner for a stationary target, not a combat movement engine.</summary>
public static class XaiverDummyRoutePlanner
{
    private const float Step = .55f;
    private const float MaxLength = 8f;
    public readonly record struct Route(Vector3[] Points, float Length);

    public static Route? Plan(Vector3 player, Vector3 target, float heading, float hitbox, XaiverPositionalNeed need,
        Func<Vector3, Vector3?> projectGround, Func<Vector3, Vector3, bool> segmentClear)
    {
        if (need == XaiverPositionalNeed.None || !float.IsFinite(hitbox) || hitbox is < 0 or > 5 ||
            !XaiverBossModPositionalPolicy.HasUsableGeometry(player, target, heading) ||
            Math.Abs(player.Y - target.Y) > 1) return null;
        var offset = new Vector2(player.X - target.X, player.Z - target.Z);
        var distance = offset.Length();
        if (distance < hitbox + .35f || distance > hitbox + XaiverBmrPositionalGeometry.PreferredRange) return null;
        if (XaiverBmrPositionalGeometry.Score(offset, heading, need, hitbox,
                cushion: XaiverBmrPositionalGeometry.LandingCushion) == 2)
            return new Route([], 0);

        var startAngle = MathF.Atan2(offset.X, offset.Y);
        Route? best = null;
        foreach (var radius in new[] { distance, hitbox + 1.4f })
        {
            foreach (var turn in new[] { -1, 1 })
            {
                var points = new List<Vector3>(18);
                var current = player;
                var length = 0f;
                var radialSteps = (int)MathF.Ceiling(MathF.Abs(distance - radius) / Step);
                var blocked = false;
                for (var i = 1; i <= radialSteps; i++)
                {
                    var d = distance + (radius - distance) * i / radialSteps;
                    if (!Add(startAngle, d)) { blocked = true; break; }
                }
                if (blocked) continue;
                var angleStep = MathF.Min(.4f, Step / radius);
                for (var i = 1; i <= 40 && angleStep * i <= MathF.PI + .1f; i++)
                {
                    var arc = startAngle + turn * angleStep * i;
                    if (!Add(arc, radius)) break;
                    var next = new Vector2(current.X - target.X, current.Z - target.Z);
                    if (XaiverBmrPositionalGeometry.Score(next, heading, need, hitbox,
                            cushion: XaiverBmrPositionalGeometry.LandingCushion) != 2) continue;
                    if (best is null || length < best.Value.Length)
                        best = new Route(points.ToArray(), length);
                    break;
                }

                bool Add(float angle, float atRadius)
                {
                    var nominal = new Vector3(target.X + MathF.Sin(angle) * atRadius, current.Y,
                        target.Z + MathF.Cos(angle) * atRadius);
                    if (projectGround(nominal) is not { } next ||
                        Vector3.DistanceSquared(nominal, next) is not <= .25f ||
                        MathF.Abs(next.Y - current.Y) > .26f || MathF.Abs(next.Y - player.Y) > .70f)
                        return false;
                    var stepLength = Vector3.Distance(current, next);
                    if (!float.IsFinite(stepLength) || length + stepLength > MaxLength ||
                        !segmentClear(current, next)) return false;
                    length += stepLength;
                    current = next;
                    points.Add(next);
                    return true;
                }
            }
        }
        return best;
    }
}
