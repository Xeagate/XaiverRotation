using System.Numerics;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;

internal static class XaiverMonkRangedChakraTests
{
    internal static void Run()
    {
        static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Ranged Chakra: "+name);
        }
        var counts = 0;
        foreach (int level in new[]{15,39,40,70,73,74,96,100})
        foreach (float distance in new[]{float.NaN,0f,3f,3.01f,4.99f,5f,5.01f,6f,8f,10f,10.01f,20f})
        foreach (int chakra in new[]{-1,0,4,5,9,10,11})
        foreach (bool enabled in new[]{false,true})
        foreach (bool combat in new[]{false,true})
        foreach (bool engaged in new[]{false,true})
        foreach (bool gcd in new[]{false,true})
        foreach (bool weave in new[]{false,true})
        foreach (bool reply in new[]{false,true})
        {
            var expected=enabled&&combat&&engaged&&(gcd||weave)&&!reply&&level>=40&&
                float.IsFinite(distance)&&distance>3&&distance<=10&&chakra>=5&&chakra<=10;
            Check(XaiverMonkRangedChakra.MaySpend(enabled,combat,engaged,gcd,weave,reply,level,chakra,distance)==expected,"eligibility matrix");
            counts++;
        }
        Check(XaiverMonkRangedChakra.ExpectedRow(39)==0&&XaiverMonkRangedChakra.ExpectedRow(40)==25763&&
            XaiverMonkRangedChakra.ExpectedRow(70)==25763&&XaiverMonkRangedChakra.ExpectedRow(74)==16474&&
            XaiverMonkRangedChakra.ExpectedRow(96)==16474&&XaiverMonkRangedChakra.ExpectedRow(100)==16474,"synced trait");
        Check(!XaiverMeleeQuickPolicy.Default(20).Has(XaiverMeleeQuickOption.MonkRangedChakra)&&
            !XaiverMeleeQuickPolicy.Default(20).Has(XaiverMeleeQuickOption.NoMeditation),"new option OFF, unchanged meditation default");
        Check(XaiverMeleeQuickPolicy.Toggle(XaiverMeleeQuickOption.NoMeditation,XaiverMeleeQuickOption.MonkRangedChakra)
            .Has(XaiverMeleeQuickOption.NoMeditation),"independent preferences");
        Check(XaiverMonkRangedChakra.PotentialCollateral(Vector2.Zero,2,new(14,0),1)&&
            !XaiverMonkRangedChakra.PotentialCollateral(Vector2.Zero,2,new(14.01f,0),1)&&
            XaiverMonkRangedChakra.PotentialCollateral(Vector2.Zero,2,new(float.NaN,0),1),"conservative expanded footprint");
        Check(XaiverMonkRangedChakra.WaitingForGauge(5,5,1000,1100)&&
            !XaiverMonkRangedChakra.WaitingForGauge(5,0,1000,1100)&&
            XaiverMonkRangedChakra.WaitingForGauge(10,10,1000,2199)&&
            XaiverMonkRangedChakra.WaitingForGauge(10,9,1000,2199)&&
            !XaiverMonkRangedChakra.WaitingForGauge(10,5,1000,2199)&&
            !XaiverMonkRangedChakra.WaitingForGauge(10,10,1000,2200),"accepted receipt, observed consumption and bounded time");
        Console.WriteLine($"PASS: {counts} ranged MNK eligibility combinations, synced row, exact footprint bounds, independent switch, accepted Chakra receipt.");
    }
}
