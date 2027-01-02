"""Exercise the production GNB Double Down route and real 60s member gate."""
from pathlib import Path
import subprocess
import tempfile
root=Path(__file__).resolve().parents[2]
source=(root/'src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
block=source.split('case XaiverTankJob.Gunbreaker:',1)[1].split('        if (gauge < 0',1)[0]
start=block.index('                var noMercyEnabled =')
noMercy=block[start:block.index('                var noMercyCooldown',start)]
anchor='Submit(m, choices.GetValueOrDefault(XaiverTankIntent.DoubleDown))'
end=block.index('return;',block.index(anchor))+len('return;')
start=block.rindex('                if (gcd',0,end)
if '                var independentDoubleDown' in block[:start]:start=block.rindex('                var independentDoubleDown',0,start)
route=block[start:end].replace('return;','return selected;')
harness=r'''
using XaiverRotation.Engine;
record struct ResolvedAction(uint Id) { public bool IsValid=>Id!=0; }
record Gun(int AmmoComboStep);
unsafe struct ActionManager {}
static class Plugin{
 public static bool Master,Timeline,NoMercySelected,DoubleDownSelected;public static uint Level=100;
 public static bool AllowsSkill(uint row){
  var permitted=new Dictionary<uint,HashSet<uint>>{{37,new()}};
  if(NoMercySelected)permitted[37].Add(16138);
  if(DoubleDownSelected)permitted[37].Add(25760);
  return (row!=16138||NoMercySelected)&&(row!=25760||DoubleDownSelected)&&
   XaiverSixtySecondBurst.MemberGate(37,Level,row,Master,Timeline,permitted);
 }
}
unsafe class Harness{
 Dictionary<string,uint> rows=new();
 uint selected;bool ready;
 const ulong Self=0xE0000000;
 bool WaitGunbreakerSpecialGcd(string name,uint row,int level,ulong target,bool prioritySurvives=true,bool independentDoubleDown=false)=>false;
 ResolvedAction Resolve(ActionManager* m,string key,string[] upgrades)=>rows.TryGetValue(key,out var row)&&Plugin.AllowsSkill(row)?new(row):default;
 bool Submit(ActionManager* m,ResolvedAction action){if(!ready||!action.IsValid)return false;selected=action.Id;return true;}
 public uint Test(bool master=true,bool noMercy=true,bool dd=true,bool burst=false,int gauge=2,int step=0,bool gcd=true,bool legalReady=true,bool levelLearned=true,bool knownNoMercy=true,bool knownDoubleDown=true,bool timeline=false){
  Plugin.Master=master;Plugin.Timeline=timeline;Plugin.NoMercySelected=noMercy;Plugin.DoubleDownSelected=dd;Plugin.Level=levelLearned?100u:89u;
  rows.Clear();if(knownNoMercy)rows["No Mercy"]=16138;if(knownDoubleDown)rows["Double Down"]=25760;
  var gun=new Gun(step);ActionManager manager=default;var m=&manager;selected=0;ready=legalReady;
  /*NO_MERCY*/
  var choices=new Dictionary<XaiverTankIntent,ResolvedAction>();
  if(levelLearned&&knownDoubleDown&&legalReady&&Plugin.AllowsSkill(25760))choices[XaiverTankIntent.DoubleDown]=new(25760);
  /*ROUTE*/
  var state=new XaiverTankCombatState(XaiverTankJob.Gunbreaker,true,true,false,gcd,false,burst,gauge,6,10000,0,false,false,false,false);
  var plan=XaiverTankRotation.Evaluate(state,choices.Keys.ToHashSet());
  if(plan.Gcd==XaiverTankIntent.DoubleDown&&Submit(m,choices[plan.Gcd]))return selected;
  return 0;
 }
}
static class Run{
 static int count,failed;
 public static void Main(){
 var h=new Harness();
 void C(uint expected,uint actual,string label){count++;if(expected!=actual){failed++;Console.WriteLine($"FAIL {label}: expected {expected}, got {actual}");}}
 C(25760,h.Test(master:false,noMercy:false),"explicit standalone DD with master off and No Mercy suppressed");
 C(25760,h.Test(master:true,noMercy:false),"individually disabled No Mercy, DD independently enabled");
 C(0,h.Test(master:false,noMercy:true),"standalone No Mercy still enabled: keep alignment");
 C(0,h.Test(master:true,noMercy:true),"ordinary enabled No Mercy, waiting for its actual buff");
 C(25760,h.Test(burst:true),"actual normal burst unchanged");
 C(25760,h.Test(master:false,noMercy:true,burst:true),"already observed eligible burst");
 C(0,h.Test(master:false,noMercy:false,dd:false),"individual DD disabled");
 C(0,h.Test(master:false,noMercy:false,timeline:true),"timeline master gate suppresses standalone");
 C(0,h.Test(master:false,noMercy:false,gauge:1),"needs two cartridges");
 C(0,h.Test(master:false,noMercy:false,gauge:0),"no cartridges");
 C(0,h.Test(master:false,noMercy:false,step:1),"committed Gnashing chain");
 C(0,h.Test(master:false,noMercy:false,step:3),"committed Reign chain");
 C(0,h.Test(master:false,noMercy:false,gcd:false),"no GCD slot");
 C(0,h.Test(master:false,noMercy:false,legalReady:false),"native readiness/range candidate rejected");
 C(0,h.Test(master:false,noMercy:false,levelLearned:false),"unlearned row");
 C(0,h.Test(master:false,noMercy:false,knownNoMercy:false),"missing No Mercy identity is not intentional suppression");
 C(0,h.Test(master:false,noMercy:false,knownDoubleDown:false),"missing Double Down row");
 Console.WriteLine($"GNB standalone Double Down {count-failed}/{count}");if(failed!=0)Environment.Exit(1);
 }
}
'''
for token,body in {'/*NO_MERCY*/':noMercy,'/*ROUTE*/':route}.items():
 assert harness.count(token)==1
 harness=harness.replace(token,body)
with tempfile.TemporaryDirectory(prefix='gnb-standalone-dd-') as d:
 p=Path(d);(p/'Program.cs').write_text(harness);(p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>'+f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'+'</ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Test.csproj'),'--disable-build-servers'],check=True)
