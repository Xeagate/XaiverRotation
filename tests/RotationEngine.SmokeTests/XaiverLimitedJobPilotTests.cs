using System;
using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverLimitedJobPilot;

namespace XaiverRotation.SmokeTests;

internal static class XaiverLimitedJobPilotTests
{
    public static void Run()
    {
        static bool Any(uint _) => true;
        static void Eq(uint want, uint actual)
        {
            if (want != actual) throw new InvalidOperationException($"Limited pilot expected {want}; got {actual}.");
        }

        var equipped = new uint[BlueMageSlotCount];
        Eq(0, BlueMage(equipped, false, Any));
        equipped[23] = WaterCannon;
        Eq(WaterCannon, BlueMage(equipped, false, Any));
        Eq(0, BlueMage(equipped.AsSpan(0, 23), false, Any));
        Eq(0, BlueMage(equipped, true, Any));
        equipped[0] = SonicBoom;
        Eq(SonicBoom, BlueMage(equipped, false, Any));
        Eq(WaterCannon, BlueMage(equipped, false, row => row == WaterCannon));
        Eq(0, BlueMage(equipped, false, _ => false));

        Eq(SmashAxe, Beastmaster(50, 0, 0, Any));
        Eq(AxebladeBite, Beastmaster(50, SmashAxe, 4, Any));
        Eq(Shieldsplitter, Beastmaster(50, AxebladeBite, 4, Any));
        Eq(SmashAxe, Beastmaster(50, Shieldsplitter, 4, Any));
        Eq(SmashAxe, Beastmaster(1, SmashAxe, 4, Any));
        Eq(SmashAxe, Beastmaster(11, AxebladeBite, 4, Any));
        Eq(0, Beastmaster(50, AxebladeBite, 4, row => row != Shieldsplitter));
        Eq(0, Beastmaster(50, 1, 4, Any));
        Eq(0, Beastmaster(50, SmashAxe, float.NaN, Any));
        Eq(0, Beastmaster(51, SmashAxe, 4, Any));
        for (uint territory = 0x53A; territory <= 0x53F; territory++)
            if (AllowsBoard(43, territory) != (territory is >= 0x53B and <= 0x53E) ||
                AllowsBoard(36, territory) || AllowsTerritory(territory))
                throw new InvalidOperationException("Board opt-in leaked into other territories or jobs");
        if (!AllowsTerritory(148) || AllowsTerritory(0) || AllowsTerritory(733))
            throw new InvalidOperationException("Limited job open-world allowlist changed.");
    }
}
