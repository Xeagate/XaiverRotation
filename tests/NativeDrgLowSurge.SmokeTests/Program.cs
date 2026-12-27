using System.Numerics;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using NativeAction=Lumina.Excel.Sheets.Action;
unsafe
{
 const ulong self=0xE0000000;
 var manager=new ActionManager();Actor actor=new();Enemy enemy=new();Dictionary<string,uint> rows=new();
 int cases=0;
 NativeAction ActionRow(uint id,string name,uint level,bool self,int group,int extra,uint combo,int recast,int max)=>new(id,name,new(4),new(47),new(0),new((uint)(self?4:3)),level,false,false,true,false,self,!self,self?0:-1,0,1,0,group,extra,new(combo),recast,max,0);
 void Reset()
 {
  manager=new(){Combo=new(){Action=75,Timer=12}};actor=new();enemy=new();
  Plugin.IsTraining=Plugin.Waiting=Plugin.TimelinePlayback.IsArmed=Plugin.TimelineExecutor.Active=false;
  Plugin.Allow=Plugin.Condition.Combat=true;Plugin.Disabled.Clear();Plugin.ObjectTable.LocalPlayer=actor;Plugin.TargetManager.Target=enemy;XaiverNativeHostileRange.Allow=true;
  Plugin.DataManager.Sheet.Rows=new(){{83,ActionRow(83,"Life Surge",6,true,15,71,0,400,1)},
   {78,ActionRow(78,"Vorpal Thrust",4,false,58,0,75,25,0)},{75,ActionRow(75,"True Thrust",1,false,58,0,0,25,0)}};
  rows=Plugin.DataManager.Sheet.Rows.Values.ToDictionary(x=>x.Name,x=>x.RowId);
  ActionManager.LifeMorph=83;ActionManager.VorpalMorph=78;ActionManager.StarterMorph=75;
  ActionManager.LifeStatus=ActionManager.VorpalStatus=ActionManager.Attempts=ActionManager.Last=0;
  ActionManager.Max=ActionManager.Charges=1;ActionManager.GcdActive=true;ActionManager.LifeCooling=ActionManager.Reject=false;
  ActionManager.Cycle=2.5f;ActionManager.Elapsed=.6f;ActionManager.ClockGroup=ActionManager.VorpalGroup=57;ActionManager.LifeGroup=14;
  ActionManager.BeforeLifeStatus=null;
 }
 bool Gate(uint selected=78,uint reference=75,bool area=false,int used=0)
 {
  var snapshot=manager;return XaiverDragoonLowLifeSurgeNative.CanUse(&snapshot,rows,1,2,(int)actor.Level,selected,reference,area,used,1000);
 }
 void Check(string name,bool expected,Action change,uint selected=78,uint reference=75,bool area=false,int used=0)
 {
  Reset();change();if(Gate(selected,reference,area,used)!=expected)throw new Exception(name);cases++;
 }
 foreach(uint l in new uint[]{5,6,10,17,18,25,26,50,70,80,100})Check($"Lv{l}",l is >=6 and <26,()=>actor.Level=l);
 Check("selected Disembowel old route",false,()=>actor.Level=18,selected:87);
 Check("selected wrong GCD",false,()=>{},selected:75);
 Check("reference unknown",false,()=>{},reference:0);
 Check("group mode",false,()=>{},area:true);
 Check("missing actual predecessor",false,()=>manager.Combo=new(){Action=0,Timer=12});
 Check("wrong predecessor",false,()=>manager.Combo=new(){Action=78,Timer=12});
 Check("expired combo",false,()=>manager.Combo=new(){Action=75,Timer=0});
 Check("combo expires before GCD",false,()=>manager.Combo=new(){Action=75,Timer=1});
 Check("invalid combo time",false,()=>manager.Combo=new(){Action=75,Timer=float.NaN});
 Check("charge unavailable",false,()=>ActionManager.Charges=0);
 Check("wrong charge cap",false,()=>ActionManager.Max=2);
 Check("unknown charge cap",false,()=>ActionManager.Max=0);
 Check("unexpected charge",false,()=>ActionManager.Charges=2);
 Check("native cooldown",false,()=>ActionManager.LifeCooling=true);
 Check("native Life status",false,()=>ActionManager.LifeStatus=1);
 Check("native Vorpal status",false,()=>ActionManager.VorpalStatus=1);
 Check("wrong Life morph",false,()=>ActionManager.LifeMorph=78);
 Check("zero Life morph",false,()=>ActionManager.LifeMorph=0);
 Check("wrong Vorpal morph",false,()=>ActionManager.VorpalMorph=75);
 Check("zero Vorpal morph",false,()=>ActionManager.VorpalMorph=0);
 Check("starter morph",false,()=>ActionManager.StarterMorph=16479);
 Check("unknown cooldown group",false,()=>ActionManager.ClockGroup=-1);
 Check("wrong Vorpal group",false,()=>ActionManager.VorpalGroup=0);
 Check("unknown Life group",false,()=>ActionManager.LifeGroup=-1);
 Check("Life group is GCD",false,()=>ActionManager.LifeGroup=57);
 Check("Life skill disabled",false,()=>Plugin.Disabled.Add(83));
 Check("Vorpal skill disabled",false,()=>Plugin.Disabled.Add(78));
 Check("missing exact local row",false,()=>Plugin.DataManager.Sheet.Rows.Remove(78));
 Check("wrong native combo metadata",false,()=>Plugin.DataManager.Sheet.Rows[78]=ActionRow(78,"Vorpal Thrust",4,false,58,0,0,25,0));
 Check("wrong synced level identity",false,()=>Plugin.DataManager.Sheet.Rows[83]=ActionRow(83,"Life Surge",7,true,15,71,0,400,1));
 Check("unknown own buff",false,()=>actor.StatusList.Add(new(4,116,float.NaN)));
 Check("own Life Surge active",false,()=>actor.StatusList.Add(new(4,116,4)));
 Check("expired own buff",true,()=>actor.StatusList.Add(new(4,116,0)));
 Check("other player buff not ours",true,()=>actor.StatusList.Add(new(99,116,4)));
 Check("timeline armed",false,()=>Plugin.TimelinePlayback.IsArmed=true);
 Check("executor active",false,()=>Plugin.TimelineExecutor.Active=true);
 Check("waiting confirmation",false,()=>Plugin.Waiting=true);
 Check("training",false,()=>Plugin.IsTraining=true);
 Check("not in combat",false,()=>Plugin.Condition.Combat=false);
 Check("target not engaged",false,()=>enemy.StatusFlags=StatusFlags.None);
 Check("target changed",false,()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
 Check("hostile removed",false,()=>enemy.Hostile=false);
 Check("target dead",false,()=>enemy.CurrentHp=0);
 Check("out of range",false,()=>enemy.Position=new(3.01f,0,0));
 Check("nonfinite range",false,()=>enemy.Position=new(float.NaN,0,0));
 Check("native range refusal",false,()=>XaiverNativeHostileRange.Allow=false);
 Check("actor casting",false,()=>actor.StatusFlags=StatusFlags.IsCasting);
 Check("other job",false,()=>actor.ClassJob=new(20));
 Check("animation lock",false,()=>manager.AnimationLock=.1f);
 Check("queue",false,()=>manager.ActionQueued=true);
 Check("no weave",false,()=>{},used:2);
 Check("clip",false,()=>ActionManager.Elapsed=2.2f);
 Check("GCD ready",false,()=>ActionManager.GcdActive=false);
 Check("5 sec buffer invalid",false,()=>ActionManager.Cycle=5);
 Check("late charge",false,()=>ActionManager.BeforeLifeStatus=()=>ActionManager.Charges=0);
 Check("late target change",false,()=>ActionManager.BeforeLifeStatus=()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
 Check("late position change",false,()=>ActionManager.BeforeLifeStatus=()=>enemy.Position=new(8,0,0));
 Check("late morph",false,()=>ActionManager.BeforeLifeStatus=()=>ActionManager.LifeMorph=0);
 Check("late Vorpal morph",false,()=>ActionManager.BeforeLifeStatus=()=>ActionManager.VorpalMorph=0);
 Check("late toggle",false,()=>ActionManager.BeforeLifeStatus=()=>Plugin.Disabled.Add(83));
 Check("late timeline",false,()=>ActionManager.BeforeLifeStatus=()=>Plugin.TimelinePlayback.IsArmed=true);
 Reset();if(!Gate())throw new Exception("initial exact pending");manager.Combo.Action=78;if(Gate())throw new Exception("selection-final receipt race");
 Reset();if(!Gate()||!Gate()||!manager.UseAction(ActionType.Action,83,self)||Gate()||ActionManager.Attempts!=1||ActionManager.Last!=83)throw new Exception("one charge");
 var backoff=new XaiverActionRejectionBackoff();Reset();ActionManager.Reject=true;
 if(!Gate()||manager.UseAction(ActionType.Action,83,self))throw new Exception("rejection");
 backoff.Record(83,2,1000);for(int i=0;i<30;i++)if(!backoff.IsBlocked(83,2,1000+i)||backoff.IsBlocked(78,2,1000+i)||backoff.IsBlocked(83,3,1000+i))throw new Exception("scope");
 if(backoff.IsBlocked(83,2,1500))throw new Exception("expiry");
 if(!XaiverDragoonPolicy.MayUseLifeSurge("Disembowel",18,false)||!XaiverDragoonPolicy.MayUseLifeSurge("Full Thrust",26,false)||XaiverDragoonPolicy.MayUseLifeSurge("Vorpal Thrust",25,false))throw new Exception("original policy changed");
 Console.WriteLine($"PASS: exact linked native Dragoon low-level Life Surge {cases} cases, one charge/race/scoped refusal and unchanged old routes.");
}
