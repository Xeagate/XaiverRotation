"""Exercise the actual production tank charge acquisition and count, not a copied planner."""
from pathlib import Path
import subprocess
import tempfile
root=Path(__file__).resolve().parents[2]
source=(root/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
start=source.index('    private static unsafe bool HasVerifiedTankCharge(') if 'private static unsafe bool HasVerifiedTankCharge(' in source else source.index('    private unsafe ResolvedAction GetReady(')
methods=source[start:source.index('    private static unsafe bool TeamMedicineReady(',start)]
final_marker='        if (action.Id is 52 or 25757 or 16146 &&'
final=source[source.index(final_marker):source.index('        if (action.Id == XaiverDrkUnmendFallback.Row',source.index(final_marker))] if final_marker in source else ''
harness=r'''
#nullable enable
using System;
using System.Collections.Generic;
record struct ResolvedAction(uint Id,ulong Target=0,string Name="") {public bool IsValid=>Id!=0;}
record Actor(uint Job,uint Level){public JobRef ClassJob=>new(Job);}
record struct JobRef(uint RowId);
enum ActionType{Action}
unsafe struct ActionManager{
 public int Charges; public uint NativeStatus,OtherStatus;
 public bool Recast;
 public static int Maximum=2;
 public uint GetCurrentCharges(uint row)=>(uint)Charges;
 public static uint GetMaxCharges(uint row,uint level)=>(uint)Maximum;
 public uint GetActionStatus(ActionType type,uint row,ulong target,bool checkRecast=true)=>checkRecast?NativeStatus:OtherStatus;
 public bool IsRecastTimerActive(ActionType type,uint row)=>Recast;
}
static class Plugin{
 public static bool IsTeachingProbe; public static float GcdQueueAheadSeconds=.35f;
 public static Objects ObjectTable=new();
}
class Objects{public Actor? LocalPlayer;}
static class XaiverOffensiveAoeGuard{public static ulong ResolveTarget(uint row,ulong on)=>on;}
static class XaiverNativeHostileRange{public static bool InRange=true;public static bool Allows(uint row,ulong on)=>InRange;public static bool IsAbility(uint row)=>row!=16146;}
class Rejected{public bool Blocked;public bool IsBlocked(uint row,ulong on,long now)=>Blocked;}
enum XaiverDecisionReason{NativeRejectionBackoff}
static class XaiverLiveDiagnostics{public static void Candidate(XaiverDecisionReason why,uint row){}public static uint Readiness(uint n,uint row)=>n;}
static unsafe class XaiverTeachingForecast{public static bool ReadyResult;public static bool Ready(ActionManager* m,uint row,ulong target)=>ReadyResult;}
static unsafe class XaiverDrkNativeGcdQueue{public static bool Ready(ActionManager* m,Actor? actor,uint reference,uint row,ulong on,long now,float ahead)=>false;}
unsafe class Harness{
 private Rejected rejectedActions=new();
 private uint row;
 private bool disabled;
 private ResolvedAction Resolve(ActionManager* m,string name,string[] upgrades)=>disabled?default:new(row,0,name);
 /*METHODS*/
 public bool Final(uint id,uint job,uint level,int count,int max){
 Plugin.IsTeachingProbe=false;Plugin.ObjectTable.LocalPlayer=new Actor(job,level);ActionManager.Maximum=max;ActionManager manager=new(){Charges=count};ActionManager* m=&manager;var action=new ResolvedAction(id,2,"Exact");
 /*FINAL*/
 return true;
 }
 public (bool,int) Test(uint id,uint job,uint level,int count,int max,uint native=0,uint other=0,bool range=true,bool teaching=false,bool disabledSkill=false,bool rejected=false,bool charged=true,bool recast=false){
  row=id;disabled=disabledSkill;rejectedActions.Blocked=rejected;XaiverNativeHostileRange.InRange=range;XaiverTeachingForecast.ReadyResult=teaching;
  Plugin.IsTeachingProbe=false;Plugin.ObjectTable.LocalPlayer=new Actor(job,level);ActionManager.Maximum=max;
  ActionManager manager=new(){Charges=count,NativeStatus=native,OtherStatus=other,Recast=recast};
  var resolved=GetReady(&manager,2,"Exact",charged,[]);
  return (resolved.IsValid,ReadyChargeCount(&manager,resolved));
 }
}
static class Run{
 static int total,failed;
 static void Check(bool pass,string label){total++;if(!pass){failed++;Console.WriteLine("FAIL "+label);}}
 public static void Main(){
 var h=new Harness();
 foreach(var (id,job,level) in new (uint,uint,uint)[]{(52,21,50),(25757,32,90),(16146,37,60)}){
  void A(bool expected,int wantedCount,string name,int count=1,int max=2,uint native=0,uint other=0,bool range=true,bool teaching=false,bool disabled=false,bool rejected=false,uint? observedJob=null,uint? observedLevel=null){
   var r=h.Test(id,observedJob??job,observedLevel??level,count,max,native,other,range,teaching,disabled,rejected);
   Check(r.Item1==expected && r.Item2==wantedCount,$"{id} {name} wanted ({expected},{wantedCount}) actual {r}");
  }
  A(true,1,"one of two");A(true,2,"two of two",count:2);A(true,1,"native one-charge level sync",max:1);
  A(false,0,"zero charge even native-ready",count:0);A(false,0,"zero charge teaching forecast",count:0,teaching:true);
  A(false,0,"unknown maximum",max:0);A(false,0,"observed above maximum",count:3);A(false,0,"unexpected maximum",max:3);
  A(false,0,"wrong native job",observedJob:19);A(false,0,"unlearned level",observedLevel:level-1);
  A(true,1,"legal partial charge ignores only full recast",native:1,other:0);
  A(false,0,"bad native status even charge",native:1,other:42);
  A(false,0,"range denied",range:false);A(false,0,"disabled",disabled:true);
  if(id!=16146)A(false,0,"native rejection backoff",rejected:true);
  Check(h.Final(id,job,level,1,2),$"{id} final live charge");
  Check(!h.Final(id,job,level,0,2),$"{id} final race consumed charge");
  Check(!h.Final(id,job,level,1,0),$"{id} final unknown maximum");
  Check(!h.Final(id,job,level,3,2),$"{id} final invalid count");
  Check(!h.Final(id,19,level,1,2),$"{id} final job switched");
 }
 Check(h.Final(3617,32,70,0,0),"ordinary noncharged sender unaffected");
 // Noncharged ordinary native rows are unchanged and do not require charge proof.
 Check(h.Test(3617,32,70,0,0,charged:false).Item1,"ordinary noncharged native ready");
 Check(!h.Test(3617,32,70,0,0,charged:false,recast:true).Item1,"ordinary noncharged recast");
 Console.WriteLine($"Tank native charge proof {total-failed}/{total}");
 if(failed!=0)Environment.Exit(1);
 }
}
'''
harness=harness.replace('/*METHODS*/',methods).replace('/*FINAL*/',final.replace('HasVerifiedTankCharge(manager,','HasVerifiedTankCharge(m,'))
with tempfile.TemporaryDirectory(prefix='tank-charge-proof-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(harness)
 (p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Test.csproj'),'--disable-build-servers'],check=True)
