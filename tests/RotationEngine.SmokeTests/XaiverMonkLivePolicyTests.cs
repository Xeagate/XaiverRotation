using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMonkLivePolicyTests
{
    public static void Run()
    {
        const XaiverMonkBeastForm opo = XaiverMonkBeastForm.Opo, raptor = XaiverMonkBeastForm.Raptor,
            coeurl = XaiverMonkBeastForm.Coeurl, none = XaiverMonkBeastForm.None;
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
