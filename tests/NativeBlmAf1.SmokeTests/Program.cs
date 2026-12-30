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
 foreach(byte l in new byte[]{18,34,35,80,89,90,100})Check($"scope level {l}",l>=90,()=>a.Level=l);
 Check("AF3 unchanged",false,()=>Plugin.JobGauges.Gauge.AstralFireStacks=3);
 Check("AF2 unchanged",false,()=>Plugin.JobGauges.Gauge.AstralFireStacks=2);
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
 Console.WriteLine($"PASS {cases} native AF1 proc/expiry/queue/source cases, no task sender");
}
