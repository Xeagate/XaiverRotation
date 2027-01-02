using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using NativeAction=Lumina.Excel.Sheets.Action;
using I=Xaiver.Dalamud.XaiverBlackMageAf1.Instant;
unsafe
{
 Actor a=new();Enemy t=new();var m=new ActionManager();int cases=0;
 NativeAction Row(uint id,string name,uint job,uint cat,byte level)=>new(id,name,new(job),new(cat),new(0),new(2),level);
 void Reset()
 {
  a=new();t=new();m=new(){Cycle=2.5f,Elapsed=2.15f};a.StatusList.Add(new(165,4,5));
  Plugin.ObjectTable.LocalPlayer=a;Plugin.ObjectTable.Observed=t;Plugin.TargetManager.Target=t;Plugin.JobGauges.Gauge=new();Plugin.Condition.Combat=true;Plugin.ClientState=new();Plugin.Disabled.Clear();Plugin.IsTraining=Plugin.IsTeachingProbe=Plugin.Transitioning=Plugin.ViewingCutscene=Plugin.Waiting=Plugin.TimelinePlayback.IsArmed=Plugin.TimelineExecutor.Active=false;
  Plugin.DataManager.Sheet.Rows=new(){{141,Row(141,"Fire",7,55,2)},{152,Row(152,"Fire III",7,55,35)},{3577,Row(3577,"Fire IV",25,26,60)}};
  ActionManager.BadMorph=ActionManager.BadRow=ActionManager.Status=0;ActionManager.Cast=new(){{141,0},{152,0},{3577,0}};ActionManager.Hard=new(){{141,2500},{152,3500},{3577,2800}};
  XaiverOrdinaryGcdQueue.Active=false;XaiverOrdinaryGcdQueue.Allow=XaiverOffensiveAoeGuard.Allow=XaiverNativeHostileRange.Allow=UIState.Present=UIState.Unlocked=true;
 }
 void Queue(){m.Active=XaiverOrdinaryGcdQueue.Active=true;}
 void Triple(float time){a.StatusList.Clear();a.StatusList.Add(new(1211,4,time));}
 void Swift(float time){a.StatusList.Clear();a.StatusList.Add(new(167,4,time));}
 bool Gate(I kind=I.Firestarter,uint rep=0,bool area=false,bool downtime=false){var snapshot=m;return XaiverBlackMageAf1.Eligible(&snapshot,a,t,141,area,downtime,kind,rep);}
 void Check(string label,bool expected,Action edit,I kind=I.Firestarter,uint rep=0,bool area=false,bool downtime=false){Reset();edit();if(Gate(kind,rep,area,downtime)!=expected)throw new Exception(label);cases++;}
 foreach(byte l in new byte[]{18,34,35,41,42,43,50,60,70,80,89,90,100})Check($"scope level {l}",l>=42,()=>a.Level=l);
 foreach(byte l in new byte[]{42,50,60,70,80,89}){Check($"synced owned zero-timer Firestarter Lv{l}",true,()=>{a.Level=l;a.StatusList[0]=new(165,4,0);});Check($"synced same-charge substitute remains excluded Lv{l}",false,()=>{a.Level=l;Triple(5);},I.ReplaceExistingCast,3577);}
 Check("AF3 unchanged",false,()=>Plugin.JobGauges.Gauge.AstralFireStacks=3);
 Check("AF2 owned Firestarter upgrades to AF3",true,()=>Plugin.JobGauges.Gauge.AstralFireStacks=2);
 foreach(byte level in new byte[]{42,50,60,80,90,100})
  Check($"AF2 synced free proc Lv{level}",true,()=>{a.Level=level;Plugin.JobGauges.Gauge.AstralFireStacks=2;a.StatusList[0]=new(165,4,0);});
 Check("AF2 durable queue",true,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;Queue();a.StatusList[0]=new(165,4,0);});
 Check("AF2 below trait",false,()=>{a.Level=41;Plugin.JobGauges.Gauge.AstralFireStacks=2;});
 Check("AF2 foreign proc",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;a.StatusList[0]=new(165,9,0);});
 Check("AF2 expired queue",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;Queue();a.StatusList[0]=new(165,4,.2f);});
 Check("AF2 native hardcast rejected",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;ActionManager.Cast[152]=3500;});
 Check("AF2 native veto",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;ActionManager.BadRow=152;});
 Check("AF2 no borrowed Swiftcast",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;Swift(5);},I.ReplaceExistingCast,3577);
 Check("AF2 no borrowed Triplecast",false,()=>{Plugin.JobGauges.Gauge.AstralFireStacks=2;Triple(5);},I.ReplaceExistingCast,3577);
 Check("ice",false,()=>Plugin.JobGauges.Gauge.InAstralFire=false);
 Check("AoE unchanged",false,()=>{},area:true);Check("downtime",false,()=>{},downtime:true);
 Check("Firestarter free native",true,()=>{});Check("Firestarter queue survives",true,()=>Queue());
 Check("Firestarter untimed zero native idle",true,()=>a.StatusList[0]=new(165,4,0));
 Check("Firestarter untimed zero native queue",true,()=>{Queue();a.StatusList[0]=new(165,4,0);});
 Check("Firestarter zero wrong source",false,()=>a.StatusList[0]=new(165,9,0));
 Check("Firestarter zero no native instant",false,()=>{a.StatusList[0]=new(165,4,0);ActionManager.Cast[152]=3000;});
 Check("Firestarter zero native refusal",false,()=>{a.StatusList[0]=new(165,4,0);ActionManager.BadRow=152;});
 Check("Firestarter negative",false,()=>a.StatusList[0]=new(165,4,-1));
 Check("Firestarter zero duplicate",false,()=>{a.StatusList[0]=new(165,4,0);a.StatusList.Add(new(165,4,0));});
 Check("zero Swiftcast remains expired",false,()=>Swift(0),I.ReplaceExistingCast,3577);
 Check("Firestarter expires at queue",false,()=>{Queue();a.StatusList[0]=new(165,4,.2f);});
 Check("Firestarter near expiry idle",false,()=>a.StatusList[0]=new(165,4,.14f));
 Check("Firestarter unknown duration",false,()=>a.StatusList[0]=new(165,4,float.NaN));
 Check("Firestarter other source",false,()=>a.StatusList[0]=new(165,9,5));
 Check("Firestarter duplicate",false,()=>a.StatusList.Add(new(165,4,8)));
 Check("Triplecast preserve still legal existing fire IV",true,()=>{Queue();Triple(2);},I.ReplaceExistingCast,3577);
 Check("Swiftcast preserve same charge",true,()=>Swift(5),I.ReplaceExistingCast,3577);
 Check("Triplecast expiring queue",false,()=>{Queue();Triple(.2f);},I.ReplaceExistingCast,3577);
 Check("Swiftcast expiring queue",false,()=>{Queue();Swift(.2f);},I.ReplaceExistingCast,3577);
 Check("unknown triple duration",false,()=>Triple(float.NaN),I.ReplaceExistingCast,3577);
 Check("zero remaining",false,()=>Triple(0),I.ReplaceExistingCast,3577);
 Check("missing prior cast",false,()=>Triple(2),I.ReplaceExistingCast,0);
 Check("intrinsic instant prior untouched",false,()=>{Triple(2);ActionManager.Hard[3577]=0;},I.ReplaceExistingCast,3577);
 Check("prior cast would hardcast",false,()=>{Triple(2);ActionManager.Cast[3577]=1000;},I.ReplaceExistingCast,3577);
 Check("Paradox protected",false,()=>{Triple(2);Plugin.JobGauges.Gauge.IsParadoxActive=true;},I.ReplaceExistingCast,3577);
 Check("no replacement with Firestarter",false,()=>a.StatusList.Add(new(1211,4,2)),I.ReplaceExistingCast,3577);
 Check("FireIII native hardcast",false,()=>ActionManager.Cast[152]=3000);
 Check("queue native rejected",false,()=>{Queue();XaiverOrdinaryGcdQueue.Allow=false;});
 Check("queue inactive but recast active",false,()=>m.Active=true);
 Check("queue outside window",false,()=>{Queue();m.Elapsed=1;});
 Check("native status refusal",false,()=>ActionManager.BadRow=152);
 Check("native morph mismatch",false,()=>ActionManager.BadMorph=152);
 Check("unknown sheet",false,()=>Plugin.DataManager.Sheet.Rows.Remove(152));
 Check("range or LOS",false,()=>XaiverNativeHostileRange.Allow=false);
 Check("action disabled",false,()=>Plugin.Disabled.Add(152));
 Check("old spell disabled",false,()=>{Triple(2);Plugin.Disabled.Add(3577);},I.ReplaceExistingCast,3577);
 Check("target changed",false,()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=9});
 Check("wrong native object",false,()=>Plugin.ObjectTable.Observed=new Enemy{Address=9});
 Check("target dead",false,()=>t.CurrentHp=0);Check("target not targetable",false,()=>t.IsTargetable=false);
 Check("not combat",false,()=>Plugin.Condition.Combat=false);Check("timeline armed",false,()=>Plugin.TimelinePlayback.IsArmed=true);
 Check("queued action",false,()=>m.ActionQueued=true);Check("animation lock",false,()=>m.AnimationLock=.1f);Check("pending native confirmation",false,()=>Plugin.Waiting=true);
 Check("unknown FireIII quest",false,()=>{Plugin.DataManager.Sheet.Rows[152]=Row(152,"Fire III",7,55,35) with{UnlockLink=new(123)};UIState.Present=false;});
 Check("exact deadline rejects equality",false,()=>{Queue();Triple((m.Cycle-m.Elapsed)+.15f);},I.ReplaceExistingCast,3577);
 Reset();Queue();Triple(2);if(!Gate(I.ReplaceExistingCast,3577))throw new Exception("initial race setup");ActionManager.Cast[152]=3000;if(Gate(I.ReplaceExistingCast,3577))throw new Exception("final recheck native cast changed");cases++;
 Reset();Queue();if(!Gate())throw new Exception("initial Firestarter race");a.StatusList[0]=new(165,4,.1f);if(Gate())throw new Exception("final recheck expiry");cases++;
 // Native hardcast must not bypass a single source/range/quest/queue/MP gate.
 bool HardGate(bool stationary=true){var snap=m;return XaiverBlackMageAf1.Eligible(&snap,a,t,141,false,false,I.HardcastUpgrade,3577,stationary);}
 void HardReady(){Reset();a.StatusList.Clear();ActionManager.Cast[152]=ActionManager.Hard[152]=3500;ActionManager.Cast[3577]=ActionManager.Hard[3577]=2000;}
 foreach(var (label,edit) in new (string,Action)[]{
  ("disabled Fire III",()=>Plugin.Disabled.Add(152)),("disabled Fire IV",()=>Plugin.Disabled.Add(3577)),
  ("native target range",()=>XaiverNativeHostileRange.Allow=false),("native target changed",()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=99}),
  ("native morph changed",()=>ActionManager.BadMorph=152),("Fire reference morph changed",()=>ActionManager.BadMorph=141),
  ("prior native readiness rejected",()=>ActionManager.BadRow=3577),("new native proc cast",()=>ActionManager.Cast[152]=0),
  ("native casting in progress",()=>a.IsCasting=true),("animation lock",()=>m.AnimationLock=.1f),
  ("server confirmation pending",()=>Plugin.Waiting=true),("timeline armed",()=>Plugin.TimelinePlayback.IsArmed=true),
  ("MP insufficient",()=>a.CurrentMp=1000),("unknown status source",()=>a.StatusList.Add(new(165,9,0))),
  ("own Swiftcast",()=>a.StatusList.Add(new(167,4,15))),("native Enochian absent",()=>Plugin.JobGauges.Gauge.IsEnochianActive=false),
  ("queue deadline not in window",()=>{Queue();m.Elapsed=1;})
 }){
  HardReady();if(!HardGate())throw new Exception("hardcast positive setup");edit();
  if(HardGate())throw new Exception(label);cases++;
 }
 HardReady();if(HardGate(stationary:false))throw new Exception("moving hardcast");cases++;
 // Direct source-linked lifetime and identity checks.
 var tracker=new XaiverBlackMageFirestarterPending();var scope=new XaiverBlackMageFirestarterPending.Scope(1,1,2,2,1,1,90);
 foreach(var altered in new[]{scope with{Actor=9},scope with{ActorAddress=9},scope with{Target=9},scope with{TargetAddress=9},scope with{Territory=9},scope with{Duty=9},scope with{Level=89}}){
  tracker.Reset();tracker.Accepted(scope,1000,25797,true);
  if(tracker.Observe(altered,1100,true,false,false))throw new Exception("cross-scope pending");cases++;
 }
 tracker.Reset();tracker.Accepted(scope,1000,25797,true);
 if(tracker.Observe(scope,1100,true,true,false)||!tracker.Observe(scope,1200,true,false,false)||tracker.Observe(scope,1300,true,false,true)||tracker.Observe(scope,1400,true,false,false))throw new Exception("pending consume/landing");cases++;
 tracker.Reset();tracker.Accepted(scope,1000,25797,true);
 if(tracker.Observe(scope,999,true,false,false)||tracker.Observe(scope,1100,true,false,false))throw new Exception("clock reversal");cases++;
 tracker.Reset();tracker.Accepted(scope,1000,25797,true);
 if(tracker.Observe(scope,1100,false,false,false)||tracker.Observe(scope,1200,true,false,false))throw new Exception("AF scope invalidation");cases++;
 tracker.Reset();tracker.Accepted(scope,1000,25797,true);tracker.Accepted(scope,2050,25797,true);
 if(tracker.Observe(scope,2200,true,false,false))throw new Exception("duplicate acceptance extended deadline");cases++;
 tracker.Reset();tracker.Accepted(scope,1000,141,true);
 if(tracker.Observe(scope,1100,true,false,false))throw new Exception("non-Paradox latch");cases++;
 Console.WriteLine($"PASS {cases} native AF1 proc/expiry/queue/source cases, no task sender");
}
