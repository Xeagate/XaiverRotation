using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverMachinistFillerStep;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMachinistFillerTests
{
    internal static void Run()
    {
        // Synthetic verified-base / heated row pairs. No reconstructed last-cast history.
        static XaiverMachinistFillerStep Next(uint action, float seconds, int level = 100) =>
            XaiverMachinistFiller.Next(level, seconds, action, 11, 12, 21, 22);
        foreach (var (first, second, third) in new[] { (11u, 21u, 31u), (12u, 22u, 32u) })
        {
            foreach (var (previous, expected, root, adjusted) in new[]
                     { (first, Slug, 21u, second), (second, Clean, 31u, third) })
            {
                // A tool or an ability intervened; the game's combo action is still the last combo hit.
                foreach (var timer in new[] { 20f, 5f, .08f })
                    if (Next(previous, timer) != expected ||
                        XaiverMachinistFiller.CanRestartAfterRejection(root, root + 1, adjusted, true, true))
                        throw new Exception("Rejected continuation reset an active Machinist combo.");
                if (!XaiverMachinistFiller.CanRestartAfterRejection(root, root + 1, adjusted, false, true) ||
                    !XaiverMachinistFiller.CanRestartAfterRejection(root, root + 1, adjusted, true, false))
                    throw new Exception("A disabled continuation should not freeze enabled starter filler.");
                foreach (var timer in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                    if (Next(previous, timer) != Split)
                        throw new Exception("An invalid or expired native combo cannot authorize a continuation.");
            }
            if (Next(first, 6, 1) != Split || Next(first, 6, 2) != Slug ||
                Next(second, 6, 25) != Split || Next(second, 6, 26) != Clean || Next(third, 6) != Split)
                throw new Exception("Level sync or combo completion must not select a locked continuation.");
        }
        if (Next(0, 5) != Split || Next(999, 5) != Split ||
            XaiverMachinistFiller.Next(100, 5, 0, 0, 0, 0, 0) != Split ||
            XaiverMachinistFiller.CanRestartAfterRejection(0, 22, 22, false, false) ||
            XaiverMachinistFiller.CanRestartAfterRejection(21, 22, 0, true, false) ||
            XaiverMachinistFiller.CanRestartAfterRejection(21, 22, 99, true, false))
            throw new Exception("Missing or mismatched rows must not synthesize a chain or disabled switch.");
        if (!XaiverMachinistFiller.CanSaveExpiringClean(1.3f, .2f, 2.5f, 80, 1, 8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(.2f, .2f, 2.5f, 80, 1, 8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(3f, .2f, 2.5f, 80, 1, 8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(1.3f, .2f, 2.5f, 90, 1, 8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(1.3f, .2f, 2.5f, 80, 2, 8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(1.3f, .2f, 2.5f, 80, 1, 2.8f) ||
            XaiverMachinistFiller.CanSaveExpiringClean(1.3f, .2f, 2.5f, 80, 1, null))
            throw new Exception("Expiring combo priority must not cap Drill or battery.");
        Console.WriteLine("PASS: MCH native combo continuation, rejection, disabled skills and expiry.");
    }
}
