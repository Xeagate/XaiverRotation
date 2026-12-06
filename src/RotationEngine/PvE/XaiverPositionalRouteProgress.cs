using System.Numerics;

namespace XaiverRotation.Engine;

public enum XaiverPositionalRouteState { Following, Arrived, ScopeChanged, Unsafe, OffRoute, Stalled, Expired, Paused }

public readonly record struct XaiverPositionalRouteScope(uint Territory, ulong Actor, ulong Target);

/// <summary>Tracks an immutable route without moving the character or controlling a route provider.</summary>
public sealed class XaiverPositionalRouteProgress(
    XaiverPositionalRouteScope scope, Vector3 start, IReadOnlyList<Vector3> waypoints, long startedAt)
{
    private const float ArrivalDistance = .22f;
    private const float MaxDeviation = .55f;
    private const float MinimumProgress = .12f;
    private readonly Vector3[] points = waypoints.ToArray();
    private Vector3 segmentStart = start;
    private readonly long began = startedAt;
    private long lastObservation = startedAt, lastProgress = startedAt;
    private float progressMark;
    public int Next { get; private set; }
    public XaiverPositionalRouteState State { get; private set; }

    public XaiverPositionalRouteState Observe(XaiverPositionalRouteScope observed, Vector3 actor, long now,
        bool safe, bool manualOverride = false, int? providerNext = null)
    {
        if (State != XaiverPositionalRouteState.Following) return State;
        if (scope != observed) return State = XaiverPositionalRouteState.ScopeChanged;
        if (manualOverride) return State = XaiverPositionalRouteState.Paused;
        if (!safe) return State = XaiverPositionalRouteState.Unsafe;
        if (now < lastObservation || now - began > (providerNext.HasValue ? 3_000 : 6_000))
            return State = XaiverPositionalRouteState.Expired;
        lastObservation = now;
        if (points.Length == 0) return State = XaiverPositionalRouteState.Arrived;
        if (providerNext is int index)
        {
            if (index < Next || index >= points.Length) return State = XaiverPositionalRouteState.OffRoute;
            while (Next < index) Advance(now);
        }
        else
        {
            while (Next < points.Length - 1 &&
                   Vector3.DistanceSquared(actor, points[Next]) <= ArrivalDistance * ArrivalDistance)
                Advance(now);
        }

        var remaining = points[Next] - segmentStart;
        var length = remaining.Length();
        var along = length > .001f ? Math.Clamp(Vector3.Dot(actor - segmentStart, remaining) / length, 0, length) : 0;
        var onRoute = length > .001f ? segmentStart + remaining * (along / length) : segmentStart;
        if (Vector3.DistanceSquared(actor, onRoute) is not <= MaxDeviation * MaxDeviation)
            return State = XaiverPositionalRouteState.OffRoute;
        if (Next == points.Length - 1 && Vector3.DistanceSquared(actor, points[Next]) <= ArrivalDistance * ArrivalDistance)
            return State = XaiverPositionalRouteState.Arrived;

        if (along >= progressMark + MinimumProgress)
        {
            progressMark = along;
            lastProgress = now;
        }
        if (providerNext.HasValue && now - lastProgress >= 850) return State = XaiverPositionalRouteState.Stalled;
        return State;
    }

    private void Advance(long now)
    {
        segmentStart = points[Next++];
        progressMark = 0;
        lastProgress = now;
    }
}
