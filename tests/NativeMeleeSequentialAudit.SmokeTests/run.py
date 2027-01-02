"""Actual Dragoon next-GCD and Samurai Meikyo priority selectors with successive native samples."""
from pathlib import Path
import subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
a=s.index('                var started = Prev("True Thrust", "Raiden Thrust");');b=s.index('                if (gcd)\n                    action = nextDragoonGcd;',a);drg=s[a:b]
a=s.index('                    ActionChoice SamuraiSingleMeikyo()');b=s.index('                    var ogi = To(',a);sam=s[a:b]
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id=0,string? Name=null){public bool IsValid=>Id!=0;}
class Drg {
 public bool area,dragoonArea,dragoonBlossom,dragoonStraight,powerRoute=true,blocked;public string? Previous;public string firstName="True Thrust";
 public ActionChoice verifiedDragoon,dragoonFinisher;
 bool Prev(params string[] names)=>names.Contains(Previous);
 ActionChoice DragoonAction(string name,params string[] alternatives)=>blocked?default:new(1,name);
 ActionChoice First(params ActionChoice[] actions)=>actions.FirstOrDefault(x=>x.IsValid);
 public ActionChoice Select(){/*DRG*/ return nextDragoonGcd;}
}
class Sam {
 public (int Level,int unused) actor=(100,0);public (bool HasGetsu,bool HasKa,bool HasSetsu) sam;public float fugetsu,fuka;
 public HashSet<string> Denied=[];public XaiverEnemyArc side=XaiverEnemyArc.Rear;
 XaiverEnemyArc EnemyArc()=>side;ActionChoice To(string name)=>Denied.Contains(name)?default:new(1,name);
 public ActionChoice Select(){/*SAM*/ return SamuraiSingleMeikyo();}
 public void Accept(string? name){if(name=="Gekko"){sam.HasGetsu=true;fugetsu=30;}if(name=="Kasha"){sam.HasKa=true;fuka=30;}if(name=="Yukikaze")sam.HasSetsu=true;}
}
class Program{
 static int checks;static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
 static void Main(){
  // The native positional reader's exact source/rows are covered independently
  // by NativeDrgPositionalQueue and NativeDrgManualDrakesbane. Here its actual
  // observed output is carried across accepted GCD phases into the actual final selector.
  var d=new Drg();
  Need(d.Select().Name=="True Thrust","opener starter");d.Previous="True Thrust";
  Need(d.Select().Name=="Disembowel","power-before-damage route");d.Previous="Disembowel";
  d.verifiedDragoon=new(88,"Chaos Thrust");Need(d.Select().Name=="Chaos Thrust","native buff combo exact finisher");d.Previous="Chaos Thrust";
  d.verifiedDragoon=new(3556,"Wheeling Thrust");Need(d.Select().Name=="Wheeling Thrust","native positional continuing");d.Previous="Wheeling Thrust";
  d.verifiedDragoon=default;d.dragoonFinisher=new(36952,"Drakesbane");Need(d.Select().Name=="Drakesbane","exact committed finisher before starter");d.Previous="Drakesbane";
  d.dragoonFinisher=default;d.firstName="Raiden Thrust";d.powerRoute=false;Need(d.Select().Name=="Raiden Thrust","ordinary route after receipt");d.Previous="Raiden Thrust";
  Need(d.Select().Name=="Vorpal Thrust","power established damage route");d.Previous="Vorpal Thrust";
  Need(d.Select().Name=="Full Thrust","damage route exact continuation");d.Previous="Full Thrust";
  d.verifiedDragoon=new(3554,"Fang and Claw");Need(d.Select().Name=="Fang and Claw","native damage positional");d.Previous="Fang and Claw";
  d.verifiedDragoon=default;d.dragoonFinisher=new(36952,"Drakesbane");Need(d.Select().Name=="Drakesbane","second committed finisher");
  var a=new Drg{area=true,dragoonArea=true};Need(a.Select().Name=="Doom Spike","group starter");a.Previous="Doom Spike";Need(a.Select().Name=="Sonic Thrust","group second");a.Previous="Sonic Thrust";Need(a.Select().Name=="Coerthan Torment","group third");
  // The actual SAM chooser calls the production level/Sen/position policy and
  // uses only native-admitted choices, with a refreshed accepted Sen mask every step.
  foreach(var side in new[]{XaiverEnemyArc.Rear,XaiverEnemyArc.Flank,XaiverEnemyArc.Unknown}){
   var h=new Sam{side=side};var seen=new List<string>();for(int i=0;i<3;i++){var choice=h.Select();Need(choice.IsValid&&choice.Name is not null&&!seen.Contains(choice.Name),"each accepted Meikyo produces distinct Sen");seen.Add(choice.Name!);h.Accept(choice.Name);}
   Need(seen.Take(2).ToHashSet().SetEquals(new[]{"Gekko","Kasha"})&&seen[2]=="Yukikaze","Gekko/Kasha before third required snow Sen");
   Need(!h.Select().IsValid,"all three Sen held do not overwrite a Sen");
  }
  var denied=new Sam();denied.Denied.Add("Gekko");Need(denied.Select().Name=="Kasha","native unavailable Gekko allows Kasha");
  denied.Accept("Kasha");Need(denied.Select().Name=="Yukikaze","legitimate remaining Sen when preferred row denied");
  var sync=new Sam{actor=(49,0)};Need(!sync.Select().IsValid,"level sync unlearned Meikyo does not select a high-level finisher");
  Console.WriteLine($"Actual DRG/SAM accepted sequence planner assertions {checks}/{checks}. Native readers/admission separately verified; no live game.");
 }
}
'''.replace('/*DRG*/',drg).replace('/*SAM*/',sam)
with tempfile.TemporaryDirectory(prefix='melee-accepted-seq-') as temp:
 d=Path(temp);(d/'Program.cs').write_text(program);(d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root/"src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
 subprocess.run(['dotnet','restore',str(d/'Audit.csproj'),'--source',str(d),'-m:1'],check=True)
 subprocess.run(['dotnet','build',str(d/'Audit.csproj'),'--no-restore','-c','Release','-m:1'],check=True)
 subprocess.run(['dotnet',str(d/'bin/Release/net10.0/Audit.dll')],check=True)
