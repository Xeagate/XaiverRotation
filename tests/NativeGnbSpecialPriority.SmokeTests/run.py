"""Replay the production GNB priority blocks and actual ordinary-key exclusions."""
from pathlib import Path
import subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
block=s.split('case XaiverTankJob.Gunbreaker:',1)[1].split('        if (gauge < 0',1)[0]
a=block.index('                if (gcd && gun.AmmoComboStep == 0 && XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(reignSeconds')
b=block.index('                // Protect the charge',a)
expiry=block[a:b]
a=block.index('                if (gcd && gun.AmmoComboStep == 0 && reignSeconds > 0 && (burst || !noMercyEnabled)')
b=block.index('                if (gcd && actor.Level >= (area ? 96 : 86)',a)
normal=block[a:b]
helper=''
if 'bool WaitGunbreakerSpecialGcd(' in block:
 a=block.index('                bool WaitGunbreakerSpecialGcd(')
 b=block.index('                var nextCombo',a)
 helper=block[a:b]
source=(root/'src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text()
a=source.index('    internal static bool OrdinaryKey(')
ordinary=source[a:source.index(';',a)+1]
a=s.index('    private static unsafe bool HasVerifiedTankCharge(');methods=s[a:s.index('    private static unsafe int ReadyChargeCount(',a)]
harness=r'''
#nullable enable
using XaiverRotation.Engine;
record struct ResolvedAction(uint Id,ulong Target=0,string Name=""){public bool IsValid=>Id!=0;}
record Actor(uint Level){public RowRef ClassJob=>new(37);}
record Gun(int AmmoComboStep);
record Target(ulong GameObjectId=2);
public record struct RowRef(uint RowId);
struct RecastGroupDetail {public bool IsActive;}
enum ActionType{Action}
namespace Lumina.Excel.Sheets{
public struct Action{
 public uint RowId;public RowRef ClassJob,ClassJobCategory,ActionCategory;
 public int ClassJobLevel,Cast100ms; public bool IsPlayerAction,IsPvP,IsRoleAction,AffectsPosition,TargetArea,CanTargetSelf,CanTargetHostile;
 public string Name;
}}
unsafe struct ActionManager{
 public bool Early,SpecificCooldown,MissingSpecific,WrongGroup,WrongMorph,NativeDenied;
 public uint TargetRow;
 private RecastGroupDetail detail;
 public uint GetAdjustedActionId(uint row)=>WrongMorph&&row==TargetRow?row+1:row;
 public int GetRecastGroup(int type,uint row)=>row==25760?12:57;
 public int GetAdditionalRecastGroup(ActionType type,uint row)=>row==25760?(WrongGroup?56:57):-1;
 public RecastGroupDetail* GetRecastGroupDetail(int row){if(MissingSpecific)return null;detail.IsActive=SpecificCooldown;fixed(RecastGroupDetail* p=&detail)return p;}
 public uint GetActionStatus(ActionType type,uint row,ulong target,bool checkRecast=true)=>NativeDenied&&row==TargetRow?42u:SpecificCooldown&&row==25760?1u:checkRecast&&Early?1u:0u;
 public bool IsRecastTimerActive(ActionType type,uint row)=>Early||(SpecificCooldown&&row==25760);
 public uint GetCurrentCharges(uint row)=>1; public static uint GetMaxCharges(uint row,uint level)=>2;
}
static class Plugin{
 public static bool IsTeachingProbe=false;public static float GcdQueueAheadSeconds=.35f;public static Objects ObjectTable=new();
 public static Data DataManager=new();public static uint DisabledRow;public static bool NoMercySuppressed;
 public static bool AllowsSkill(uint row)=>DisabledRow!=row&&!(row==16138&&NoMercySuppressed)&&XaiverOffensiveAoeGuard.CandidateAllowed(row);
}
class Objects{public Actor? LocalPlayer;}
class Data{public Dictionary<uint,Lumina.Excel.Sheets.Action> Rows=new();public Data GetExcelSheet<T>()=>this;public bool TryGetRow(uint row,out Lumina.Excel.Sheets.Action data)=>Rows.TryGetValue(row,out data);}
static class XaiverPveTarget{public static bool CanDamage(Target t)=>t.GameObjectId!=0;}
static class XaiverLocalActionRows{public static string Key(Lumina.Excel.Sheets.Action a)=>a.Name;}
static class XaiverOffensiveAoeGuard{public static uint DeniedRow;public static ulong ResolveTarget(uint row,ulong on)=>on;public static bool CandidateAllowed(uint row)=>DeniedRow!=row;}
static class XaiverNativeHostileRange{public static uint DeniedRow;public static bool Allows(uint row,ulong on)=>DeniedRow!=row&&on!=0;public static bool IsAbility(uint row)=>false;}
class Rejected{public bool IsBlocked(uint row,ulong on,long now)=>false;}
enum XaiverDecisionReason{NativeRejectionBackoff}
static class XaiverLiveDiagnostics{public static void Candidate(XaiverDecisionReason why,uint row){}public static uint Readiness(uint n,uint row)=>n;}
static unsafe class XaiverTeachingForecast{
 /*ORDINARY*/
 public static bool Ready(ActionManager* m,uint row,ulong target)=>m->Early&&Plugin.DataManager.Rows.TryGetValue(row,out var a)&&OrdinaryKey(a.Name)&&m->GetActionStatus(ActionType.Action,row,target,false)==0;
}
static unsafe class XaiverDrkNativeGcdQueue{public static bool Ready(ActionManager* m,Actor? actor,uint reference,uint row,ulong on,long now,float ahead)=>false;}
unsafe class Harness{
 const ulong Self=0xE0000000; const uint Wait=uint.MaxValue;
 private Rejected rejectedActions=new();private Dictionary<string,uint> rows=new();private uint selected;
 private ResolvedAction Resolve(ActionManager* m,string name,string[] upgrades)=>rows.TryGetValue(name,out var row)&&m->GetAdjustedActionId(row)==row&&Plugin.AllowsSkill(row)?new(row,0,name):default;
 private bool Submit(ActionManager* m,ResolvedAction action){if(!action.IsValid)return false;selected=action.Id;return true;}
 /*METHODS*/
 public uint Test(bool ordinaryEarly=true,int level=100,int gauge=2,int step=0,bool burst=true,float noMercySeconds=15,float reignSeconds=0,float sonicSeconds=0,bool preferReign=false,bool noMercyEnabled=true,float noMercyCooldown=30,float remaining=.30f,bool specific=false,bool missingSpecific=false,bool wrongGroup=false,bool wrongMorph=false,bool nativeDenied=false,bool wrongData=false,bool disabled=false,bool rangeDenied=false,bool footprintDenied=false,uint targetRow=25760,bool knownNoMercy=true){
  selected=0;var actor=new Actor((uint)level);Plugin.ObjectTable.LocalPlayer=actor;var target=new Target();var gun=new Gun(step);
  bool gcd=true;ulong singleTarget=2;uint gcdReference=16137;float nextGcd=2.5f;
  var gnbOptions=preferReign?XaiverGunbreakerQuickOption.PreferReign:XaiverGunbreakerQuickOption.None;
  var manager=new ActionManager{Early=ordinaryEarly,SpecificCooldown=specific,MissingSpecific=missingSpecific,WrongGroup=wrongGroup,WrongMorph=wrongMorph,NativeDenied=nativeDenied,TargetRow=targetRow};var m=&manager;
  Plugin.DisabledRow=disabled?targetRow:0;XaiverNativeHostileRange.DeniedRow=rangeDenied?targetRow:0;XaiverOffensiveAoeGuard.DeniedRow=footprintDenied?targetRow:0;
  rows.Clear();Plugin.NoMercySuppressed=!noMercyEnabled; if(knownNoMercy)rows["No Mercy"]=16138;Plugin.DataManager.Rows.Clear(); foreach(var (row,name,minimum,onSelf) in new (uint,string,int,bool)[]{(16137,"Keen Edge",1,false),(16162,"Burst Strike",30,false),(25760,"Double Down",90,true),(36937,"Reign of Beasts",100,false),(16153,"Sonic Break",54,false)}){
   rows[name]=row;Plugin.DataManager.Rows[row]=new(){RowId=row,Name=name,ClassJob=new(wrongData&&row==targetRow?32u:37u),ClassJobCategory=new(149),ActionCategory=new(3),ClassJobLevel=minimum,IsPlayerAction=true,CanTargetSelf=onSelf,CanTargetHostile=!onSelf};
  }
  ResolvedAction Ready(string name,ulong on,params string[] upgrades)=>rows.TryGetValue(name,out var row)&&Plugin.DataManager.Rows[row].ClassJobLevel<=level?GetReady(m,on,name,false,upgrades):default;
  /*HELPER*/
  var choices=new Dictionary<XaiverTankIntent,ResolvedAction>();
  var dd=Ready("Double Down",Self);if(dd.IsValid&&step==0)choices[XaiverTankIntent.DoubleDown]=dd;
  var spender=Ready("Burst Strike",singleTarget);if(spender.IsValid&&step==0)choices[XaiverTankIntent.BurstStrike]=spender;
  var filler=Ready("Keen Edge",singleTarget);if(filler.IsValid)choices[XaiverTankIntent.SingleCombo]=filler;
  /*EXPIRY*/
  /*NORMAL*/
  var state=new XaiverTankCombatState(XaiverTankJob.Gunbreaker,true,true,false,gcd,false,burst,gauge,6,10000,0,false,false,false,false);
  var plan=XaiverTankRotation.Evaluate(state,choices.Keys.ToHashSet());
  if(choices.TryGetValue(plan.Gcd,out var action))Submit(m,action);return selected;
 }
}
static class Run{
 const uint Wait=uint.MaxValue;static int total,failed;
 static void Main(){
 var h=new Harness();
 void C(uint expect,uint actual,string label){total++;if(expect!=actual){failed++;Console.WriteLine($"FAIL {label}: expected {expect}, got {actual}");}}
 C(Wait,h.Test(),"Double Down priority retained: hasted prequeue must not consume second cartridge");
 C(25760,h.Test(ordinaryEarly:false),"Double Down true-ready exact native send");
 C(Wait,h.Test(burst:false,noMercyEnabled:false,noMercySeconds:0),"standalone Double Down early retains native slot without nonexistent buff deadline");
 C(25760,h.Test(ordinaryEarly:false,burst:false,noMercyEnabled:false,noMercySeconds:0),"standalone true-ready exact native send");
 C(16137,h.Test(burst:false,noMercyEnabled:false,noMercySeconds:0,knownNoMercy:false),"missing No Mercy is not explicit suppression");
 C(16137,h.Test(burst:false,noMercyEnabled:false,noMercySeconds:0,specific:true),"standalone native independent recast blocks reservation");

 C(16162,h.Test(specific:true),"specific cooldown still active allows ordinary spender");
 C(16162,h.Test(missingSpecific:true),"unreadable specific cooldown no hold");
 C(16162,h.Test(wrongGroup:true),"unknown native GCD group no hold");
 C(16162,h.Test(wrongMorph:true),"wrong current adjusted action no hold");
 C(16162,h.Test(nativeDenied:true),"native rejected shape no hold");
 C(16162,h.Test(wrongData:true),"wrong exact job metadata no hold");
 C(16162,h.Test(disabled:true),"disabled Double Down no hold");
 C(16162,h.Test(rangeDenied:true),"native range invalid no hold");
 C(16162,h.Test(footprintDenied:true),"AoE footprint invalid no hold");
 C(16162,h.Test(gauge:1),"insufficient cartridge no hold");
 C(16137,h.Test(burst:false),"no active burst no hold");
 C(16162,h.Test(noMercySeconds:.2f),"burst expires before handoff no hold");
 C(16162,h.Test(level:89),"unlearned Double Down no hold");
 C(16137,h.Test(step:1),"active chain cannot be displaced");
 C(Wait,h.Test(reignSeconds:2,burst:false,targetRow:36937),"expiring native Reign must not lose slot");
 C(36937,h.Test(ordinaryEarly:false,reignSeconds:2,burst:false,targetRow:36937),"Reign true-ready exact native send");
 C(Wait,h.Test(reignSeconds:12,preferReign:true,targetRow:36937),"explicit Reign preference priority retained");
 C(Wait,h.Test(reignSeconds:7,burst:false,targetRow:36937),"existing fallback near-expiry Reign priority retained");
 C(16162,h.Test(reignSeconds:12,preferReign:true,noMercySeconds:.2f,noMercyCooldown:5,targetRow:36937),"preferred Reign burst disappears before handoff");
 C(16162,h.Test(reignSeconds:12,noMercySeconds:.2f,noMercyCooldown:5,targetRow:36937),"fallback Reign burst disappears before handoff");
 C(16137,h.Test(reignSeconds:.2f,burst:false,targetRow:36937),"proc expires before handoff no wait");
 C(16137,h.Test(reignSeconds:2,burst:false,targetRow:36937,nativeDenied:true),"Reign native status denies no hold");
 C(16137,h.Test(reignSeconds:2,burst:false,targetRow:36937,rangeDenied:true),"Reign target out of range no hold");
 C(16137,h.Test(reignSeconds:2,burst:false,targetRow:36937,disabled:true),"Reign disabled no hold");
 C(16137,h.Test(reignSeconds:2,burst:false,targetRow:36937,level:99),"unlearned Reign no hold");
 C(16137,h.Test(reignSeconds:0,burst:false,targetRow:36937),"no Reign proc no hold");
 Console.WriteLine($"GNB exact special GCD priority {total-failed}/{total}");if(failed!=0)Environment.Exit(1);
 }}
'''
for token,body in {'/*ORDINARY*/':ordinary,'/*METHODS*/':methods,'/*HELPER*/':helper,'/*EXPIRY*/':expiry,'/*NORMAL*/':normal}.items():
 assert harness.count(token)==1
 harness=harness.replace(token,body.replace('return;','return selected==0?Wait:selected;') if token in ('/*EXPIRY*/','/*NORMAL*/') else body)
with tempfile.TemporaryDirectory(prefix='gnb-special-gcd-') as d:
 p=Path(d);(p/'Program.cs').write_text(harness);(p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>'+f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'+'</ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Test.csproj'),'--disable-build-servers'],check=True)
