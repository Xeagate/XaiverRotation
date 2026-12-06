using System.Numerics;
using XaiverRotation.Engine;

internal static class XaiverReaperQuickOptionTests
{
    public static void Run()
    {
        if (!XaiverReaperMovementObservation.MayCastHarpe(0, false, false) ||
            !XaiverReaperMovementObservation.MayCastHarpe(1300, true, true) ||
            XaiverReaperMovementObservation.MayCastHarpe(1300, false, true) ||
            XaiverReaperMovementObservation.MayCastHarpe(1300, true, false) ||
            XaiverReaperMovementObservation.MayCastHarpe(-1, true, true))
            throw new Exception("Reaper may hardcast Harpe only when the additional ranged option is enabled and stationary.");

        var at = new Vector3(1, 2, 3);
        XaiverReaperMovementObservation movement = default;
        if (movement.Observe(at, 100) || movement.Observe(at, 240) ||
            movement.Observe(at, 379) || !movement.Observe(at, 380))
            throw new Exception("Hardcast requires consecutive stationary samples over at least 280 ms.");
        if (movement.Observe(at + new Vector3(0, .02f, 0), 396) ||
            movement.Observe(at + new Vector3(0, float.NaN, 0), 412) ||
            movement.Observe(at, 428) || movement.Observe(at, 720) ||
            movement.Observe(at, 710))
            throw new Exception("Vertical movement, invalid coordinates, a sampling gap and a reversed timestamp must fail closed.");

        movement = default;
        for (var frame = 0; frame < 45; frame++)
        {
            if (movement.Observe(at + new Vector3(frame * .005f, 0, 0), 100 + 16 * frame))
                throw new Exception("Slow movement across consecutive frames must not look like a stationary hardcast.");
        }
    }
}
