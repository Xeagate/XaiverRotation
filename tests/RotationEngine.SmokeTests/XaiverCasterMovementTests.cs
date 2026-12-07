using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverCasterMovementTests
{
    internal static void Run()
    {
        var motion = new XaiverCasterMovement();
        Check(!motion.Observe(Vector3.Zero, 1).Stationary, "first sample is not proof of stationary");
        Check(motion.Observe(Vector3.Zero, 285).Stationary, "standing after settling");
        // At ~144 Hz each position delta is below the old one-frame threshold.
        for (int i = 1; i <= 90; i++)
        {
            var sample = motion.Observe(new Vector3(.04f * i, 0, 0), 285 + 7 * i);
            if (i >= 2) Check(!sample.Stationary, "high-frame-rate movement must hold hardcasts");
            if (i == 90) Check(sample.MovementAge > 500, "sustained duration remains available to movement filler policy");
        }
        var end = new Vector3(3.6f, 0, 0);
        Check(!motion.Observe(end, 1100).Stationary, "no hardcast immediately on stopping");
        Check(motion.Observe(end, 1200).Stationary, "hardcasts resume after settling");
        for (int i = 0; i < 80; i++)
            Check(motion.Observe(end + new Vector3(i % 2 == 0 ? .005f : -.005f, 0, 0),
                1207 + i * 7).Stationary, "small stationary jitter must not keep blocking spells");
        Check(!motion.Observe(new Vector3(float.NaN, 0, 0), 1900).Stationary, "unknown sample is conservative");
        Check(!motion.Observe(end, 1910).Stationary, "a fresh sample must settle after invalid data");
        motion.Reset();
        Check(!motion.Observe(end, 2500).Stationary, "reset discards last combat observation");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
