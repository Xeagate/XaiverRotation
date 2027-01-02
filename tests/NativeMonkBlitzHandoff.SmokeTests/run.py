"""Actual live MNK SelectMonkGcd source with native readiness and gauge mocks."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_MELEE_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("                ActionChoice SelectMonkGcd(")
b=s.index("                if (gcd)",a)
route=s[a:b].replace('m->','m.')
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
enum BeastChakra{None,OpoOpo,Raptor,Coeurl}
[Flags]enum Nadi{None=0,Solar=1,Lunar=2}
record struct ActionChoice(uint Id=0,string? Name=null,ulong Target=0){public bool IsValid=>Id!=0;}
class Gauge{public BeastChakra BeastChakra1,BeastChakra2,BeastChakra3;public Nadi Nadi;}
class Native(Harness h){public uint GetActionStatus(ActionType t,uint id,ulong target,bool recast)=>h.NativeBlocked||recast&&h.ordinaryEarly?1u:0;}
static class XaiverOffensiveAoeGuard{public static bool Valid=true;public static bool CandidateAllowed(uint id)=>Valid;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint id,ulong target)=>Valid&&target!=0;}
class Harness
{
    public bool ordinaryEarly=true,preview,perfectBalance,useBlitz=true,enabled=true,known=true,NativeBlocked,fireReady,windReady,ForceSolar,ForceLunar,GaugeGate;
    public float monkFireSeconds=10,monkWindSeconds=10;
    public string BlitzName="Phantom Rush";
    public uint BlitzId=25769;
    public ulong enemy=5;const ulong Self=0xE0000000;
    public Gauge monk=new();
    public bool Reserved;
    public Native m;
    public Harness(){m=new(this);}
    bool Known(string n)=>known&&(n!="Masterful Blitz"||actorLevel>=60);
    bool MonkOption(XaiverMeleeQuickOption o)=>o==XaiverMeleeQuickOption.Solar&&ForceSolar||o==XaiverMeleeQuickOption.Lunar&&ForceLunar;
    ActionChoice Resolve(Native m,string name,string[] upgrades)=>enabled&&known&&(!GaugeGate||monk.BeastChakra3!=BeastChakra.None)?new(BlitzId,BlitzName):default;
    ActionChoice MonkFireReply()=>fireReady?new(36950,"Fire's Reply",enemy):default;
    ActionChoice MonkWindReply()=>windReady?new(36949,"Wind's Reply",enemy):default;
    ActionChoice Opo()=>new(53,"Bootshine",enemy);
    ActionChoice Raptor()=>new(54,"True Strike",enemy);
    ActionChoice Coeurl()=>new(56,"Snap Punch",enemy);
    float Remaining(uint id)=>0;
    public int actorLevel=100;
    (int Level,int Other) actor=> (actorLevel,0);
    ActionChoice First(params ActionChoice[] choices)=>choices.FirstOrDefault(x=>x.IsValid);
    /*ROUTE*/
    public ActionChoice Select()=>SelectMonkGcd(out Reserved);
}
class Program
{
 static int checks;static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
 static void Main(){
  foreach(var (id,name) in new (uint,string)[]{(3543,"Tornado Kick"),(3545,"Elixir Field"),(25765,"Celestial Revolution"),(25768,"Rising Phoenix"),(25769,"Phantom Rush"),(25882,"Flint Strike"),(36948,"Elixir Burst")}){
   var h=new Harness{BlitzId=id,BlitzName=name};var c=h.Select();
   Need(h.Reserved&&!c.IsValid,"exact transformed Blitz must not be overwritten by speculative form GCD: "+name);
   h.ordinaryEarly=false;c=h.Select();
   Need(!h.Reserved&&c.Id==id&&c.Target==(XaiverMeleeFinisherTargets.ForBlitz(name)==XaiverMeleeFinisherTarget.Self?0xE0000000UL:5UL),"true-ready transformed target preserved");
   h=new(){BlitzId=id,BlitzName=name,fireReady=true,monkFireSeconds=2};c=h.Select();
   Need(!h.Reserved&&c.Id==36950,"urgent Fire Reply before Blitz maintained");
   h=new(){BlitzId=id,BlitzName=name,windReady=true,monkWindSeconds=2};c=h.Select();
   Need(!h.Reserved&&c.Id==36949,"urgent Wind Reply before Blitz maintained");
   foreach(var reject in new Action<Harness>[] {x=>x.enabled=false,x=>x.useBlitz=false,x=>x.known=false,x=>x.NativeBlocked=true,x=>x.BlitzName="Masterful Blitz"}){
     h=new(){BlitzId=id,BlitzName=name};reject(h);c=h.Select();
     Need(!h.Reserved&&c.Id==53,"disabled/unlearned/native blocked/placeholder retains normal form fallback");
   }
   h=new(){BlitzId=id,BlitzName=name};XaiverOffensiveAoeGuard.Valid=false;c=h.Select();
   Need(!h.Reserved&&c.Id==53,"footprint veto no reserve");XaiverOffensiveAoeGuard.Valid=true;
   XaiverNativeHostileRange.Valid=false;c=h.Select();
   Need(!h.Reserved&&c.Id==53,"native range/LOS veto no reserve");XaiverNativeHostileRange.Valid=true;
  }
  // Three actual planner selections update Beast Chakra only after their
  // accepted GCD, then exact native Blitz handoff and ordinary recovery.
  foreach(var (solar,names,forms,blitzName,blitzId) in new (bool,string[],BeastChakra[],string,uint)[]{
   (true,new[]{"Bootshine","True Strike","Snap Punch"},new[]{BeastChakra.OpoOpo,BeastChakra.Raptor,BeastChakra.Coeurl},"Rising Phoenix",25768),
   (false,new[]{"Bootshine","Bootshine","Bootshine"},new[]{BeastChakra.OpoOpo,BeastChakra.OpoOpo,BeastChakra.OpoOpo},"Elixir Burst",36948)}){
   var h=new Harness{GaugeGate=true,perfectBalance=true,ForceSolar=solar,ForceLunar=!solar,BlitzId=blitzId,BlitzName=blitzName};
   for(int step=0;step<3;step++){
      var form=h.Select();Need(form.Name==names[step]&&!h.Reserved,"successive accepted Balance form");
      if(step==0)h.monk.BeastChakra1=forms[step];if(step==1)h.monk.BeastChakra2=forms[step];if(step==2)h.monk.BeastChakra3=forms[step];
   }
   h.perfectBalance=false;Need(!h.Select().IsValid&&h.Reserved,"three observed chakra reserve exact transformed Blitz");
   h.ordinaryEarly=false;Need(h.Select().Id==blitzId&&!h.Reserved,"native full-GCD Blitz consumes confirmed form sequence");
   h.monk.BeastChakra1=h.monk.BeastChakra2=h.monk.BeastChakra3=BeastChakra.None;
   Need(h.Select().Id==53&&!h.Reserved,"after Blitz receipt ordinary form resumes");
  }
  var low=new Harness{actorLevel=50,perfectBalance=true,GaugeGate=true};
  Need(low.Select().Id==53&&!low.Reserved,"level50 free-form Balance does not require unlearned Blitz");
  Console.WriteLine($"PASS {checks} source-linked MNK exact Blitz scheduler and fallback.");
 }
}
'''.replace('/*ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix="monk-blitz-") as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","restore",str(d/'Audit.csproj'),"--source",str(d),"-m:1"],check=True)
 subprocess.run(["dotnet","build",str(d/'Audit.csproj'),"--no-restore","-c","Release","-m:1"],check=True)
 subprocess.run(["dotnet",str(d/'bin/Release/net10.0/Audit.dll')],check=True)
