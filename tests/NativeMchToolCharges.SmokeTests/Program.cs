using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
unsafe
{
    var a = new ActionManager { DrillCurrent=1,BioCurrent=1,DrillGroup=9,BioGroup=9,Shared=57,MissingGroup=-1 };
    ActionManager.OverrideMax=-1;
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    foreach(var level in new uint[]{58,70,71,72,80,90,93,94,100})
    {
        Check(XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,level,57),$"Drill one real charge at synced level {level}");
        Check(XaiverMachinistToolChargeNative.HasUsableCharge(&a,16499,level,57)==(level>=72),$"Bio unlock at {level}");
        a.DrillCurrent=0; Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,level,57),"zero never sent");
        a.DrillCurrent=2; Check(XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,level,57)==(level>=94),"valid max at level");
        a.DrillCurrent=1;
    }
    Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,57,57),"locked");
    Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,2866,100,57),"not an exact tool");
    Check(!XaiverMachinistToolChargeNative.HasUsableCharge(null,16498,70,57),"null manager");
    Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,70,60),"wrong GCD reference");
    a.BioGroup=10;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,72,57),"no shared recast proof");a.BioGroup=9;
    a.FormMismatch=16499;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,72,57),"adjusted form mismatch");a.FormMismatch=0;
    a.MissingGroup=9;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,70,57),"missing native recast detail");a.MissingGroup=-1;
    ActionManager.OverrideMax=2;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,70,57),"contradictory synced cap");
    ActionManager.OverrideMax=0;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,100,57),"unavailable cap");
    ActionManager.OverrideMax=-1;
    a.DrillCurrent=0;a.BioCurrent=1;Check(!XaiverMachinistToolChargeNative.HasUsableCharge(&a,16498,94,57),"never infer from other shared row");
    Console.WriteLine("PASS: exact native synced Drill/Bioblaster charge proof and shared recast validation.");
}
