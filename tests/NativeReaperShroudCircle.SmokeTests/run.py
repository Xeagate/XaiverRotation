"""Actual RPR ShroudArcaneCircle plus exact policy selection against a changed target."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_MELEE_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("                ActionChoice ShroudArcaneCircle()")
b=s.index("\n\n                if (gcd)",a)
route=s[a:b]
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id=0){public bool IsValid=>Id!=0;}
class Target{public bool Live=true;}
static class XaiverPveTarget{public static bool CanDamage(Target t)=>t.Live;}
class Harness
{
 public bool reaperNo120,enshrouded=true,designCanRefresh=true,NativeReady=true,Enabled=true;
 public float design=0,arcaneActive=0;
 public Target target=new();
 float Remaining(uint id)=>arcaneActive;
 ActionChoice Around(string n)=>NativeReady&&Enabled?new(24405):default;
 /*ROUTE*/
 public ActionChoice Select()=>ShroudArcaneCircle();
}
class Program{
 static int checks;static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
 static void Main(){
  var h=new Harness();Need(h.Select().Id==24405,"native party Circle cannot be delayed by new target's missing personal Design during committed Shroud");
  foreach(bool marked in new[]{false,true})foreach(bool designEnabled in new[]{false,true})foreach(bool valid in new[]{false,true})
  foreach(bool hold in new[]{false,true})foreach(bool enabled in new[]{false,true})foreach(bool ready in new[]{false,true})foreach(bool active in new[]{false,true})foreach(bool shroud in new[]{false,true}){
    h=new(){design=marked?30:0,designCanRefresh=designEnabled,reaperNo120=hold,Enabled=enabled,NativeReady=ready,arcaneActive=active?15:0,enshrouded=shroud};h.target.Live=valid;
    Need(h.Select().IsValid==(valid&&!hold&&enabled&&ready&&!active&&shroud),"native selected target, actual 120 hold, skill enable and readiness remain required");
  }
  foreach(int stack in new[]{1,2,3,4,5}){
    Need(XaiverReaperPolicy.ShroudWeave(stack,true,false,true,true,false)==XaiverReaperWeave.Void,"owed native Void still first");
    Need(XaiverReaperPolicy.ShroudWeave(stack,false,true,true,true,false)==XaiverReaperWeave.None,"existing Void reserve untouched");
    Need(XaiverReaperPolicy.ShroudWeave(stack,false,false,true,true,false)==XaiverReaperWeave.Arcane,"legal open weave uses Circle ahead of optional Sacrificium");
  }
  Console.WriteLine($"PASS {checks} source-linked RPR Shroud Circle target and native policy boundaries.");
 }
}
'''.replace('/*ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix="rpr-circle-") as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","restore",str(d/'Audit.csproj'),"--source",str(d),"-m:1"],check=True)
 subprocess.run(["dotnet","build",str(d/'Audit.csproj'),"--no-restore","-c","Release","-m:1"],check=True)
 subprocess.run(["dotnet",str(d/'bin/Release/net10.0/Audit.dll')],check=True)
