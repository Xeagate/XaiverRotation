using Xaiver.Dalamud;
using XaiverRotation.Engine;
internal enum ActionType { Item }
internal enum ClientLanguage { English }
internal readonly record struct Item(string Name);
internal sealed class TestDataManager
{
    internal TestItemSheet GetExcelSheet<T>(ClientLanguage language)=>new();
}
internal sealed class TestItemSheet
{
    internal bool TryGetRow(uint row,out Item item)
    {
        item=new(row switch{49234=>"Grade 2 Gemdraught of Strength",49235=>"Grade 3 Gemdraught of Strength",49236=>"Grade 3 Gemdraught of Dexterity",_=>""});
        return item.Name!="";
    }
}

internal unsafe struct InventoryManager
{
    internal static InventoryManager* Current;
    internal bool Hq,Nq;
    internal static InventoryManager* Instance()=>Current;
    internal int GetInventoryItemCount(uint id,bool hq)=>id==49234&&(hq?Hq:Nq)?1:0;
}
internal struct ActionManager
{
    internal bool ActionQueued,Cooling;
    internal float AnimationLock;
    internal uint Status;
    internal bool IsRecastTimerActive(ActionType type,uint item)=>Cooling;
    internal uint GetActionStatus(ActionType type,uint item,ulong target)=>target==0xE0000000?Status:999;
}
internal sealed class Local
{
    internal uint CurrentHp=100;
    internal ulong GameObjectId=123;
    internal bool IsDead,IsCasting;
    internal Job ClassJob=new();
}
internal sealed class Job { internal uint RowId=32; }
internal sealed class Table { internal Local? LocalPlayer=new(); }
internal sealed class Client
{
    internal bool IsLoggedIn=true,IsPvP;
    internal uint TerritoryType=733;
}
internal static partial class Plugin
{
    internal static Client ClientState=new();
    internal static Table ObjectTable=new();
    internal static bool Transitioning,ViewingCutscene,IsTraining,IsTeachingProbe,Ack;
    internal static Configuration Config=new();
    internal static TestDataManager DataManager=new();
    internal static XaiverJobCombatOption EffectiveOptions= XaiverJobCombatOption.None;
    internal static XaiverJobCombatOption CombatOptionsFor(uint job)=>EffectiveOptions;
    internal static long? Clock=0;
    internal static unsafe bool WaitingForActionConfirmation(ActionManager* m,long now)=>Ack;
    internal static Configuration GetBurstMedicineConfiguration()=>Config;
    internal static long? ObservedCombatElapsed(ulong actor,long now)=>Clock;
}
internal static partial class NativeHarness
{
    static bool Authorized=true;
    static bool TimedMode(uint job,Configuration? config)=>config?.TimedMedicineFor(job)==true;
    static bool CooldownMode(uint job,Configuration? config)=>config?.CooldownMedicineFor(job)==true;
    static uint TimedItem(uint job,Configuration config)=>config.BurstMedicineChoices.GetValueOrDefault(XaiverBurstMedicineChoice.JobStat(job)!.Value);
    static bool IsAutomaticEnabled(uint job,Configuration config)=>Authorized&&XaiverBurstMedicineChoice.HasAutomaticTiming(job);
    internal static unsafe void Run()
    {
        const uint job=32,row=49234,hq=row+1_000_000;
        const long start=1000;
        var cfg=Plugin.Config;
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.CooldownReady);
        cfg.BurstMedicineChoices[XaiverPotionStat.Strength]=row;
        var w=new XaiverObservedMedicineWindow();
        w.Cooldown.Activate(true,false,new(123,job,733,start),true,row);
        ActionManager* m=stackalloc ActionManager[1];*m=default;
        InventoryManager inv=new(){Hq=true};
        InventoryManager.Current=&inv;
        int count=0;
        void Need(bool ok,string what){if(!ok)throw new Exception(what);count++;}
        bool Due(long elapsed,bool legal=true)
        {Plugin.Clock=elapsed;return CooldownDue(m,job,cfg,w,start+elapsed,legal);}
        Need(!Due(0),"out of combat");
        Plugin.Condition[ConditionFlag.InCombat]=true;
        Need(!Due(1,false),"legal weave unmet");
        m->ActionQueued=true;Need(!Due(2),"queued action");m->ActionQueued=false;
        m->AnimationLock=.3f;Need(!Due(3),"native lock");m->AnimationLock=0;
        Plugin.Ack=true;Need(!Due(4),"native pending confirmation");Plugin.Ack=false;
        Authorized=false;Need(!Due(5),"120/HUD authorization disabled");Authorized=true;
        Plugin.ObjectTable.LocalPlayer!.IsDead=true;Need(!Due(6),"dead");Plugin.ObjectTable.LocalPlayer.IsDead=false;
        Plugin.IsTraining=true;Need(!Due(7),"training");Plugin.IsTraining=false;
        Plugin.IsTeachingProbe=true;Need(!Due(7),"teaching probe");Plugin.IsTeachingProbe=false;
        Plugin.Transitioning=true;Need(!Due(7),"transition");Plugin.Transitioning=false;
        Plugin.ViewingCutscene=true;Need(!Due(7),"cutscene");Plugin.ViewingCutscene=false;
        Plugin.ObjectTable.LocalPlayer.IsCasting=true;Need(!Due(7),"casting");Plugin.ObjectTable.LocalPlayer.IsCasting=false;
        Plugin.ClientState.IsPvP=true;Need(!Due(8),"PvP");Plugin.ClientState.IsPvP=false;
        inv.Hq=false;Need(!Due(9),"no inventory");inv.Hq=true;
        m->Status=565;Need(!Due(10),"native rejection");m->Status=0;
        m->Cooling=true;Need(!Due(11),"on cooldown");m->Cooling=false;
        Need(Due(12),"first legal ready");
        Need(!ClaimCooldownRequest(job,w,start+12,row)&&ClaimCooldownRequest(job,w,start+12,hq),"exact selected quality pre-submit claim");
        Need(!Due(13)&&!ClaimCooldownRequest(job,w,start+13,hq),"no retry on ambiguous or refused request");
        m->Cooling=true;Need(!Due(200),"observe cooldown");m->Cooling=false;
        Need(Due(400)&&ClaimCooldownRequest(job,w,start+400,hq),"cooldown ready again, exactly one request");
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.Burst);
        Need(!Due(401)&&!ClaimCooldownRequest(job,w,start+401,hq),"mode change cannot dispatch a new item in same pull");
        // Original V5 explicit row permission is independent of the saved item,
        // but only under burst mode with effective 120 enabled.
        const uint explicitRow=49235;
        var v5=new XaiverObservedMedicineWindow();
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.Burst);
        cfg.BurstMedicineChoices[XaiverPotionStat.Strength]=row;
        Plugin.EffectiveOptions=XaiverJobCombatOption.None;
        Need(BurstMode(job,cfg,v5),"burst selected without latch");
        Need(AvailableRows(job).Single()==row&&AvailableRows(job,explicitRow).Single()==explicitRow,"actual row resolver keeps saved and V5 selection distinct");
        Need(!AvailableRows(job,0).Any()&&!AvailableRows(job,49236).Any()&&!AvailableRows(job,99999).Any(),"disabled/wrong-stat/missing explicit row never falls back");
        Authorized=false;
        Need(!AvailableRows(job).Any()&&AvailableRows(job,explicitRow).Single()==explicitRow,"V5 explicit row independent of saved medicine permission");
        Authorized=true;
        Need(ClaimCooldownRequest(job,v5,start+500,explicitRow,explicitRow),"explicit V5 row independent of saved row");
        Need(!ClaimCooldownRequest(job,v5,start+500,hq,explicitRow),"V5 explicit row cannot fall through saved row");
        Need(!ClaimCooldownRequest(job,v5,start+500,row,0),"disabled explicit row blocked");
        Plugin.EffectiveOptions=XaiverJobCombatOption.HoldBurst;
        Need(!ClaimCooldownRequest(job,v5,start+500,explicitRow,explicitRow),"effective 120 disabled blocks V5");
        Plugin.EffectiveOptions=XaiverJobCombatOption.None;
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.Elapsed);
        Need(!BurstMode(job,cfg,v5)&&!ClaimCooldownRequest(job,v5,start+500,explicitRow,explicitRow),"elapsed selected excludes V5");
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.CooldownReady);
        Need(!BurstMode(job,cfg,v5)&&!ClaimCooldownRequest(job,v5,start+500,explicitRow,explicitRow),"cooldown selected excludes V5");
        cfg.SetMedicineTiming(job,XaiverMedicineTiming.Burst);
        w.Cooldown.Suspend();
        Need(!BurstMode(job,cfg,w)&&!ClaimCooldownRequest(job,w,start+500,explicitRow,explicitRow),"cooldown activation latch excludes V5");
        v5.Timed.Activate(true,false,new(123,job,733,start),true,new XaiverTimedMedicinePlan(0,200,-1),row);
        Need(!BurstMode(job,cfg,v5)&&!ClaimCooldownRequest(job,v5,start+500,explicitRow,explicitRow),"elapsed activation latch excludes V5");
        InventoryManager.Current=null;
        Console.WriteLine($"PASS {count} actual CooldownDue/ClaimCooldownRequest native-controller source assertions (synthetic manager only).");
    }
}
