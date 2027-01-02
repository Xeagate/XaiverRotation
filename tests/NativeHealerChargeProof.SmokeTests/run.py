"""Compile actual native healer Resolve and final charge gate; simulate accepted charge depletion."""
from pathlib import Path
import tempfile,subprocess
root=Path(__file__).resolve().parents[2]
src=(root/'src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
start=src.index('    private static int ExpectedHealerChargeMaximum(') if 'private static int ExpectedHealerChargeMaximum(' in src else src.index('    private unsafe Spell Resolve(')
methods=src[start:src.index('    private readonly record struct Spell(',start)]
marker='        if (ExpectedHealerChargeMaximum(job, action.Row, actor.Level) > 1 &&'
final=src[src.index(marker):src.index('        if (action.Row == XaiverDispelPolicy.Esuna',src.index(marker))] if marker in src else ''
harness=r'''
#nullable enable
using XaiverRotation.Engine;
record Actor(uint Job,int Level){public JobRef ClassJob=>new(Job);}
record struct JobRef(uint RowId);
enum ActionType { Action }
unsafe struct ActionManager {
 public static int Maximum;
 public int Charges; public uint Adjusted,Status,OtherStatus;
 public int Attempts,Accepted;
 public uint GetAdjustedActionId(uint row)=>Adjusted==0?row:Adjusted;
 public uint GetCurrentCharges(uint row)=>(uint)Charges;
 public static uint GetMaxCharges(uint row,uint level)=>(uint)Maximum;
 public uint GetActionStatus(ActionType type,uint row,ulong target,bool recast=true)=>recast?Status:OtherStatus;
 public static int GetAdjustedCastTime(ActionType type,uint row)=>0;
 public bool UseAction(ActionType type,uint row,ulong target){Attempts++;if(Charges<=0)return false;Charges--;Accepted++;return true;}
}
static class Plugin {
 public static bool Allowed=true;
 public static Objects ObjectTable=new();
 public static bool AllowsSkill(uint parent,uint row)=>Allowed;
}
class Objects {public Actor? LocalPlayer;}
static class XaiverOffensiveAoeGuard{public static ulong ResolveTarget(uint row,ulong preferred)=>preferred;}
static class XaiverNativeHostileRange{public static bool Range=true;public static bool OrdinaryGcdAllows(uint row,ulong target)=>Range;}
static class XaiverLiveDiagnostics{public static uint Readiness(uint status,uint row)=>status;}
static unsafe class XaiverTeachingForecast{public static bool ReadyResult;public static bool Ready(ActionManager* m,uint row,ulong target)=>ReadyResult;}
unsafe class Harness{
 uint job;Dictionary<string,uint> rows=new();record struct Spell(uint Row,ulong Target,string Name){public bool Valid=>Row!=0;}
 /*METHODS*/
 public bool Final(uint row,uint actorJob,int level,int charge,int max){
  job=actorJob;var actor=new Actor(actorJob,level);ActionManager.Maximum=max;ActionManager manager1=new(){Charges=charge};var manager=&manager1;
  var action=new Spell(row,2,"test");
  /*FINAL*/
  return true;
 }
 public bool Test(uint row,uint actorJob,int level,int charge,int max,uint native=0,uint other=0,bool charged=true,bool forecast=false,bool allow=true,bool range=true,uint adjusted=0,uint? localJob=null,bool local=true){
  job=actorJob;rows.Clear();rows["Exact"]=row;rows["Rank"]=adjusted;Plugin.ObjectTable.LocalPlayer=local?new Actor(localJob??job,level):null;
  ActionManager.Maximum=max;Plugin.Allowed=allow;XaiverNativeHostileRange.Range=range;XaiverTeachingForecast.ReadyResult=forecast;
  ActionManager manager=new(){Charges=charge,Status=native,OtherStatus=other,Adjusted=adjusted};
  return Resolve(&manager,2,"Exact",adjusted==0?[]:["Rank"],true,charged).Valid;
 }
 public (int accepted,int attempts,int fillers) Sequence(uint row,uint actorJob,int level,int max){
  job=actorJob;rows.Clear();rows["Exact"]=row;Plugin.ObjectTable.LocalPlayer=new Actor(job,level);
  ActionManager.Maximum=max;Plugin.Allowed=true;XaiverNativeHostileRange.Range=true;XaiverTeachingForecast.ReadyResult=false;
  ActionManager manager=new(){Charges=max,Status=0};int fillers=0;
  // Same status=0 snapshot intentionally persists across each native acceptance,
  // but the observed charge counter advances. Original Resolve can try an empty
  // row repeatedly; corrected Resolve must give the slot back to ordinary legal actions.
  for(int i=0;i<max+2;i++){
   var action=Resolve(&manager,2,"Exact",[],true,true);
   if(action.Valid)manager.UseAction(ActionType.Action,action.Row,action.Target);else fillers++;
  }
  return (manager.Accepted,manager.Attempts,fillers);
 }
}
static class Run{
 static int count,failed;
 static void Main(){
 var h=new Harness();
 void C(bool pass,string label){count++;if(!pass){failed++;Console.WriteLine("FAIL "+label);}}
 foreach(var (row,job,level,max) in new (uint,uint,int,int)[]{(3570,24,98,2),(3614,33,78,2),(3614,33,98,3),(16556,33,88,2),(3606,33,6,2),(24289,40,26,2),(24307,40,72,2),(24313,40,82,2)}){
  bool A(int n,int m,uint status=0,uint other=0,bool forecast=false,bool allowed=true,bool range=true)=>h.Test(row,job,level,n,m,status,other,true,forecast,allowed,range);
  C(A(1,max),$"{row}/{level}: native positive remaining");
  C(A(max,max),$"{row}/{level}: native full charges");
  C(!A(0,max),$"{row}/{level}: zero charge despite native status0");
  C(!A(0,max,forecast:true),$"{row}/{level}: forecast must not bypass zero charge");
  C(!A(max+1,max),$"{row}/{level}: contradictory above max");
  C(!A(1,0),$"{row}/{level}: unknown maximum is not proof");
  C(!A(1,max==3?2:3),$"{row}/{level}: wrongly synced max");
  C(A(1,max,1,0),$"{row}/{level}: partial charge relaxes only recast");
  C(!A(1,max,1,42),$"{row}/{level}: other native veto");
  C(!A(1,max,allowed:false),$"{row}/{level}: explicit skill disabled");
  C(!A(1,max,range:false),$"{row}/{level}: hostile range veto");
  C(!h.Test(row,job,level,1,max,localJob:28),$"{row}/{level}: wrong local job");
  C(!h.Test(row,job,level,1,max,local:false),$"{row}/{level}: local actor absent");
  C(h.Final(row,job,level,1,max),$"{row}/{level}: final positive proof");
  C(!h.Final(row,job,level,0,max),$"{row}/{level}: final consumed charge race");
  C(!h.Final(row,job,level,1,0),$"{row}/{level}: final unknown maximum");
  var seq=h.Sequence(row,job,level,max);
  C(seq==(max,max,2),$"{row}/{level}: {max} native accepts then two ordinary slots; actual {seq}");
 }
 // Lower synced ranks of these healing abilities are native single-recast,
 // not an accumulated charge. Preserve status0 even if current-charge API has
 // no charge concept for that action; native recast refusal still applies.
 foreach(var (row,job,level) in new (uint,uint,int)[]{(3570,24,60),(3614,33,15),(16556,33,74)}){
  C(h.Test(row,job,level,0,0,charged:false),$"{row}: valid lower single-recast sync");
  C(!h.Test(row,job,level,0,0,native:1,charged:false),$"{row}: lower sync recast veto");
  C(h.Final(row,job,level,0,0),$"{row}: lower sync final native status authoritative");
 }
 C(h.Test(24289,40,82,1,2,adjusted:24313),"Phlegma exact adjusted rank supported");
 C(!h.Test(24289,40,82,0,2,adjusted:24313),"Phlegma exact adjusted rank zero denied");
 C(h.Test(119,24,90,0,0,charged:false),"ordinary healer spell unaffected");
 Console.WriteLine($"Native healer charge proof {count-failed}/{count}");if(failed!=0)Environment.Exit(1);
 }}
'''
harness=harness.replace('/*METHODS*/',methods).replace('/*FINAL*/',final.replace('return;','return false;'))
with tempfile.TemporaryDirectory(prefix='healer-charge-proof-') as d:
 p=Path(d);(p/'Program.cs').write_text(harness);(p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>'+f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'+'</ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Test.csproj'),'--disable-build-servers'],check=True)
