using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Requires a short run of position samples before opting into a hardcast.</summary>
public struct XaiverReaperMovementObservation
{
    private const long StationaryMilliseconds = 280;
    private const long CommunioStationaryMilliseconds = 120;
    private const long MaximumSampleGap = 150;
    public bool CommunioStationary(long now) => hasSample && now >= lastSample &&
        now - lastSample <= MaximumSampleGap && now - stationarySince >= CommunioStationaryMilliseconds;
    private const float PositionToleranceSquared = 0.0001f;
    private Vector3 anchor;
    private long stationarySince;
    private long lastSample;
    private bool hasSample;

    public bool Observe(Vector3 position, long now)
    {
        var valid = float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
        if (!valid)
        {
            hasSample = false;
            return false;
        }

        // Compare to a stationary anchor, not just the previous frame, so that
        // slow walking cannot look stationary at a high frame rate.
        if (!hasSample || now < lastSample || now - lastSample > MaximumSampleGap ||
            Vector3.DistanceSquared(position, anchor) > PositionToleranceSquared)
        {
            anchor = position;
            stationarySince = now;
        }
        hasSample = true;
        lastSample = now;
        return now - stationarySince >= StationaryMilliseconds;
    }

    public static bool MayCastHarpe(int adjustedCastTime, bool allowStationaryHardcast, bool stationary) =>
        adjustedCastTime == 0 || adjustedCastTime > 0 && allowStationaryHardcast && stationary;
}
