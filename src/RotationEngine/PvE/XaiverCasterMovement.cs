using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Read-only movement observation for caster spell admission.</summary>
public sealed class XaiverCasterMovement
{
    private const long SettleMilliseconds = 280;
    private const long AnchorMilliseconds = 180;
    private const float MinimumTravelSquared = 0.004f;
    private Vector3 anchor;
    private bool initialized;
    private long anchorAt, lastReadAt, lastMovementAt, movingSince = -1;

    public void Reset()
    {
        initialized = false;
        movingSince = -1;
    }

    public (bool Stationary, long MovementAge) Observe(Vector3 position, long now)
    {
        var finite = float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
        if (!finite || !initialized || now < lastReadAt)
        {
            initialized = finite;
            anchor = position;
            anchorAt = lastReadAt = lastMovementAt = now;
            movingSince = -1;
            return (false, 0);
        }

        lastReadAt = now;
        var delta = Vector3.DistanceSquared(position, anchor);
        if (!float.IsFinite(delta))
        {
            Reset();
            return (false, 0);
        }
        if (delta > MinimumTravelSquared)
        {
            if (movingSince < 0 || now - lastMovementAt >= SettleMilliseconds) movingSince = now;
            anchor = position;
            anchorAt = lastMovementAt = now;
        }
        else if (now - anchorAt >= AnchorMilliseconds)
        {
            // Accumulate small frame deltas, but do not let stationary drift accumulate forever.
            anchor = position;
            anchorAt = now;
        }

        var stationary = now - lastMovementAt >= SettleMilliseconds;
        if (stationary) movingSince = -1;
        return (stationary, movingSince < 0 ? 0 : now - movingSince);
    }
}
