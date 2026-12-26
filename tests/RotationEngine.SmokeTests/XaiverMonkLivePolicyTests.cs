using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMonkLivePolicyTests
{
    public static void Run()
    {
        const XaiverMonkBeastForm opo = XaiverMonkBeastForm.Opo, raptor = XaiverMonkBeastForm.Raptor,
            coeurl = XaiverMonkBeastForm.Coeurl, none = XaiverMonkBeastForm.None;
        Check(XaiverMonkLivePolicy.IsStandaloneBalanceLevel(50) &&
              XaiverMonkLivePolicy.IsStandaloneBalanceLevel(59) &&
              !XaiverMonkLivePolicy.IsStandaloneBalanceLevel(49) &&
              !XaiverMonkLivePolicy.IsStandaloneBalanceLevel(60),
            "Perfect Balance is learned at 50, Enhanced Perfect Balance and Masterful Blitz at 60.");
        Check(XaiverMonkLivePolicy.MayStartBalance(50, true, false, false, true, false, false, true) &&
              XaiverMonkLivePolicy.MayStartBalance(59, true, false, false, true, true, false, true),
            "Synced 50-59 Perfect Balance must not depend on Masterful Blitz.");
        Check(!XaiverMonkLivePolicy.MayStartBalance(49, true, false, false, true, true, true, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(50, false, false, false, true, false, false, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(50, true, true, false, true, false, false, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(50, true, false, true, true, false, false, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(50, true, false, false, false, false, false, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(50, true, false, false, true, false, false, false),
            "Low-level balance still requires post-Opo, unlock, switch, no active buff and empty native Beast Chakra.");
        Check(!XaiverMonkLivePolicy.MayStartBalance(60, true, false, false, true, false, true, true) &&
              !XaiverMonkLivePolicy.MayStartBalance(60, true, false, false, true, true, false, true) &&
              XaiverMonkLivePolicy.MayStartBalance(60, true, false, false, true, true, true, true),
            "At 60+, the existing Blitz and action enable gates are unchanged.");
        Check(XaiverMonkLivePolicy.BalanceCandidates(false, none, none) == (opo | raptor | coeurl),
            "Lunar can start with any available valid form.");
        Check(XaiverMonkLivePolicy.BalanceCandidates(false, raptor, raptor) == raptor,
            "Default Lunar must continue the actual first form after a delayed or manual start.");
        Check(XaiverMonkLivePolicy.BalanceCandidates(false, coeurl, coeurl) == coeurl,
            "Lunar may not fall back to an unrelated form.");
        Check(XaiverMonkLivePolicy.BalanceCandidates(true, opo, opo | raptor) == coeurl,
            "Solar may only select the missing form; no duplicates if unavailable.");
        Check(XaiverMonkLivePolicy.BalanceCandidates(true, opo, opo | raptor | coeurl) == none,
            "A full Solar gauge may not start an extra form attack.");
        Check(XaiverMonkLivePolicy.WithinGcdHandoff(true, 2039, 1940) &&
              !XaiverMonkLivePolicy.WithinGcdHandoff(true, 2041, 1940) &&
              !XaiverMonkLivePolicy.WithinGcdHandoff(false, 1950, 1940) &&
              !XaiverMonkLivePolicy.WithinGcdHandoff(true, 0, 0),
            "A stale or unrelated positional request cannot keep a ready form GCD waiting.");
        Console.WriteLine("PASS: Monk Beast Chakra route and positional GCD handoff.");
    }

    private static void Check(bool condition, string failure)
    {
        if (!condition) throw new Exception(failure);
    }
}
