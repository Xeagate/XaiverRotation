using System.Numerics;

namespace XaiverRotation.Engine;

// Read-only short observation. Do not guess direction from "is moving" or target distance
// alone. Missing, stale or contradictory evidence preserves the existing ranged lane.
public readonly record struct XaiverRangedApproachKey(uint Job, byte Level, ulong Actor, nint ActorAddress,
    ulong Target, nint TargetAddress, uint Territory);

public readonly record struct XaiverRangedApproachProof(XaiverRangedApproachKey Key,
    float GapToMelee, float ClosingYalmsPerSecond, long SampledAt)
{
    public static bool IsLowPotencyTankFiller(uint job, uint row) => (job,row) is
        (19,24) or (21,46) or (32,3624) or (37,16143);

    public bool Blocks(uint row, float remaining, long now) =>
        IsLowPotencyTankFiller(Key.Job,row) &&
        now >= SampledAt && now - SampledAt <= 100 &&
        float.IsFinite(remaining) && remaining > .15001f &&
        float.IsFinite(GapToMelee) && GapToMelee > 0 &&
        float.IsFinite(ClosingYalmsPerSecond) && ClosingYalmsPerSecond is >= 1.5f and <= 10 &&
        GapToMelee <= ClosingYalmsPerSecond * remaining;
}

public sealed class XaiverRangedApproachObservation
{
    private readonly record struct Sample(XaiverRangedApproachKey Key, Vector3 Actor, Vector3 Target, float Radius, long At);
    private Sample? previous;
    public void Reset() => previous = null;

    public XaiverRangedApproachProof Observe(XaiverRangedApproachKey key, Vector3 actor,
        Vector3 target, float hitboxRadius, long now)
    {
        bool valid = key.Job is 19 or 21 or 32 or 37 && key.Level >= 15 &&
            key.Actor is not (0 or 0xE0000000) && key.Target is not (0 or 0xE0000000) &&
            key.Actor != key.Target && key.ActorAddress != 0 && key.TargetAddress != 0 && key.Territory != 0 &&
            Finite(actor) && Finite(target) && float.IsFinite(hitboxRadius) && hitboxRadius >= 0;
        if (!valid) { Reset(); return default; }

        var old = previous;
        previous = new(key,actor,target,hitboxRadius,now);
        if (old is not { } prior || prior.Key != key || now - prior.At is < 10 or > 150 ||
            MathF.Abs(hitboxRadius-prior.Radius) > .01f ||
            MathF.Abs(actor.Y-target.Y) > 2 || MathF.Abs(prior.Actor.Y-prior.Target.Y) > 2 ||
            Vector3.Distance(prior.Target,target) > .1f || MathF.Abs(actor.Y-prior.Actor.Y) > .1f)
            return default;

        var current = PlanarDistance(actor,target);
        var relativeClose = PlanarDistance(prior.Actor,prior.Target) - current;
        var actorClose = PlanarDistance(prior.Actor,target) - current;
        var close = MathF.Min(relativeClose,actorClose);
        var speed = close * 1000 / (now-prior.At);
        var gap = current-hitboxRadius-XaiverMeleeUptime.MeleeReach;
        if (!float.IsFinite(gap) || gap <= 0 || !float.IsFinite(speed) || speed is < 1.5f or > 10 || close < .04f)
            return default;
        return new(key,gap,speed,now);
    }

    private static float PlanarDistance(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X,a.Z),new(b.X,b.Z));
    private static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
}
