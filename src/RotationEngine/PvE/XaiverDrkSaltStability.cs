using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Short, contiguous observation of the actual ground-field target.
/// No extrapolation: settling is evidence of recent movement only.</summary>
public sealed class XaiverDrkSaltStability
{
    public const uint Action = 3639;
    public const long RequiredMs = 900, MaximumGapMs = 250;
    private const float AnchorTolerance = .12f, StepTolerance = .045f;
    public readonly record struct Sample(ulong Actor, uint Territory, ulong Target, long Instance,
        Vector3 Position, bool Attackable);
    private Sample previous;
    private Vector3 anchor;
    private long since = -1, last = -1;
    public void Reset() { previous = default; anchor = default; since = last = -1; }
    private static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
    public bool Observe(Sample value, long now)
    {
        if (!value.Attackable || value.Actor == 0 || value.Target is 0 or 0xE0000000 ||
            value.Territory == 0 || value.Instance == 0 || now < 0 || !Finite(value.Position))
        { Reset(); return false; }
        if (last < 0 || now < last || now - last > MaximumGapMs ||
            value.Actor != previous.Actor || value.Territory != previous.Territory ||
            value.Target != previous.Target || value.Instance != previous.Instance ||
            Vector3.Distance(value.Position, anchor) > AnchorTolerance ||
            Vector3.Distance(value.Position, previous.Position) > StepTolerance)
        { since = now; anchor = value.Position; }
        previous = value; last = now;
        return now - since >= RequiredMs;
    }
    public static bool IsPlacement(uint row, uint adjusted) => (adjusted == 0 ? row : adjusted) == Action;
    public static bool InFieldRange(Vector3 player, Vector3 target, float hitbox) =>
        Finite(player) && Finite(target) && float.IsFinite(hitbox) && hitbox >= 0 &&
        Vector2.Distance(new(player.X, player.Z),new(target.X,target.Z)) <= 5f + hitbox;
}
