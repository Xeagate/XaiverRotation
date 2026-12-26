using Gate = XaiverRotation.Engine.XaiverVerifiedStatusGate;
internal static class XaiverVerifiedStatusGateTests
{
    internal static void Run()
    {
        Check(Enumerable.Range(1, 6000).Count(i => Gate.InvulnerabilityId((uint)i)) == 32, "verified list count");
        Check(Gate.InvulnerabilityBlocks(394, 3, true, false, true), "observed enemy immunity");
        Check(!Gate.InvulnerabilityBlocks(394, 3, true, false, false), "ally unaffected");
        Check(!Gate.InvulnerabilityBlocks(394, 3, false, false, true), "unverified spreadsheet row");
        Check(!Gate.InvulnerabilityBlocks(394, 0, true, false, true), "expired transient");
        Check(Gate.InvulnerabilityBlocks(394, 0, true, true, true), "confirmed permanent");
        Check(!Gate.InvulnerabilityBlocks(394, float.NaN, true, true, true), "unknown timer");
        Check(!Gate.InvulnerabilityBlocks(0, 100, true, false, true), "invalid ID");
        Check(!Gate.InvulnerabilityBlocks(960, 100, true, false, true), "own stop status not target immunity");
        Check(!Gate.InvulnerabilityBlocks(1382, 100, true, false, true), "duty-specific status not imported");
        Check(Gate.TargetImmunityBlocksSubmission(7549, 20, 70, 4, true, false), "ordinary hostile submission still blocked");
        Check(!Gate.TargetImmunityBlocksSubmission(7549, 20, 70, 4, true, true), "verified Feint mitigation allowed");
        Check(!Gate.TargetImmunityBlocksSubmission(7560, 25, 8, 4, true, true), "verified Addle mitigation allowed");
        Check(!Gate.TargetImmunityBlocksSubmission(2887, 31, 70, 4, true, true), "verified Dismantle allowed");
        Check(Gate.TargetImmunityBlocksSubmission(7549, 20, 21, 4, true, true), "unlearned Feint rejected");
        Check(Gate.TargetImmunityBlocksSubmission(7560, 20, 100, 4, true, true), "wrong job rejected");
        Check(Gate.TargetImmunityBlocksSubmission(2887, 31, 70, 2, true, true), "wrong category blocked");
        Check(Gate.TargetImmunityBlocksSubmission(3558, 23, 100, 4, true, true), "damage cannot use mitigation exception");
        Check(!Gate.TargetImmunityBlocksSubmission(3558, 23, 100, 4, false, false), "ordinary vulnerable target unchanged");
        Check(Gate.StopBlocks(960, 3, true, false, true, true, 4, 0), "full stop, even instant");
        Check(!Gate.StopBlocks(960, 3, true, false, false, true, 4, 0), "other actor status not used");
        Check(!Gate.StopBlocks(960, 3, true, false, true, false, 4, 0), "out of duty");
        Check(!Gate.StopBlocks(960, 3, false, false, true, true, 4, 0), "unverified row");
        Check(!Gate.StopBlocks(960, 0, true, false, true, true, 4, 0), "expired full stop");
        Check(!Gate.StopBlocks(3793, 3, true, false, true, true, 2, 1000), "short cast fits");
        Check(Gate.StopBlocks(3793, 3, true, false, true, true, 2, 2000), "cast overlaps expiry");
        Check(Gate.StopBlocks(3793, 1.5f, true, false, true, true, 4, 0), "expiry window instant");
        Check(Gate.StopBlocks(3793, 0, true, false, true, true, 4, 0), "settlement window");
        Check(!Gate.StopBlocks(3793, float.NaN, true, false, true, true, 4, 0), "unknown timer");
        Check(!Gate.StopBlocks(3351, 1, true, false, true, true, 4, 0), "geometry-dependent excluded");
        Check(!Gate.StopBlocks(4768, 1, true, false, true, true, 4, 0), "movement-only excluded");
        Check(!Gate.StopBlocks(960, 3, true, false, true, true, 5, 0), "unknown action category");
        Console.WriteLine("PASS: pinned AE immunity, own full/timed stop, uncertainty, explicit exclusions.");
    }
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Verified status: " + name);
    }
}
