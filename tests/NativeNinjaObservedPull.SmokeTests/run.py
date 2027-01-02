"""Exercise exact live activation block and downstream opening delay calculation."""
from pathlib import Path
import os, subprocess, tempfile
root=Path(__file__).resolve().parents[2]
s=Path(os.environ.get("XAIVER_NINJA_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=s.index("        if (started && activation.Job == 30)")
b=s.index("        if (started && activation.Job == 34)",a)
activation=s[a:b]
a=s.index("                var teamOpeningDelay =")
b=s.index("                ActionChoice NinjaComboFinisher",a)
delays=s[a:b]
program=r'''
using XaiverRotation.Engine;
record struct Activation(uint Job,bool Resuming,bool ObservedPull,long EncounterStartedAt);
record struct PhantomOpening(bool Ready);
class Harness
{
    long ninjaOpenedAt=-1;
    PhantomOpening ninjaPhantomOpening;
    public bool Phantom=>ninjaPhantomOpening.Ready;
    public void Start(Activation activation,bool started)
    {
/*ACTIVATION*/
    }
    public (bool Team,bool Strike,bool Overlap) Delays(long now,bool opener)
    {
/*DELAYS*/
        return (teamOpeningDelay,strikeOpeningDelay,openingOverlap);
    }
}
class Program
{
    static int checks;
    static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
    static void Main()
    {
        // CombatAutoRotation can set encounterStartedAt when it first sees combat,
        // even if the plugin was enabled during existing combat.
        var mid=new Harness();mid.Start(new(30,false,false,1000),true);
        Need(mid.Delays(1000,true)==(false,false,false),"mid-combat plugin enable cannot masquerade as an observed pull");
        for(int elapsed=0;elapsed<=10000;elapsed+=100)
        foreach(bool observed in new[]{false,true})
        foreach(bool resuming in new[]{false,true})
        foreach(bool opener in new[]{false,true})
        foreach(long startedAt in new[]{-1L,1000L})
        {
            var h=new Harness();h.Start(new(30,resuming,observed,startedAt),true);
            bool valid=observed&&!resuming&&startedAt>=0;
            var got=h.Delays(1000+elapsed,opener);
            Need(got==(valid&&opener&&elapsed<5000,valid&&opener&&elapsed<6000,valid&&opener&&elapsed<8500),
                $"exact observed-pull flags and boundaries {observed}/{resuming}/{opener}/{startedAt}/{elapsed}");
            Need(h.Phantom==valid,"existing Phantom opening contract unchanged");
        }
        var unrelated=new Harness();unrelated.Start(new(20,false,true,1000),true);
        Need(unrelated.Delays(1000,true)==(false,false,false),"unrelated job leaves Ninja inactive");
        var failed=new Harness();failed.Start(new(30,false,true,1000),false);
        Need(failed.Delays(1000,true)==(false,false,false),"failed start cannot arm opening");
        var future=new Harness();future.Start(new(30,false,true,1000),true);
        Need(future.Delays(999,true)==(false,false,false),"future native clock does not arm opening");
        Console.WriteLine($"PASS {checks} exact NIN activation, Phantom and burst delay cases.");
    }
}
'''.replace("/*ACTIVATION*/",activation).replace("/*DELAYS*/",delays)
with tempfile.TemporaryDirectory(prefix="ninja-pull-") as temp:
    d=Path(temp);(d/"Program.cs").write_text(program)
    (d/"Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
    subprocess.run(["dotnet","restore",str(d/"Audit.csproj"),"--source","/tmp","-m:1"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet","build",str(d/"Audit.csproj"),"--no-restore","-c","Release","-m:1"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet",str(d/"bin/Release/net10.0/Audit.dll")],check=True)
