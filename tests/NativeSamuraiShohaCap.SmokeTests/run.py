"""Actual SAM live oGCD selector with observed gauge, native eligibility and next-GCD mocks."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_MELEE_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("                    var previewPosition = Plugin.WantsPositionalForecast(job);",s.index("            case 34:"))
b=s.index("                }\n                break;",a)
route=s[a:b].replace("m->","m.")
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
enum XaiverDecisionReason{BurstHeldByJob}
record struct ActionChoice(uint Id=0,string? Name=null,ulong Target=0){public bool IsValid=>Id!=0;}
class Gauge{public int Kenki=20,MeditationStacks=3;}
class Native(Harness h){public uint GetActionStatus(ActionType t,uint id,ulong target,bool recast)=>h.NativeNextBlocked?1u:0u;}
static class Plugin{public static bool WantsPositionalForecast(uint job)=>false; public static bool UseTrueNorthForPositionals=false,IsTeachingProbe=true;}
static class XaiverLiveDiagnostics{public static void Candidate(XaiverDecisionReason r,uint id,string? detail=null){}}
static class XaiverOffensiveAoeGuard{public static bool Valid=true;public static bool CandidateAllowed(uint id)=>Valid;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint id,ulong target)=>Valid&&target!=0;}
class Conservation{public bool HoldIkishoten;}
class Harness
{
 public uint job=34;public Gauge sam=new();
 public XaiverSamuraiQuickOption samQuick;
 public bool zanshinAfterOpenerGcds=true,samuraiHoldBurst,area,canUseMeikyo,prepareHiganbanaSen,openingTendo,
  samuraiOpeningMeikyoObserved,pendingRepeat,NativeNextBlocked,BlockedPreview,known=true,shohaReady=true,ikiReady=false,zanshinReady=false;
 public int samuraiOpeningTendoPairs;public string lastWeaponskill="";
 public float baseCycle=2.5f,zanshinSecondsNative=0;
 public float? ikiCd=3;
 public Conservation conserve=new();
 public ActionChoice next=new(7487,"Midare Setsugekka",5),action;
 public ActionChoice SelectSamuraiGcd(bool preview,out bool blocked){blocked=BlockedPreview;return next;}
 public float Remaining(uint status)=>status==3855?zanshinSecondsNative:0;
 public bool Known(string n)=>known;
 public bool Enabled(string n)=>true;
 public ActionChoice Target(string n)=>n switch{"Shoha"=>shohaReady?new(16487,n,5):default,"Zanshin"=>zanshinReady?new(36964,n,5):default,_=>default};
 public ActionChoice Around(string n)=>n=="Ikishoten"&&ikiReady?new(16482,n,1):n=="Meikyo Shisui"&&canUseMeikyo?new(7499,n,1):default;
 public float? CooldownLeft(string n)=>ikiCd;
 public ActionChoice WithCurrentFootprint(ActionChoice c)=>c;
 public ActionChoice First(params ActionChoice[] a)=>a.FirstOrDefault(x=>x.IsValid);
 public ActionChoice TrueNorthFor(ActionChoice c)=>default;
 public void PreviewPosition(ActionChoice c,bool blocked){}
 public void Select(){var m=new Native(this);/*ROUTE*/}
}
class Program{
 static int checks;static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
 static void Main(){
  foreach(var (id,name) in new (uint,string)[]{(7487,"Midare Setsugekka"),(7488,"Tenka Goken"),(7489,"Higanbana"),(25781,"Ogi Namikiri"),(36965,"Tendo Goken"),(36966,"Tendo Setsugekka")}){
    var h=new Harness{next=new(id,name,5)};h.Select();
    Need(h.action.Id==16487,"full observed Meditation plus exact imminent producer cannot hold Shoha for Ikishoten");
    h.ikiReady=true;h.Select();Need(h.action.Id==16487,"clear cap before optional ready Ikishoten");
    h=new(){next=new(id,name,5),samQuick=XaiverSamuraiQuickOption.DelayShoha,ikiCd=5.9f};h.Select();Need(h.action.Id==16487,"explicit extended hold does not sacrifice actual next Meditation");
    foreach(var change in new Action<Harness>[] {x=>x.sam.MeditationStacks=2,x=>x.shohaReady=false,x=>x.NativeNextBlocked=true,x=>x.BlockedPreview=true,x=>x.known=false,x=>x.next=new(id,"Unverified name",5),x=>x.next=new(0,name,5),x=>x.next=new(id,name,0)}){
      h=new(){next=new(id,name,5)};change(h);h.Select();Need(!h.action.IsValid,"no cap override for unobserved gauge or unavailable exact native producer");
    }
    h=new(){next=new(id,name,5)};XaiverOffensiveAoeGuard.Valid=false;h.Select();Need(!h.action.IsValid,"no override on footprint veto");XaiverOffensiveAoeGuard.Valid=true;
    XaiverNativeHostileRange.Valid=false;h.Select();Need(!h.action.IsValid,"no override on native range/LOS veto");XaiverNativeHostileRange.Valid=true;
    h=new(){next=new(id,name,5),zanshinReady=true,zanshinSecondsNative=1};h.sam.Kenki=50;h.Select();Need(h.action.Name=="Zanshin","expiring Zanshin priority maintained");
    h=new(){next=new(id,name,5),canUseMeikyo=true,openingTendo=true};h.Select();Need(h.action.Name=="Meikyo Shisui","fixed opener Meikyo priority maintained");
  }
  foreach(var (id,name) in new (uint,string)[]{(16485,"Kaeshi: Goken"),(16486,"Kaeshi: Setsugekka"),(25782,"Kaeshi: Namikiri"),(36967,"Tendo Kaeshi Goken"),(36968,"Tendo Kaeshi Setsugekka"),(7477,"Hakaze")}){
    var h=new Harness{next=new(id,name,5)};h.Select();Need(!h.action.IsValid,"repeat/basic GCD does not generate Meditation; user hold remains");
  }
  var y=new Harness{ikiCd=80};y.Select();Need(y.action.Id==16487,"normal out-of-window Shoha behavior unchanged");
  Console.WriteLine($"PASS {checks} exact SAM capped Meditation weave route cases.");
 }
}
'''.replace('/*ROUTE*/',route).replace('    var no120 = samuraiHoldBurst;', '    var no120 = samuraiHoldBurst;')
with tempfile.TemporaryDirectory(prefix="sam-shoha-") as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","restore",str(d/'Audit.csproj'),"--source",str(d),"-m:1"],check=True)
 subprocess.run(["dotnet","build",str(d/'Audit.csproj'),"--no-restore","-c","Release","-m:1"],check=True)
 subprocess.run(["dotnet",str(d/'bin/Release/net10.0/Audit.dll')],check=True)
