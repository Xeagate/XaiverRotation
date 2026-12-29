using System;
using XaiverRotation.Engine;

internal static class XaiverUcobDrkTeamBurstTests
{
    public static void Run()
    {
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        // Real primary/secondary party onset: Searing 36.12/36.181; second
        // distinct received/target effect Chain 36.969/37.652; Embolden 38.622/37.787.
        foreach(var start in new[]{36120L,36181L})
        {
            Check(XaiverUcobDrkTeamBurst.HoldOpening(true,1,6800,false,false),"Do not burn original early opener.");
            Check(XaiverUcobDrkTeamBurst.HoldOpening(true,1,start,false,
                XaiverUcobDrkTeamBurst.InTeamBurst([(2703,19f)],[])),"Single first buff does not release.");
            Check(!XaiverUcobDrkTeamBurst.HoldOpening(true,1,start+1500,false,
                XaiverUcobDrkTeamBurst.InTeamBurst([(2703,18f)],[(1221,19f)])),"Real team effects release opener.");
        }
        Check(!XaiverUcobDrkTeamBurst.HoldOpening(false,1,6800,false,false),"No V4 consent must retain normal opener.");
        Check(!XaiverUcobDrkTeamBurst.HoldOpening(true,1,41500,false,false),"Bounded fallback never stalls.");
        Check(!XaiverUcobDrkTeamBurst.HoldOpening(true,1,null,false,false),"Missing combat clock not a hold.");
        Check(!XaiverUcobDrkTeamBurst.HoldOpening(true,1,19000,true,false),"Released opener cannot re-hold.");
        Check(!XaiverUcobDrkTeamBurst.HoldOpening(true,2,20000,false,false),"Outside P1 do not hold opening.");
        Check(!XaiverUcobDrkTeamBurst.InTeamBurst([(2703,19f),(2703,18f)],[(1221,float.NaN)]),"Duplicate, malformed buff can't grant.");
        Check(XaiverUcobDrkTeamBurst.MedicineSlot(true,1,38000,true)==1 &&
            XaiverUcobDrkTeamBurst.MedicineSlot(true,3,330900,true)==2 &&
            XaiverUcobDrkTeamBurst.MedicineSlot(true,3,465700,true)==2 &&
            XaiverUcobDrkTeamBurst.MedicineSlot(true,5,855500,true)==3 &&
            XaiverUcobDrkTeamBurst.MedicineSlot(true,5,1017795,true)==0,"Three actual group windows, late potion outside windows.");
        Check(XaiverUcobDrkTeamBurst.MedicineSlot(true,3,465700,false)==0 &&
            XaiverUcobDrkTeamBurst.MedicineSlot(false,3,465700,true)==0,"No effect or consent means no potion.");
        foreach(var slot in new[]{1,2,3}){
            Check(XaiverUcobDrkTeamBurst.MayPrepareMedicine(slot,XaiverMedicineStart.Opening,false,true,true,true),"Eligible next native starter only.");
            Check(!XaiverUcobDrkTeamBurst.MayPrepareMedicine(slot,XaiverMedicineStart.Opening,true,true,true,true) &&
             !XaiverUcobDrkTeamBurst.MayPrepareMedicine(slot,XaiverMedicineStart.Opening,false,false,true,true) &&
             !XaiverUcobDrkTeamBurst.MayPrepareMedicine(slot,XaiverMedicineStart.Opening,false,true,false,true) &&
             !XaiverUcobDrkTeamBurst.MayPrepareMedicine(slot,XaiverMedicineStart.Opening,false,true,true,false),"Do not consume twice or without legal weave, ready skill, enable.");
        }
        Check(!XaiverUcobDrkTeamBurst.MayPrepareMedicine(1,XaiverMedicineStart.SecondBurst,false,true,true,true) &&
            XaiverUcobDrkTeamBurst.MayPrepareMedicine(2,XaiverMedicineStart.SecondBurst,false,true,true,true),"Honor user's second-window settings.");
        Check(XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,3,329000,false,false,true) &&
            XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,5,850000,false,false,true) &&
            !XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,3,329000,true,false,true) &&
            !XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,3,329000,false,false,false) &&
            !XaiverUcobDrkTeamBurst.HoldMedicineStarter(true,3,335000,false,false,true),"Bounded next-starter wait only if an actual selected item is ready.");
        Console.WriteLine("PASS UCoB V4 real team opener delay, bounded fallback, three native potion slots and consent");
    }
}
