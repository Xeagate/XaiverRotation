"""Compile exact RPR ranged fallback block, using existing movement/resource policy."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_MELEE_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("                    if (!action.IsValid && !pendingPerfectio && !pendingOcculta &&")
b=s.index("\n                }\n                else",a)
route=s[a:b].replace("m->","m.")
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
record struct ActionChoice(uint Id=0,string? Name=null,ulong Target=0){public bool IsValid=>Id!=0;}
class Gauge{public int Soul=40;}
class Native(Harness h){public uint GetActionStatus(ActionType t,uint id,ulong target,bool recast)=>h.NativeBlocked?1u:0u;}
static class ActionManager{public static int CastTime=1300;public static int GetAdjustedCastTime(ActionType t,uint id)=>CastTime;}
static class XaiverOffensiveAoeGuard{public static bool Valid=true;public static bool CandidateAllowed(uint id)=>Valid;public static ulong ResolveTarget(uint id,ulong enemy)=>enemy;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint id,ulong target)=>Valid&&target!=0;}
class Harness
{
 public bool ordinaryEarly=true,pendingPerfectio,pendingOcculta,near,gcd=true,rangedEngaged=true,hasSoulFinisher,enshrouded,reaperStationary=true,
     known=true,enabled=true,exact=true,wrongRow,NativeBlocked,moonReady,harpeReady=true;
 public ulong enemy=5;public uint job=39;public float distance=10;
 public Gauge reaper=new();public ActionChoice action;
 public XaiverMeleeQuickOption reaperQuick=XaiverMeleeQuickOption.HarvestMoon|XaiverMeleeQuickOption.Hook|XaiverMeleeQuickOption.Ranged;
 public bool Reserved;
 bool Known(string n)=>known;
 ActionChoice Morph(string a,string b)=>moonReady&&known&&enabled&&exact?new(24388,"Harvest Moon",enemy):default;
 ActionChoice Resolve(Native m,string a,string[] b)=>known&&enabled&&exact?new(wrongRow?24387u:24388u,"Harvest Moon",enemy):default;
 ActionChoice Target(string n)=>harpeReady?new(24386,"Harpe",enemy):default;
 public void Select()
 {
  var m=new Native(this);Reserved=true;
  /*ROUTE*/
  Reserved=false;
 }
}
class Program
{
 static int checks;static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
 static void Main(){
  foreach(float d in new[]{3.001f,10f,25f}){
    var h=new Harness{distance=d};h.Select();
    Need(h.Reserved&&!h.action.IsValid,"exact native Harvest Moon must not be overwritten by early Harpe");
    h.ordinaryEarly=false;h.moonReady=true;h.Reserved=false;h.Select();
    Need(!h.Reserved&&h.action.Id==24388,"true-ready exact Moon unchanged");
  }
  foreach(var change in new Action<Harness>[] {x=>x.known=false,x=>x.enabled=false,x=>x.exact=false,x=>x.wrongRow=true,x=>x.NativeBlocked=true,x=>x.ordinaryEarly=false,x=>x.reaper.Soul=91,x=>x.reaperQuick&=~XaiverMeleeQuickOption.HarvestMoon,x=>x.enemy=0}){
    var h=new Harness();change(h);h.Select();Need(!h.Reserved&&h.action.Id==24386,"unavailable or disallowed Moon must not idle legal Harpe");
  }
  foreach(var change in new Action<Harness>[] {x=>x.pendingPerfectio=true,x=>x.pendingOcculta=true,x=>x.hasSoulFinisher=true,x=>x.enshrouded=true,x=>x.near=true,x=>x.rangedEngaged=false,x=>x.gcd=false,x=>x.distance=25.001f,x=>x.distance=3f}){
    var h=new Harness();change(h);h.Select();Need(!h.Reserved&&!h.action.IsValid,"committed progress/ranged/engagement gates unchanged");
  }
  var n=new Harness();XaiverNativeHostileRange.Valid=false;n.Select();Need(!n.Reserved&&n.action.Id==24386,"native target veto retains fallback");XaiverNativeHostileRange.Valid=true;
  n=new();XaiverOffensiveAoeGuard.Valid=false;n.Select();Need(!n.Reserved&&n.action.Id==24386,"native footprint veto retains fallback");XaiverOffensiveAoeGuard.Valid=true;
  n=new(){moonReady=true};n.Select();Need(!n.Reserved&&n.action.Id==24388,"existing exact ready route retains ownership");
  n=new(){enabled=false,reaperStationary=false};n.Select();Need(!n.Reserved&&!n.action.IsValid,"no hardcast on movement");
  ActionManager.CastTime=0;n=new(){enabled=false,reaperStationary=false};n.Select();Need(!n.Reserved&&n.action.Id==24386,"native instant Harpe while moving preserved");
  Console.WriteLine($"PASS {checks} source-linked RPR ranged Harvest Moon/Harpe scheduler cases.");
 }
}
'''.replace('/*ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix="rpr-moon-") as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","restore",str(d/'Audit.csproj'),"--source",str(d),"-m:1"],check=True)
 subprocess.run(["dotnet","build",str(d/'Audit.csproj'),"--no-restore","-c","Release","-m:1"],check=True)
 subprocess.run(["dotnet",str(d/'bin/Release/net10.0/Audit.dll')],check=True)
