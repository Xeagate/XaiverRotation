using Xaiver.Dalamud;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Dalamud.Game.ClientState.Objects.Enums;
using NativeAction=Lumina.Excel.Sheets.Action;
unsafe
{
 var m=new ActionManager();Actor a=new();Enemy t=new();Dictionary<string,uint> skills=new();bool tool=false,clean=true;int cases=0,used=0;float remain=2;bool shortCycle=false;
 NativeAction Row(uint id,string name,uint level,uint quest=0)=>new(id,name,new(31),new(96),new(quest),new(3),level,false,false,false,true,false,true,0,0,25,0,1,25,0,58,0);
 void Reset()
 {
  m=new(){Combo=new(){Action=2868,Timer=10}};a=new();t=new();remain=2;used=0;shortCycle=false;tool=false;clean=true;
  Plugin.IsTraining=Plugin.Waiting=Plugin.TimelinePlayback.IsArmed=Plugin.TimelineExecutor.Active=false;
  Plugin.Allow=Plugin.Condition.Combat=true;Plugin.Disabled.Clear();Plugin.ObjectTable.LocalPlayer=a;Plugin.TargetManager.Target=t;Plugin.ObjectTable.Observed=t;
  Plugin.JobGauges.Gauge=new(); UIState.Present=UIState.Unlocked=true;XaiverOffensiveAoeGuard.Allow=XaiverNativeHostileRange.Allow=true;
  Plugin.DataManager.Sheet.Rows=new(){{2866,Row(2866,"Split Shot",1)},{7411,Row(7411,"Heated Split Shot",54,67243)},{16498,Row(16498,"Drill",58,67246)},{2873,Row(2873,"Clean Shot",26)},{7413,Row(7413,"Heated Clean Shot",64)}};
  skills=Plugin.DataManager.Sheet.Rows.Values.ToDictionary(x=>x.Name,x=>x.RowId);
  ActionManager.GcdActive=true;ActionManager.Cycle=2.5f;ActionManager.Elapsed=.5f;ActionManager.DrillStatus=1;ActionManager.DrillMorph=16498;ActionManager.NextMorph=ActionManager.NextStatus=0;
 }
 bool Gate(bool area=false){var local=m;return XaiverMachinistCleanReassembleNative.Eligible(&local,skills,2,(int)a.Level,area,remain,123,used,shortCycle,()=>tool,()=>clean);}
 void Check(string label,bool expected,Action change,bool area=false){Reset();change();if(Gate(area)!=expected)throw new Exception(label);cases++;}
 foreach(var l in new uint[]{25,26,30,35,45,54,57,58,64,70,80,94,100})Check($"level {l}",l>=26&&l<58,()=>a.Level=l);
 foreach(var l in new uint[]{58,59,60,63,64,70,80,94,100})Check($"quest locked {l}",true,()=>{a.Level=l;UIState.Unlocked=false;});
 Check("heated clean exact",true,()=>{a.Level=64;UIState.Unlocked=false;m.Combo.Action=7412;ActionManager.NextMorph=7413;});
 Check("heated below unlock",false,()=>{a.Level=63;UIState.Unlocked=false;ActionManager.NextMorph=7413;});
 Check("quest unknown",false,()=>{a.Level=58;UIState.Present=false;});
 Check("wrong pinned quest",false,()=>Plugin.DataManager.Sheet.Rows[16498]=Row(16498,"Drill",58,67233));
 Check("native drill ready contradiction",false,()=>ActionManager.DrillStatus=0);
 Check("unknown morph",false,()=>ActionManager.DrillMorph=16499);
 Check("another tool ready",false,()=>tool=true);
 Check("clean preview rejected",false,()=>clean=false);
 Check("native clean status rejected",false,()=>ActionManager.NextStatus=1);
 Check("wrong clean morph",false,()=>ActionManager.NextMorph=2868);
 Check("clean disabled",false,()=>Plugin.Disabled.Add(2873));
 Check("reassemble disabled",false,()=>Plugin.Disabled.Add(2876));
 Check("group unchanged",false,()=>{},true);
 Check("combo expired",false,()=>m.Combo.Timer=2);
 Check("stale combo",false,()=>m.Combo.Timer=float.NaN);
 Check("wrong predecessor",false,()=>m.Combo.Action=2866);
 Check("battery overflow",false,()=>Plugin.JobGauges.Gauge.Battery=91);
 Check("native range/LOS",false,()=>XaiverNativeHostileRange.Allow=false);
 Check("AoE legality rejected",false,()=>XaiverOffensiveAoeGuard.Allow=false);
 Check("target switched",false,()=>Plugin.TargetManager.Target=new Enemy{GameObjectId=3});
 Check("target address mismatch",false,()=>Plugin.ObjectTable.Observed=new Enemy{Address=3});
 Check("low HP sentinel",false,()=>t.CurrentHp=1);
 Check("dead",false,()=>t.CurrentHp=0);
 Check("untargetable",false,()=>t.IsTargetable=false);
 Check("hostile proof missing",false,()=>t.Hostile=false);
 Check("queue",false,()=>m.ActionQueued=true);
 Check("animation",false,()=>m.AnimationLock=.1f);
 Check("waiting native confirmation",false,()=>Plugin.Waiting=true);
 Check("non combat",false,()=>Plugin.Condition.Combat=false);
 Check("timeline armed",false,()=>Plugin.TimelinePlayback.IsArmed=true);
 Check("training",false,()=>Plugin.IsTraining=true);
 Check("overheat",false,()=>Plugin.JobGauges.Gauge.IsOverheated=true);
 Check("Reassemble already present",false,()=>a.StatusList.Add(new(4,851,3)));
 Check("invalid time",false,()=>remain=float.NaN);
 Check("no weave time",false,()=>remain=0);
 Check("GCD clock inactive",false,()=>ActionManager.GcdActive=false);
 Check("GCD clock expired",false,()=>ActionManager.Elapsed=2.5f);
 Check("GCD clock restarted",false,()=>ActionManager.Elapsed=0);
 Check("cycle cap",false,()=>used=2);
 Check("short cycle cap",false,()=>{used=1;shortCycle=true;});
 Check("remaining would clip",false,()=>{remain=.5f;ActionManager.Elapsed=2;});
 Console.WriteLine($"PASS {cases} exact native Clean Shot fallback checks (source linked, no game send)");
}
