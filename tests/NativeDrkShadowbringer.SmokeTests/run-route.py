"""Run the production DRK Shadowbringer eligibility and ogcd order, not a copied planner."""
from pathlib import Path
import sys
import subprocess
import tempfile
root=Path(__file__).resolve().parents[2]
source=(root/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text(encoding='utf-8')
block=source.split('case XaiverTankJob.DarkKnight:',1)[1].split('case XaiverTankJob.Gunbreaker:',1)[0]
start=block.index('                var shadow = actor.Level >= 90')
charge=block[start:block.index('                var saltReady',start)]
start=block.index('                if (weave && TryOffGcd(m, gcdReference, livingShadow,')
route=block[start:block.index('                break;',start)].replace('return;','return true;')
start=source.index('    private unsafe bool TryOffGcd(')
method=source[start:source.index('    private unsafe ResolvedAction Resolve(',start)]
start=source.index('    private static unsafe int ReadyChargeCount(')
count=source[start:source.index('    private static unsafe bool TeamMedicineReady(',start)]
harness=r'''
using XaiverRotation.Engine;
record struct ResolvedAction(uint Id,ulong Target=2,string Name="") {public bool IsValid=>Id!=0;}
record Actor(int Level);
unsafe struct ActionManager {public int Charges;public static int Max=2;public static uint GetMaxCharges(uint row,int level)=>(uint)Max;public uint GetCurrentCharges(uint row)=>(uint)Charges;}
unsafe sealed class Harness {
public int weavesUsed, Applied;public uint Reject,Accepted;public List<uint> Attempts=[];private bool legal,shadowReady;
private ResolvedAction GetReady(ActionManager* m,ulong target,string name,bool charged,string[] upgrades)=>shadowReady?new(25757,target,name):default;
private bool Submit(ActionManager* manager,ResolvedAction action,bool weave=false,uint weaveReference=0){if(!weave||weaveReference!=3617)throw new Exception("non-weave submission");Attempts.Add(action.Id);if(!legal||action.Id==Reject)return false;Applied++;Accepted=action.Id;return true;}
/*METHOD*/
/*COUNT*/
public bool Slot(int charges=2,int max=2,bool darkBurst=true,float shadowCooldown=100,int level=100,float darksideSeconds=45,bool weave=true,bool nativeReady=true,bool nativeWeave=true,bool living=false,bool follow=false,bool del=false,bool drain=false,bool carve=true,bool salt=true,bool edge=false){ActionManager manager=new(){Charges=charges};ActionManager* m=&manager;ActionManager.Max=max;Actor actor=new(level);ulong singleTarget=2;uint gcdReference=3617;legal=nativeWeave;shadowReady=nativeReady;
ResolvedAction A(bool b,uint row)=>b?new(row):default;
var livingShadow=A(living,16472);var saltFollowup=A(follow,25755);var delirium=A(del,7390);var drain=A(drain,3641);var carve=A(carve,3643);var salt=A(salt,3639);var maySpendMp=edge;var spendMp=A(edge,16470);
/*CHARGE*/
/*ROUTE*/
return false;
}
}
static class Run {
static int checks;
static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
static Harness Scenario(Func<Harness,bool> test,uint expected,string label){Harness h=new();bool sent=test(h);Check(sent==(expected!=0)&&h.Accepted==expected&&h.Applied==(expected==0?0:1)&&h.weavesUsed==(expected==0?0:1),$"{label} expected {expected} got {h.Accepted}");Check(h.Attempts.Distinct().Count()==h.Attempts.Count,$"duplicate row {label}");return h;}
public static void Main(){
Scenario(h=>h.Slot(),25757,"full charges in actual burst must start recharge before ready Carve/new Salt");
Scenario(h=>h.Slot(charges:1),3643,"remaining charge cannot delay Carve");
Scenario(h=>h.Slot(charges:1,carve:false),3639,"remaining charge behind new Salt");
Scenario(h=>h.Slot(charges:1,carve:false,salt:false),25757,"remaining charge usable inside burst");
Scenario(h=>h.Slot(darkBurst:false),3643,"outside actual burst original order");
Scenario(h=>h.Slot(darkBurst:false,carve:false,salt:false,shadowCooldown:15),25757,"full charge retains original overcap relief");
Scenario(h=>h.Slot(charges:1,darkBurst:false,carve:false,salt:false,shadowCooldown:15),0,"bank lone charge near 2-min burst");
Scenario(h=>h.Slot(charges:1,darkBurst:false,carve:false,salt:false,shadowCooldown:90),25757,"far burst lone charge policy unchanged");
Scenario(h=>h.Slot(living:true),16472,"Living Shadow remains ahead");
Scenario(h=>h.Slot(follow:true),25755,"active Salt followup remains ahead");
Scenario(h=>h.Slot(del:true),7390,"Delirium remains ahead");
Scenario(h=>h.Slot(drain:true),25757,"first verified capped charge before shared Drain");
Scenario(h=>h.Slot(charges:1,drain:true),3641,"second charge preserves shared Drain priority");
Scenario(h=>h.Slot(charges:2,max:0),3643,"unknown maximum never grants urgency");
Scenario(h=>h.Slot(charges:2,max:1),3643,"not actual 2 charge maximum");
Scenario(h=>h.Slot(charges:3,max:2),3643,"invalid overcap reading never grants urgency");
Scenario(h=>h.Slot(charges:0,carve:false,salt:false),0,"zero observed charge is not manufactured into one");
Scenario(h=>h.Slot(charges:1,max:0,carve:false,salt:false),0,"unknown maximum cannot submit alone");
Scenario(h=>h.Slot(charges:3,max:2,carve:false,salt:false),0,"invalid overcap cannot submit alone");
Scenario(h=>h.Slot(charges:1,max:1,carve:false,salt:false),25757,"native one-charge level sync still legal");
Scenario(h=>h.Slot(level:89,carve:false,salt:false,edge:true),16470,"unlearned Shadowbringer");
Scenario(h=>h.Slot(darksideSeconds:0,carve:false,salt:false),0,"Darkside required");
Scenario(h=>h.Slot(nativeReady:false,carve:false,salt:false),0,"native readiness false");
Scenario(h=>h.Slot(weave:false),0,"no actual weave never enters submit");
Scenario(h=>h.Slot(nativeWeave:false),0,"final native weave veto does not accept");
var refused=Scenario(h=>{h.Reject=25757;return h.Slot();},3643,"native rejection yields to existing later action without duplicate");Check(refused.Attempts.Count(x=>x==25757)==1,"no second Shadowbringer attempt after rejection");
// Two legal slots where the old order spent Carve and Salt and missed a charge.
var one=Scenario(h=>h.Slot(),25757,"first slot starts full charge recharge");
Scenario(h=>h.Slot(charges:one.Accepted==25757?1:2,carve:one.Accepted!=3643),3643,"second slot preserves Carve recast; no two-charge priority steal");
Console.WriteLine($"PASS {checks} production DRK charge+weave ordering cases");
}
}
'''
# Avoid action option parameter/local name collisions while keeping source call names.
harness=harness.replace('bool drain=false,bool carve=true,bool salt=true','bool drainReady=false,bool carveReady=true,bool saltReady=true').replace('var drain=A(drain,3641);var carve=A(carve,3643);var salt=A(salt,3639);','var drain=A(drainReady,3641);var carve=A(carveReady,3643);var salt=A(saltReady,3639);').replace('drain:true','drainReady:true').replace('carve:false','carveReady:false').replace('salt:false','saltReady:false').replace('carve:one.Accepted','carveReady:one.Accepted')
for token,body in {'/*METHOD*/':method,'/*COUNT*/':count,'/*CHARGE*/':charge,'/*ROUTE*/':route}.items():
 assert harness.count(token)==1
 harness=harness.replace(token,body)
with tempfile.TemporaryDirectory(prefix='drk-shadowbringer-route-') as d:
 p=Path(d);(p/'Program.cs').write_text(harness,encoding='utf-8');(p/'Route.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>'+f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'+'</ItemGroup></Project>',encoding='utf-8');subprocess.run(['dotnet','run','--project',str(p/'Route.csproj'),'--disable-build-servers'],check=True)
