"""Actual VPR resource/priority chooser, GCD fallthrough, and shared ordinary key gate."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get('XAIVER_MELEE_SOURCE',str(root/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs'))).read_text()
a=s.index('                ActionChoice ViperBeforeBasic()');b=s.index('                var rangedViperFollowup',a);route=s[a:b].replace('m->','m.')
a=s.index('                    if (!action.IsValid) action = ViperBeforeBasic();',b);b=s.index('\n                }\n                else',a);outer=s[a:b]
q=(root/'src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text();a=q.index('    internal static bool OrdinaryKey(');b=q.index('\n\n',a);key=q[a:b]
a=s.index('                    if (viper.AnguineTribute > 0)',s.index('                var rangedViperFollowup'));b=s.index('                    if (!action.IsValid && inVice',a);generation=s[a:b].replace('m->','m.')
program=r'''
using XaiverRotation.Engine;
enum ActionType{Action}
record struct ActionChoice(uint Id=0,ulong Target=0,string? Name=null){public bool IsValid=>Id!=0;}
class Actor{public int Level=100;}
class Gauge{public int AnguineTribute,SerpentOffering=50,RattlingCoilStacks;}
class Combo{public float Timer=0;}
class Native(Harness h){public Combo Combo=new();public uint GetActionStatus(ActionType t,uint row,ulong target,bool checkRecast=true)=>target==0||h.nativeBlocked||checkRecast&&h.ordinaryEarly?1u:0u;public uint GetAdjustedActionId(uint row)=>h.morph.GetValueOrDefault(row,row);}
static class ActionManager{public static int GetAdjustedRecastTime(ActionType type,uint row)=>2500;}
static class Plugin{public static bool Allowed=true;public static bool AllowsSkill(uint root,uint row)=>Allowed;}
static class XaiverNativeHostileRange{public static bool Valid=true;public static bool Allows(uint row,ulong target)=>Valid&&target!=0;}
static class XaiverOffensiveAoeGuard{public static bool Valid=true;public static bool CandidateAllowed(uint id)=>Valid;}
class Reject{public bool Block;public bool IsBlocked(uint row,ulong target,long now)=>Block;}
class Harness{
 public bool ordinaryEarly=true,inVice,reawakened,areaViceBlocked,useViperReawaken=true,useViperIre=true,useViperFury=true,enabled=true,nativeBlocked,exact=true,viceReady,viceCap,ireReady,coilReady=true,known=true;
 public int coilCap=3;public float hunters=30,swift=30,viperFree=0;public float? ireCooldown=60;public string hunterRoute="Hunter's Sting",swiftRoute="Swiftskin's Sting";
 public uint referenceId=34606;public long now=1000,viperOpenedAt=-1;public bool viperUsedOpeningVice;public XaiverViperQuickOption viperOptions;
 public Actor actor=new();public Gauge viper=new();public Native m;public Reject rejectedActions=new();public ActionChoice action;public bool Reserved;public int dread;
 public ulong enemy=5;const ulong Self=0xE0000000;
 public Dictionary<string,uint> rows=new(){["Steel Fangs"]=34606,["Steel Maw"]=34614,["Reaving Fangs"]=34607,["Reaving Maw"]=34615,["Hunter's Coil"]=34621,["Hunter's Den"]=34624,["Swiftskin's Coil"]=34622,["Swiftskin's Den"]=34625,["Reawaken"]=34626,["First Generation"]=34627,["Second Generation"]=34628,["Third Generation"]=34629,["Fourth Generation"]=34630,["Ouroboros"]=34631};
 public Dictionary<uint,uint> morph=new();
 public Harness(){m=new(this);}
 bool Known(string name)=>known;bool Enabled(string name)=>name=="Reawaken"?enabled:true;
 ActionChoice Resolve(Native m,string name,string[] upgrades)=>enabled&&exact&&name=="Reawaken"?new(34626,0,name):default;
 ActionChoice First(params ActionChoice[] a)=>a.FirstOrDefault(x=>x.IsValid);
 /*KEY*/
 ActionChoice ViperWeapon(string name,ulong on)=> name=="Reawaken"?
  (enabled&&exact&&XaiverOffensiveAoeGuard.Valid&&XaiverNativeHostileRange.Valid&&(!ordinaryEarly||OrdinaryKey(name))&&m.GetActionStatus(ActionType.Action,34626,on,!ordinaryEarly)==0?new(34626,on,name):default)
  : name=="Uncoiled Fury"&&coilReady?new(34633,on,name):default;
 ActionChoice Around(string n)=>ireReady?new(34647,Self,n):default;
 (ActionChoice Action,bool Capping) ReadVice()=> (viceReady?new(34620,enemy,"Vicewinder"):default,viceCap);
 ActionChoice ViperBasic(bool area)=>new(34606,enemy,"Steel Fangs");
 ActionChoice PlanViperBasic()=>ViperBasic(false);
 /*ROUTE*/
 public void Select(){Reserved=true;action=default;
  /*OUTER*/
  Reserved=false;
 }
 public ActionChoice Generation(){action=default;return Gen();ActionChoice Gen(){
   /*GEN*/
   return action;
 }}
 public void Accept(){if(action.Id==34626){viper.SerpentOffering=Math.Max(0,viper.SerpentOffering-(viperFree>0?0:50));viperFree=0;reawakened=true;viper.AnguineTribute=actor.Level>=96?5:4;}}
}
class Program{
 static int checks,failed; static void Need(bool b,string msg){checks++;if(!b){failed++;if(failed<10)Console.WriteLine("FAIL "+msg);}}
 static void Main(){
  Need(XaiverPveActionIdentity.Resolve(34626,41,196,false,false)=="Reawaken","exact pinned learned row");
  foreach(byte level in new byte[]{90,95,96,100})foreach(float free in new[]{0f,3f,15f}){
   var h=new Harness{viperFree=free};h.actor.Level=level;if(free>0)h.viper.SerpentOffering=0;
   h.Select();Need(h.Reserved&&h.action.Id==34626,"native eligible ordinary-excluded Reawaken must reserve rather than queue starter");
   h.ordinaryEarly=false;h.Select();Need(!h.Reserved&&h.action.Id==34626,"actual true-ready Reawaken unchanged");h.Accept();
   var total=h.viper.AnguineTribute;
   for(int i=0;i<total;i++){
    var expected=new[]{"First Generation","Second Generation","Third Generation","Fourth Generation","Ouroboros"}[i];
    h.dread=7+i;var roots=XaiverViperTiming.GenerationRoots(expected);var row=h.rows[expected];var parent=h.rows[roots.Primary!];h.morph.Clear();h.morph[parent]=row;
    // The actual live generation branch will not send before native readiness.
    h.ordinaryEarly=true;Need(!h.Generation().IsValid,"committed generation early wait");
    h.ordinaryEarly=false;h.nativeBlocked=true;Need(!h.Generation().IsValid,"native denial cannot advance generation");h.nativeBlocked=false;
    h.morph[parent]=row+99;Need(!h.Generation().IsValid,"wrong native morph cannot advance generation");h.morph[parent]=row;
    var chosen=h.Generation();Need(chosen.Id==row&&chosen.Name==expected&&chosen.Target==h.enemy,"true-ready exact native generation in sequence");h.viper.AnguineTribute--;
   }
   Need(h.viper.AnguineTribute==0,"native accepted chain consumes each tribute once");
  }
  foreach(var change in new Action<Harness>[] {x=>x.actor.Level=89,x=>x.enabled=false,x=>x.known=false,x=>x.exact=false,x=>x.useViperReawaken=false,x=>x.viper.SerpentOffering=49,x=>x.hunters=9,x=>x.swift=9,x=>x.m.Combo.Timer=5,x=>x.ireCooldown=30,x=>x.nativeBlocked=true,x=>x.rejectedActions.Block=true}){
   var h=new Harness();change(h);h.Select();Need(!h.Reserved&&h.action.Id==34606,"disabled, native denied, missing resource/buff or unsafe combo retains basic fallback");}
  var control=new Harness();Plugin.Allowed=false;control.Select();Need(!control.Reserved&&control.action.Id==34606,"disabled generation route never initiates Reawaken");Plugin.Allowed=true;
  control=new Harness();XaiverOffensiveAoeGuard.Valid=false;control.Select();Need(!control.Reserved&&control.action.Id==34606,"native effect-footprint veto preserves fallback");XaiverOffensiveAoeGuard.Valid=true;
  control=new Harness();XaiverNativeHostileRange.Valid=false;control.Select();Need(!control.Reserved&&control.action.Id==34606,"native range/self veto preserves fallback");XaiverNativeHostileRange.Valid=true;
  control=new Harness{viceReady=true,viceCap=true};control.Select();Need(!control.Reserved&&control.action.Id==34620,"existing capping Vice route priority unchanged");
  control=new Harness{viceReady=true,viceCap=true,viperFree=3};control.Select();Need(control.Reserved&&control.action.Id==34626,"expiring free Reawaken ahead of capping Vice as before");
  control=new Harness{viceReady=true,viceCap=true};control.viper.RattlingCoilStacks=3;control.Select();Need(!control.Reserved&&control.action.Id==34633,"existing coil room priority unchanged");
  Console.WriteLine($"VPR native Reawaken and sequential Generations: {checks-failed}/{checks}; failures={failed}");System.Environment.ExitCode=failed==0?0:1;
 }
}
'''.replace('/*KEY*/',key).replace('/*ROUTE*/',route).replace('/*OUTER*/',outer).replace('/*GEN*/',generation.replace('return;','return default;'))
with tempfile.TemporaryDirectory(prefix='viper-reawaken-handoff-') as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(['dotnet','restore',str(d/'Audit.csproj'),'--source',str(d),'-m:1'],check=True)
 subprocess.run(['dotnet','build',str(d/'Audit.csproj'),'--no-restore','-c','Release','-m:1'],check=True)
 subprocess.run(['dotnet',str(d/'bin/Release/net10.0/Audit.dll')],check=True)
