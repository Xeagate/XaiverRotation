using System;
using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Strict independent allowlist; this path does not read status lists or BMR IPC.</summary>
public static class XaiverStandaloneGaze
{
    public const uint Territory = 151, Duty = 111, Source = 0xE00, Action = 3281;
    private const float LeadSeconds = 0.45f;
    private const float FacingMarginCos = 0.6427876f; // cos 50 degrees, wider than the 45 degree eye cone

    public static bool Matches(uint territory, uint duty, uint source, uint action) =>
        territory == Territory && duty == Duty && source == Source && action == Action;

    public readonly record struct Decision(bool HoldNewActions, bool Turn, Vector3 LookAt);

    public static Decision Evaluate(Vector3 actor, Vector3 eye, float rotation, float elapsed, float total)
    {
        if (!Finite(actor) || !Finite(eye) || !float.IsFinite(rotation) ||
            !float.IsFinite(elapsed) || !float.IsFinite(total) ||
            elapsed < 0f || total is < 2.5f or > 3.5f || elapsed > total + 0.15f ||
            total - elapsed > LeadSeconds)
            return default;
        var delta = new Vector2(eye.X - actor.X, eye.Z - actor.Z);
        var distanceSquared = delta.LengthSquared();
        if (!float.IsFinite(distanceSquared) || distanceSquared is < 0.01f or > 3600f)
            return default;
        var toward = delta / MathF.Sqrt(distanceSquared);
        var forward = new Vector2(MathF.Sin(rotation), MathF.Cos(rotation));
        return new(true, Vector2.Dot(forward, toward) >= FacingMarginCos,
            actor - new Vector3(toward.X * 4f, 0f, toward.Y * 4f));
    }

    private static bool Finite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
