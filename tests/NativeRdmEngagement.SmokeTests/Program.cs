using System.Numerics;
using System.Text.Json;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Game.ClientState.Objects.Enums;
using NativeAction=Lumina.Excel.Sheets.Action;

unsafe
{
    var manager=new ActionManager();
    Actor actor=new();Enemy enemy=new();
    int cases=0;
    void Reset()
    {
        manager=new(); actor=new();enemy=new();
        Plugin.IsTraining=false;Plugin.Allow=true;Plugin.TimelineExecutor.Active=false;Plugin.TimelinePlayback.IsArmed=false;
        Plugin.Condition.Combat=true;Plugin.ObjectTable.LocalPlayer=actor;Plugin.TargetManager.Target=enemy;
        Plugin.RedMageQuickOptions=XaiverRedMageQuickOption.Engagement;
        Plugin.DataManager.Sheet.Rows=new(){{16527,Row(16527,false,"Engagement")},{7515,Row(7515,true,"Displacement")}};
        ActionManager.Adjusted=16527;ActionManager.ManualAdjusted=7515;ActionManager.Count=ActionManager.ManualCount=ActionManager.Max=ActionManager.ManualMax=2;
        ActionManager.Group=ActionManager.ManualGroup=9;ActionManager.Status=0;ActionManager.CountCalls=0;ActionManager.DropOnRead=-1;
        ActionManager.GcdActive=true;ActionManager.Recast=2.5f;ActionManager.Elapsed=.6f;
        ActionManager.BeforeStatus=null;ActionManager.Attempts=ActionManager.Last=0;ActionManager.Reject=false;
    }
    NativeAction Row(uint a,bool movement,string name)=>new(a,new(35),new(112),new(0),new(4),40,movement,false,false,2,350,10,name);
    bool Gate(bool weave=true,int used=0)
    {
        var snapshot=manager;var m=&snapshot;return XaiverRedMageEngagement.CanUse(m,actor,2,weave,7503,used,0);
    }
    void Check(string label,bool expected,Action change,bool weave=true,int used=0)
    {
        Reset();change();if(Gate(weave,used)!=expected)throw new Exception(label);cases++;
    }
    foreach(var l in new uint[]{39,40,50,70,80,100})Check($"Lv{l}",l>=40,()=>actor.Level=l);
    Check("default",false,()=>Plugin.RedMageQuickOptions=XaiverRedMageQuickOption.None);
    Check("caster other",false,()=>actor.ClassJob=new(25));
    Check("outside",false,()=>enemy.Position=new(3.01f,0,0));
    Check("nan range",false,()=>enemy.Position=new(float.NaN,0,0));
    Check("same current target required",false,()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
    Check("wrong morph",false,()=>ActionManager.Adjusted=7515);
    Check("zero morph",false,()=>ActionManager.Adjusted=0);
    Check("manual row morphed",false,()=>ActionManager.ManualAdjusted=16527);
    Check("missing manual",false,()=>Plugin.DataManager.Sheet.Rows.Remove(7515));
    Check("invalid category",false,()=>Plugin.DataManager.Sheet.Rows[16527]=Row(16527,false,"Engagement") with{ClassJobCategory=new(999)});
    Check("new movement row",false,()=>Plugin.DataManager.Sheet.Rows[16527]=Row(16527,true,"Engagement"));
    Check("unknown group",false,()=>ActionManager.Group=ActionManager.ManualGroup=-1);
    Check("mixed group",false,()=>ActionManager.ManualGroup=8);
    Check("invalid max",false,()=>ActionManager.Max=1);
    Check("charge1",false,()=>ActionManager.Count=1);
    Check("manual charge1",false,()=>ActionManager.ManualCount=1);
    Check("charge race",false,()=>ActionManager.DropOnRead=3);
    Check("native status",false,()=>ActionManager.Status=1);
    Check("lock",false,()=>manager.AnimationLock=.1f);
    Check("queue",false,()=>manager.ActionQueued=true);
    Check("casting",false,()=>actor.StatusFlags=StatusFlags.IsCasting);
    Check("timeline armed",false,()=>Plugin.TimelinePlayback.IsArmed=true);
    Check("timeline owns",false,()=>Plugin.TimelineExecutor.Active=true);
    Check("training",false,()=>Plugin.IsTraining=true);
    Check("disabled skill",false,()=>Plugin.Allow=false);
    Check("out of combat",false,()=>Plugin.Condition.Combat=false);
    Check("target not fighting",false,()=>enemy.StatusFlags=StatusFlags.None);
    Check("target dead",false,()=>enemy.CurrentHp=0);
    Check("friendly",false,()=>enemy.Hostile=false);
    Check("no weave",false,()=>{},false);
    Check("weave count",false,()=>{},true,2);
    Check("gcd ready",false,()=>ActionManager.GcdActive=false);
    Check("clip",false,()=>ActionManager.Elapsed=2.2f);
    Check("late target",false,()=>ActionManager.BeforeStatus=()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
    Check("late morph",false,()=>ActionManager.BeforeStatus=()=>ActionManager.Adjusted=0);
    Check("late timeline",false,()=>ActionManager.BeforeStatus=()=>Plugin.TimelineExecutor.Active=true);
    Reset();
    if(!Gate())throw new Exception("expected initial selection");
    ActionManager.Count=ActionManager.ManualCount=1;
    if(Gate())throw new Exception("2->1 selection-to-submit race");
    Reset();
    if(!Gate()||!Gate())throw new Exception("expected final legal gate");
    manager.UseAction(ActionType.Action,16527,2);
    if(ActionManager.Count!=1||ActionManager.ManualCount!=1||Gate()||ActionManager.Attempts!=1||ActionManager.Last!=16527)throw new Exception("manual reserve");
    var retry=new XaiverActionRejectionBackoff();
    Reset();ActionManager.Reject=true;
    if(!Gate()||manager.UseAction(ActionType.Action,16527,2))throw new Exception("reject setup");
    retry.Record(16527,2,1000);
    for(var i=0;i<30;i++)if(!retry.IsBlocked(16527,2,1000+i)||retry.IsBlocked(7517,2,1000+i)||retry.IsBlocked(16527,3,1000+i))throw new Exception("scope");
    if(retry.IsBlocked(16527,2,1500))throw new Exception("retry expiry");
    if(XaiverPveActionIdentity.Resolve(16527,35,112,false,false)!="Engagement"||
       XaiverPveActionIdentity.Key(7515) is not null||!XaiverRotationEngine.FindPve(35)!.ActionNames.Contains("Engagement")||
       XaiverRotationEngine.FindPve(35)!.ActionNames.Contains("Displacement"))throw new Exception("catalog");
    if(!XaiverLocalActionRows.KnownPveRows().Any(x=>x.RowId==16527)||XaiverLocalActionRows.KnownPveRows().Any(x=>x.RowId==7515))throw new Exception("native catalog");
    if(JsonSerializer.Deserialize<XaiverRedMageQuickOption>("0").Has(XaiverRedMageQuickOption.Engagement)||
        !JsonSerializer.Deserialize<XaiverRedMageQuickOption>(JsonSerializer.Serialize(XaiverRedMageQuickOption.Engagement)).Has(XaiverRedMageQuickOption.Engagement))throw new Exception("serialization");
    Console.WriteLine($"PASS: real linked native RDM guard {cases} cases; final race, shared reserve, real catalog, scoped retry and serialized opt-in");
}
