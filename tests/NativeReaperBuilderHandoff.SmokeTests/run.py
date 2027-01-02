"""Native-mocked, source-linked RPR builder chooser + actual common specific-recast queue guard."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get('XAIVER_MELEE_SOURCE',str(root/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs'))).read_text()
a=s.index('                    ActionChoice OrdinaryReaperCombo()')
b=s.index('                    if (!action.IsValid && !pendingPerfectio && !pendingOcculta &&',a)
route=s[a:b].replace('m->','m.').replace('timer->','timer.')
q=(root/'src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text()
a=q.index('        var shared = manager->GetRecastGroup',q.index('        if (!AllowsRangedPrequeue(row,target,'))
b=q.index('\n    }',a)
queue=q[a:b].replace('manager->','manager.').replace('cooldown->','cooldown.')
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
record struct ActionChoice(uint Id=0,ulong Target=0,string? Name=null){public bool IsValid=>Id!=0;}
class Job{public uint RowId=39;}
class Actor{public byte Level=100;public Job ClassJob=new();}
class Gauge{public int Soul;}
class Timer{public bool IsActive=true;}
class Frame{public uint Reference=24373;}
static class ActionManager{public static int Max=2;public static int GetMaxCharges(uint row, byte level)=>Max;}
static class Plugin{public static bool IsTraining,IsTeachingProbe;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint row,ulong target)=>Valid&&target!=0;}
static class XaiverOffensiveAoeGuard{public static bool Valid=true;public static bool CandidateAllowed(uint row)=>row!=24381||Valid;public static ulong ResolveTarget(uint row,ulong target)=>target;}
static class XaiverMachinistToolChargeNative{public static bool IsTool(uint row)=>false;public static bool HasUsableCharge(Native m,uint row,byte level,int shared)=>false;}
class Reject{public bool Block;public bool IsBlocked(uint row,ulong target,long now)=>Block;}
static class XaiverOptionalHostileGcdRetry{public static bool ShouldYield(Native m,Reject rejection,uint row,ulong target,uint alt,ulong altTarget,long now,int soul,int gain,bool protectedSequence)=>rejection.Block;}
class Native(Harness h){
 public int GetRecastGroup(int type,uint row)=>row is 24380 or 24381?h.primary:57;
 public int GetAdditionalRecastGroup(ActionType t,uint row)=>row is 24380 or 24381?h.additional:-1;
 public Timer? GetRecastGroupDetail(int group)=>h.timerMissing?null:new Timer{IsActive=h.refilling};
 public int GetCurrentCharges(uint row)=>h.charges;
 public uint GetActionStatus(ActionType type,uint row,ulong target,bool checkRecast=true)=>row is 24380 or 24381?
  (h.nativeBlocked||h.charges<=0||target==0||checkRecast&&h.ordinaryEarly?1u:0u):0u;
}
class Harness{
 public Actor actor=new(); public Gauge reaper=new();public Reject rejectedActions=new();public Frame f=new();
 public bool ordinaryEarly=true,near=true,outerArea,area,reaperUseSoulBuilder=true,hasSoulFinisher,waitingForExecutioner,pendingPerfectio,pendingOcculta,enshrouded;
 public bool enabled=true,exact=true,refilling=true,timerMissing,nativeBlocked,combo=true; public int charges=1,primary=8,additional=57;
 public uint referenceId=24373;public long now=1000;public ulong enemy=5;const ulong Self=0xE0000000;public string firstName="Slice";public ActionChoice action;public bool Reserved;
 bool Known(string n)=>n switch{"Soul Slice"=>actor.Level>=60,"Soul Scythe"=>actor.Level>=65,_=>true};
 bool Enabled(string n)=>Known(n)&&enabled;
 bool Prev(string n)=>combo&&n=="Slice";
 ActionChoice First(params ActionChoice[] rows)=>rows.FirstOrDefault(x=>x.IsValid);
 ActionChoice Resolve(Native m,string n,string[] upgrades)=>!Enabled(n)||!exact?default:new(n=="Soul Scythe"?24381u:24380u,0,n);
 ActionChoice Area(string n)=>area?Around(n):default;
 ActionChoice Around(string n)=>Ready(n,Self);
 ActionChoice Target(string n)=>Ready(n,enemy);
 // SGE's independently integrated exact charge helper is unreachable in this job39
 // fixture. Throw if accidentally called: the Reaper proof cannot lean on that exception.
 bool SagePhlegmaCharge(Native m, Actor a, object data, int shared, int primary, int additional)
  => throw new InvalidOperationException("Reaper must never enter the Sage Phlegma gate");
 bool EarlyReady(Native manager,uint row,ulong target){
  var data = new object();
  /*QUEUE*/
 }
 ActionChoice Ready(string n,ulong target){
  if(n is "Soul Slice" or "Soul Scythe"){
   var m=new Native(this);var candidate=Resolve(m,n,[]);if(!candidate.IsValid||!XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Id)||!XaiverNativeHostileRange.Allows(candidate.Id,target))return default;
   return (ordinaryEarly&&EarlyReady(m,candidate.Id,target)||m.GetActionStatus(ActionType.Action,candidate.Id,target)==0)?candidate with {Target=target}:default;
  }
  return n=="Waxing Slice"?new(24374,target,n):n=="Infernal Slice"?new(24375,target,n):n=="Spinning Scythe"?new(24376,target,n):new(24373,target,n);
 }
 public void Select(bool preserveHigher=false){if(!preserveHigher)action=default;var m=new Native(this);Reserved=true;
  /*ROUTE*/
  Reserved=false;
 }
 public void Consume(){if(!Reserved && action.Id is 24380 or 24381){charges--;reaper.Soul+=50;} else if(!Reserved && action.IsValid)reaper.Soul+=10;action=default;now+=2500;}
}
class Program{
 static int checks,failed;static void Need(bool b,string why){checks++;if(!b){failed++;if(failed<10)Console.WriteLine("FAIL " + why);}}
 static void Main(){
  Need(XaiverPveActionIdentity.Resolve(24380,39,180,false,false)=="Soul Slice"&&XaiverPveActionIdentity.Resolve(24381,39,180,false,false)=="Soul Scythe","pinned exact PvE identities");
  foreach(var level in new byte[]{78,90,100})foreach(var area in new[]{false,true})foreach(var firstGroup in new[]{true,false}){
   var h=new Harness{area=area};h.actor.Level=level;if(!firstGroup){h.primary=57;h.additional=8;}
   h.Select();Need(h.Reserved&&!h.action.IsValid,$"Lv{level} area{area} charged native-ready row must reserve true handoff");
   h.ordinaryEarly=false;h.Select();Need(!h.Reserved&&h.action.Id==(area?24381:24380),"true native-ready builder wins original priority");h.Consume();
   Need(h.charges==0&&h.reaper.Soul==50,"one accepted charge / 50 Soul, no double consumption");
   h.ordinaryEarly=true;h.Select();Need(!h.Reserved&&h.action.IsValid&&h.action.Id is not(24380 or 24381),"after consumed receipt empty charge releases ordinary GCD");
  }
  // Repeated early selections cannot steal an otherwise legal native full GCD.
  var seq=new Harness();for(int frame=0;frame<3;frame++){seq.Select();Need(seq.Reserved&&!seq.action.IsValid,"repeated early frame reserves without sending");}
  seq.ordinaryEarly=false;seq.Select();seq.Consume();Need(seq.charges==0&&seq.reaper.Soul==50,"native-ready frame consumes one charge");
  // Simulate three actual accepted GCD boundaries. A queued ordinary choice
  // consumes the boundary; only a reservation permits a second true-ready poll.
  foreach(var area in new[]{false,true}) {
   var flow=new Harness{area=area};var used=new List<uint>();
   for(int cycle=0;cycle<3;cycle++){
     flow.ordinaryEarly=true;flow.Select();
     if(flow.Reserved){flow.ordinaryEarly=false;flow.Select();}
     used.Add(flow.action.Id);flow.Consume();
   }
   Need(used[0]==(area?24381u:24380u)&&used.Skip(1).All(x=>x is not (24380 or 24381))&&flow.charges==0&&flow.reaper.Soul==70,"three accepted GCDs consume exactly one remaining builder charge, then continue ordinary combo");
  }
  foreach(var change in new Action<Harness>[] {x=>x.enabled=false,x=>x.exact=false,x=>x.charges=0,x=>x.charges=-1,x=>x.charges=3,x=>x.nativeBlocked=true,x=>x.timerMissing=true,x=>x.additional=9,x=>x.reaperUseSoulBuilder=false,x=>x.reaper.Soul=51,x=>x.rejectedActions.Block=true,x=>x.actor.Level=77,x=>x.enemy=0}){
    var h=new Harness();change(h);h.Select();Need(!h.Reserved&&h.action.IsValid,"zero/unproven charge, wrong identity, disabled, cutoff, native reject or high Soul retains native fallback");}
  var control=new Harness{refilling=false};control.Select();Need(!control.Reserved&&control.action.Id==24380,"ordinary already legal builder is queued, not delayed");
  control=new Harness{action=new(36973,5,"Perfectio")};control.Select(preserveHigher:true);Need(!control.Reserved&&control.action.Id==36973,"higher committed GCD never overwritten");
  control=new Harness{area=true};XaiverOffensiveAoeGuard.Valid=false;control.Select();Need(control.Reserved,"blocked AoE can reserve exact single-target builder");control.ordinaryEarly=false;control.Select();Need(control.action.Id==24380,"AoE veto retains ST at handoff");XaiverOffensiveAoeGuard.Valid=true;
  control=new Harness();XaiverNativeHostileRange.Valid=false;control.Select();Need(!control.Reserved&&control.action.IsValid,"native range veto does not reserve");XaiverNativeHostileRange.Valid=true;
  ActionManager.Max=1;control=new Harness();control.Select();Need(!control.Reserved&&control.action.IsValid,"one-charge/inconsistent refill must not reserve");ActionManager.Max=2;
  control=new Harness{ordinaryEarly=false};control.rejectedActions.Block=true;control.Select();Need(control.action.Id==24374,"existing rejected optional melee builder yields to real combo");
  Console.WriteLine($"RPR charged builder actual chooser + actual specific recast gate: {checks-failed}/{checks}; failure={failed}");System.Environment.ExitCode=failed==0?0:1;
 }
}
'''.replace('/*QUEUE*/',queue).replace('/*ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix='rpr-builder-handoff-') as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(['dotnet','restore',str(d/'Audit.csproj'),'--source',str(d),'-m:1'],check=True)
 subprocess.run(['dotnet','build',str(d/'Audit.csproj'),'--no-restore','-c','Release','-m:1'],check=True)
 subprocess.run(['dotnet',str(d/'bin/Release/net10.0/Audit.dll')],check=True)
