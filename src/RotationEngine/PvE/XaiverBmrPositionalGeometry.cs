using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>
/// Pure PvE positional goal scoring adapted from BossModReborn 7.5.8.15, AIHints.GoalSingleTarget.
/// Copyright (c) 2022-2024, Andrew Gilewsky. BSD-3-Clause; see THIRD-PARTY-NOTICES.txt.
/// This component has no game, collision, navigation or plugin dependency.
/// </summary>
public static class XaiverBmrPositionalGeometry
{
    public const float PreferredRange = 2.6f;
    public const float LandingCushion = .5f;

    // 0: outside range, 1: within range but not the requested positional, 2: requested positional.
    public static int Score(Vector2 offset, float rotation, XaiverPositionalNeed positional,
        float hitbox, float reach = PreferredRange, float cushion = 0)
    {
        var distanceSq = offset.LengthSquared();
        var radius = reach + hitbox;
        var limitSq = radius * radius;
        if (!float.IsFinite(distanceSq) || !float.IsFinite(rotation) || !float.IsFinite(limitSq) ||
            !float.IsFinite(cushion) || hitbox < 0 || reach <= 0 || cushion < 0 || distanceSq > limitSq)
            return 0;
        var targetDir = new Vector2(MathF.Sin(rotation), MathF.Cos(rotation));
        var cross = new Vector2(targetDir.Y, -targetDir.X);
        var front = Vector2.Dot(targetDir, offset);
        var side = MathF.Abs(Vector2.Dot(cross, offset));
        var margin = cushion * 1.41421356f;
        return positional switch
        {
            XaiverPositionalNeed.Flank when side - MathF.Abs(front) > margin => 2,
            XaiverPositionalNeed.Rear when -front - side > margin => 2,
            _ => 1,
        };
    }
}
