using System.Numerics;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using NativeAction=Lumina.Excel.Sheets.Action;

unsafe
{
 const ulong self=0xE0000000;
 var manager=new ActionManager();Actor actor=new();Enemy enemy=new();
 Dictionary<string,uint> skills=new();
 bool hot=false;int cases=0;
 NativeAction Weaponskill(uint row,string name,uint level,int group,int additional=0)=>new(row,name,new(31),new(96),new(0),new(3),level,false,false,false,true,false,true,0,0,25,0,1,-1,0,group,additional);
 NativeAction Hyper()=>new(17209,"Hypercharge",new(31),new(96),new(67233),new(4),30,false,false,false,true,true,false,61,50,100,0,1,0,0,2,0);
 void Reset()
 {
  manager=new();actor=new();enemy=new();hot=false;
  Plugin.IsTraining=Plugin.Waiting=Plugin.TimelinePlayback.IsArmed=Plugin.TimelineExecutor.Active=false;
  Plugin.Allow=Plugin.Condition.Combat=true;Plugin.Disabled.Clear();Plugin.ObjectTable.LocalPlayer=actor;Plugin.TargetManager.Target=enemy;
  Plugin.JobGauges.Gauge=new();UIState.Present=UIState.Unlocked=true;XaiverOffensiveAoeGuard.Allow=true;
  Plugin.DataManager.Sheet.Rows=new(){{17209,Hyper()},{2866,Weaponskill(2866,"Split Shot",1,58)},
    {2868,Weaponskill(2868,"Slug Shot",2,58)},{2873,Weaponskill(2873,"Clean Shot",26,58)},
    {2872,Weaponskill(2872,"Hot Shot",4,8,58)}};
  skills=Plugin.DataManager.Sheet.Rows.Values.ToDictionary(x=>x.Name,x=>x.RowId);
  ActionManager.Adjusted=17209;ActionManager.NextMorph=ActionManager.NextStatus=ActionManager.HyperStatus=ActionManager.Attempts=ActionManager.Last=ActionManager.LastPreview=0;
  ActionManager.GcdActive=true;ActionManager.HyperActive=ActionManager.Reject=false;ActionManager.Cycle=2.5f;ActionManager.Elapsed=.6f;
  ActionManager.ClockGroup=ActionManager.NextGroup=ActionManager.AdditionalGroup=57;ActionManager.HotGroup=7;
  ActionManager.BeforeStatus=null;
 }
 bool Gate(bool area=false,int used=0,long pending=0)
 {
  var snapshot=manager;return XaiverMachinistLowHeatNative.CanStart(&snapshot,skills,1,2,(int)actor.Level,area,used,1000,pending,_=>hot);
 }
 void Check(string label,bool expected,Action change,bool area=false,int used=0,long pending=0)
 {
  Reset();change();if(Gate(area,used,pending)!=expected)throw new Exception(label);cases++;
 }
 foreach(uint l in new uint[]{29,30,31,32,33,34,35,52,66,70,80,100})Check($"Lv{l}",l>=30&&l<35,()=>actor.Level=l);
 foreach(int heat in new[]{-1,0,49,50,100,101})Check($"heat{heat}",heat is >=50 and <=100,()=>Plugin.JobGauges.Gauge.Heat=heat);
 Check("exact combo split",true,()=>{});
 if(ActionManager.LastPreview!=2866)throw new Exception("split");
 Check("exact combo slug",true,()=>manager.Combo=new(){Action=2866,Timer=10});
 if(ActionManager.LastPreview!=2868)throw new Exception("slug");
 Check("exact combo clean",true,()=>manager.Combo=new(){Action=2868,Timer=10});
 if(ActionManager.LastPreview!=2873)throw new Exception("clean");
 Check("exact Hot Shot",true,()=>hot=true);
 if(ActionManager.LastPreview!=2872)throw new Exception("hot shot");
 Check("unknown combo",false,()=>manager.Combo=new(){Action=7410,Timer=10});
 Check("expiring combo",false,()=>manager.Combo=new(){Action=2868,Timer=1});
 Check("invalid combo",false,()=>manager.Combo=new(){Action=2868,Timer=float.NaN});
 Check("combo unusable",false,()=>ActionManager.NextStatus=1);
 Check("combo disabled",false,()=>Plugin.Disabled.Add(2866));
 Check("wrong combo morph",false,()=>{manager.Combo=new(){Action=2866,Timer=10};ActionManager.NextMorph=7412;});
 Check("unknown combo group",false,()=>{manager.Combo=new(){Action=2866,Timer=10};ActionManager.NextGroup=-1;});
 Check("Hot group unknown and combo disabled",false,()=>{hot=true;ActionManager.HotGroup=-1;Plugin.Disabled.Add(2866);});
 Check("Hot ready and combo disabled",true,()=>{hot=true;Plugin.Disabled.Add(2866);});
 Check("native morph",false,()=>ActionManager.Adjusted=7410);
 Check("zero native",false,()=>ActionManager.Adjusted=0);
 Check("native cooldown",false,()=>ActionManager.HyperActive=true);
 Check("native status",false,()=>ActionManager.HyperStatus=1);
 Check("quest not completed",false,()=>UIState.Unlocked=false);
 Check("quest unknown",false,()=>UIState.Present=false);
 Check("wrong action metadata",false,()=>Plugin.DataManager.Sheet.Rows[17209]=Hyper() with{PrimaryCostValue=0});
 Check("unknown skill",false,()=>skills.Remove("Hypercharge"));
 Check("no toggle",false,()=>Plugin.Disabled.Add(17209));
 Check("armed timeline",false,()=>Plugin.TimelinePlayback.IsArmed=true);
 Check("executor",false,()=>Plugin.TimelineExecutor.Active=true);
 Check("training",false,()=>Plugin.IsTraining=true);
 Check("waiting",false,()=>Plugin.Waiting=true);
 Check("group",false,()=>{},area:true);
 Check("non combat",false,()=>Plugin.Condition.Combat=false);
 Check("target not combat",false,()=>enemy.StatusFlags=StatusFlags.None);
 Check("target wrong",false,()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
 Check("friendly",false,()=>enemy.Hostile=false);
 Check("target dead",false,()=>enemy.CurrentHp=0);
 Check("range",false,()=>enemy.Position=new(25.1f,0,0));
 Check("bad range",false,()=>enemy.Position=new(float.NaN,0,0));
 Check("casting",false,()=>actor.StatusFlags=StatusFlags.IsCasting);
 Check("other job",false,()=>actor.ClassJob=new(23));
 Check("overheated",false,()=>Plugin.JobGauges.Gauge.IsOverheated=true);
 Check("own overheat status",false,()=>actor.StatusList.Add(new(4,2688,3)));
 Check("unexpected free heat",false,()=>actor.StatusList.Add(new(4,3864,3)));
 Check("reassembled",false,()=>actor.StatusList.Add(new(4,851,3)));
 Check("pending receipt",false,()=>{},pending:1001);
 Check("legal weave used up",false,()=>{},used:2);
 Check("short window",false,()=>ActionManager.Elapsed=2.2f);
 Check("invalid real cycle",false,()=>ActionManager.Cycle=10);
 Check("GCD ready",false,()=>ActionManager.GcdActive=false);
 Check("queue",false,()=>manager.ActionQueued=true);
 Check("animation",false,()=>manager.AnimationLock=.1f);
 Check("late heat change",false,()=>ActionManager.BeforeStatus=()=>Plugin.JobGauges.Gauge.Heat=49);
 Check("late morph",false,()=>ActionManager.BeforeStatus=()=>ActionManager.Adjusted=0);
 Check("late target change",false,()=>ActionManager.BeforeStatus=()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
 Check("late cooldown",false,()=>ActionManager.BeforeStatus=()=>ActionManager.HyperActive=true);
 Check("late timeline",false,()=>ActionManager.BeforeStatus=()=>Plugin.TimelinePlayback.IsArmed=true);
 Check("late toggle",false,()=>ActionManager.BeforeStatus=()=>Plugin.Disabled.Add(17209));
 Check("late quest",false,()=>ActionManager.BeforeStatus=()=>UIState.Unlocked=false);
 Check("late combo invalid",false,()=>ActionManager.BeforeStatus=()=>ActionManager.NextStatus=1);
 Reset();if(!Gate())throw new Exception("initial selection");Plugin.JobGauges.Gauge.Heat=49;if(Gate())throw new Exception("final heat race");
 Reset();if(!Gate()||!Gate())throw new Exception("final preflight");
 if(!manager.UseAction(ActionType.Action,17209,self)||Plugin.JobGauges.Gauge.Heat!=0||Gate()||ActionManager.Last!=17209)throw new Exception("exact paid use");
 var backoff=new XaiverActionRejectionBackoff();Reset();ActionManager.Reject=true;
 if(!Gate()||manager.UseAction(ActionType.Action,17209,self))throw new Exception("reject setup");
 backoff.Record(17209,2,1000);
 for(int i=0;i<30;i++)if(!backoff.IsBlocked(17209,2,1000+i)||backoff.IsBlocked(2874,2,1000+i)||backoff.IsBlocked(17209,3,1000+i))throw new Exception("scope");
 if(backoff.IsBlocked(17209,2,1500))throw new Exception("expiry");
 if(XaiverMachinistLivePolicy.CanSpendHeat(34,100,false,false)||!XaiverMachinistLivePolicy.CanSpendHeat(35,50,false,false))throw new Exception("original high-level policy changed");
 Console.WriteLine($"PASS: exact linked low-level MCH native helper {cases} cases, final races, one exact paid request, scoped retry, unchanged existing 35+ policy");
}
