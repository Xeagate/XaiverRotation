"""Exact NIN combo preview and final oGCD selector, observed Ninki and owned Bunshin status."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_MELEE_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("                    var ninjaComboNext =")
b=s.index("                    // The pre-upgrade Trick Attack",a)
route=s[a:b].replace('m->','m.')
a=s.index("                    action = First(XaiverNinjaTenChiJin.FinishExpiresBeforeNextWeave",b)
b=s.index("                }\n                break;",a)
selection=s[a:b]
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
record struct ActionChoice(uint Id=0,string? Name=null,ulong Target=0){public bool IsValid=>Id!=0;}
record struct St(uint StatusId,uint SourceId,int Param,float RemainingTime);
class Actor{public int Level=100;public St[] StatusList=[new(1954,1,1,5)];}
class Gauge{public int Ninki=85;}
class Native(Harness h){public uint GetActionStatus(ActionType t,uint id,ulong target,bool recast)=>h.NativeBlocked?1u:0u;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint id,ulong target)=>Valid&&target!=0;}
class Harness
{
 public uint source=1;public ulong enemy=2;
 public Actor actor=new();public Gauge ninja=new();
 public bool area,kassatsuActive,kassatsuPending,setupSuiton,mudraPressure,usePoweredMudra,NativeBlocked,prev=true,
     finisherReady=true,ninkiReady=true,tcjOpeningPriority,shadowForTarget,endingBurst,enhancedDamage,canLead,spendBeforeMug,
     ninjaSpend,openingOverlap,reserveBunshin;
 public float ninjaBurst=0,teamRemaining=0,tenriSeconds=0,baseCycle=2.12f,remaining=1.0f,raiju=0,phantom=0;
 public float? teamRecast=5;
 public int charges=0;
 public ActionChoice finisher=new(2255,"Aeolian Edge",2), action;
 public ActionChoice finishTcj,kassatsu,openingTeam,dokumori,strikeNow,northForTrick,dreamBurst,spendBeforeMeisui,meisui,startTcj,ninjaComboNorth,
    ninkiSpend,dreamFiller,bunshin;
 public bool Prev(string n)=>prev;
 public float Remaining(uint id)=>id==2690?raiju:id==2723?phantom:0;
 public ActionChoice NinjaComboFinisher(bool preview)=>finisherReady?finisher:default;
 public ActionChoice First(params ActionChoice[] a)=>a.FirstOrDefault(x=>x.IsValid);
 public void Select(){
  var m=new Native(this);var ninkiDamage=ninkiReady?new ActionChoice(7402,"Bhavacakra",enemy):default;
  var spendInBurst=XaiverNinjaNinkiPolicy.ShouldSpendDamage(ninja.Ninki,teamRemaining,ninjaBurst,teamRecast,openingOverlap,ninjaSpend,reserveBunshin)?ninkiDamage:default;
  /*ROUTE*/
  /*SELECT*/
 }
}
class Program{
 static int checks; static void Need(bool b,string x){checks++;if(!b)throw new Exception(x);}
 static void Main(){
  foreach(var (row,name) in new (uint,string)[]{(2255,"Aeolian Edge"),(3563,"Armor Crush")}){
    var h=new Harness{finisher=new(row,name,2)};h.Select();
    Need(h.action.Id==7402,"observed Lv84+ Bunshin 20 Ninki next exact combo must spend from 85 before team hold");
    foreach(var mutate in new Action<Harness>[] {x=>x.actor.Level=83,x=>x.ninja.Ninki=80,x=>x.actor.StatusList=[],x=>x.actor.StatusList=[new(1954,99,1,5)],x=>x.actor.StatusList=[new(1954,1,0,5)],x=>x.actor.StatusList=[new(1954,1,6,5)],x=>x.actor.StatusList=[new(1954,1,1,1.5f)],x=>x.actor.StatusList=[new(1954,1,1,float.NaN)],x=>x.charges=1,x=>x.usePoweredMudra=true,x=>x.kassatsu=new(2264,"Kassatsu"),x=>x.startTcj=new(7403,"Ten Chi Jin"),x=>x.finisherReady=false,x=>x.NativeBlocked=true,x=>x.prev=false,x=>x.area=true,x=>x.setupSuiton=true,x=>x.raiju=2,x=>x.phantom=2,x=>x.ninkiReady=false,x=>x.enemy=0}){
      h=new(){finisher=new(row,name,2)};mutate(h);h.Select();
      Need(h.action.Id!=7402,"unproven gain/deadline/native veto preserves normal hold");
    }
    h=new(){finisher=new(row,name,2),ninjaSpend=true};h.Select();Need(h.action.Id==7402,"existing resource spend override unchanged");
    h=new(){finisher=new(row,name,2)};XaiverNativeHostileRange.Valid=false;h.Select();Need(h.action.Id!=7402,"native range/LOS veto no cap override");XaiverNativeHostileRange.Valid=true;
    h=new(){finisher=new(row,name,2),strikeNow=new(36958,"Kunai's Bane")};h.Select();Need(h.action.Id==36958,"existing actual strike priority remains higher");
  }
  Console.WriteLine($"PASS {checks} source-linked NIN observed shadow combo Ninki cases.");
 }
}
'''.replace('/*ROUTE*/',route).replace('/*SELECT*/',selection)
with tempfile.TemporaryDirectory(prefix="nin-shadow-ninki-") as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","restore",str(d/'Audit.csproj'),"--source",str(d),"-m:1"],check=True)
 subprocess.run(["dotnet","build",str(d/'Audit.csproj'),"--no-restore","-c","Release","-m:1"],check=True)
 subprocess.run(["dotnet",str(d/'bin/Release/net10.0/Audit.dll')],check=True)
