"""Compile exact RPR priority/handoff block to exercise the existing speculative GCD decision."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
src=Path(os.environ.get("XAIVER_REAPER_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
a=src.index('                    var perfectio = !hasSoulFinisher')
b=src.index('                    ActionChoice OrdinaryReaperCombo()',a)
route=src[a:b].replace('m->','m.')
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id=0,string? Name=null){public bool IsValid=>Id!=0;}
class Native(Harness h)
{public uint GetActionStatus(ActionType type,uint id,ulong target,bool recast)=>h.NativeBlocked?1u:0u;}
enum ActionType{Action}
static class XaiverOffensiveAoeGuard
{
    public static bool Footprint=true;
    public static bool CandidateAllowed(uint id)=>Footprint;
    public static ulong ResolveTarget(uint id,ulong enemy)=>enemy;
}
static class XaiverNativeHostileRange
{
    public static bool Range=true;
    public static bool Allows(uint id,ulong target)=>Range&&target!=0;
}
class Gauge{public int Shroud;}
class Harness
{
    public bool hasSoulFinisher,pendingPerfectio=true,pendingOcculta,ordinaryEarly=true,perfectioReady=false,
        sacrifice,bloodsown,NativeBlocked,exactMorph=true,wrongRow,enabled=true,designReady=true;
    public float idealHost,design=20,distance=2,parata=10,arcane;
    public ulong enemy=5;
    public Gauge reaper=new();
    public ActionChoice action;
    public bool Reserved;
    public ActionChoice refresh=>designReady?new(24378,"Shadow of Death"):default;
    ActionChoice Morph(string root,string result)=>perfectioReady&&enabled&&exactMorph?new(36973,"Perfectio"):default;
    ActionChoice Resolve(Native m,string root,string[] names)=>enabled&&exactMorph
        ?new(wrongRow?37800u:36973u,"Perfectio"):default;
    ActionChoice Target(string action)=>new(24385,action);
    float Remaining(uint id)=>arcane;
    ActionChoice First(params ActionChoice[] a)=>a.FirstOrDefault(c=>c.IsValid);
    public void Select()
    {
        var m=new Native(this);
        Reserved=true;
        /*ROUTE*/
        Reserved=false;
        // The actual subsequent ordinary builder/combo path when candidate is absent.
        if(!action.IsValid) action=new(24373,"Slice");
    }
}
class Program
{
    static int checks;
    static void Need(bool pass,string why){checks++;if(!pass)throw new Exception(why);}
    static void Main(){
        var h=new Harness();h.Select();
        Need(h.Reserved&&!h.action.IsValid,"exact pending Perfectio cannot be overwritten by early ordinary combo");
        h=new Harness{ordinaryEarly=false,perfectioReady=true};h.Select();
        Need(!h.Reserved&&h.action.Id==36973,"native true-ready sends unchanged exact follow-up");
        h=new Harness{design=1};h.Select();
        Need(!h.Reserved&&h.action.Id==24378,"ordinary nonexpiring Perfectio doesn't steal needed Design");
        h=new Harness{design=1,parata=2};h.Select();
        Need(h.Reserved,"expiring Perfectio retains original priority over refresh");
        h=new Harness{design=1,arcane=10};h.Select();Need(h.Reserved,"active Arcane retains original priority");
        foreach(var variant in new Action<Harness>[] {
            x=>x.pendingPerfectio=false,x=>x.hasSoulFinisher=true,x=>x.enabled=false,x=>x.exactMorph=false,
            x=>x.wrongRow=true,x=>x.NativeBlocked=true,x=>x.ordinaryEarly=false,x=>x.enemy=0})
        {
            h=new();variant(h);h.Select();
            Need(!h.Reserved&&h.action.Id==24373,"unavailable/disabled/unowned morph doesn't idle ordinary GCD");
        }
        h=new();XaiverOffensiveAoeGuard.Footprint=false;h.Select();
        Need(!h.Reserved&&h.action.Id==24373,"native footprint veto unchanged");XaiverOffensiveAoeGuard.Footprint=true;
        h=new();XaiverNativeHostileRange.Range=false;h.Select();
        Need(!h.Reserved&&h.action.Id==24373,"native range/LOS veto unchanged");XaiverNativeHostileRange.Range=true;
        h=new(){design=1,designReady=false};h.Select();
        Need(h.Reserved,"unavailable Design doesn't steal otherwise selected pending Perfectio");
        h=new(){perfectioReady=true};h.Select();
        Need(!h.Reserved&&h.action.Id==36973,"already accepted queue candidate not prevented");
        Console.WriteLine($"PASS {checks} source-linked RPR Perfectio early handoff cases.");
    }
}
'''.replace('/*ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix='reaper-perfectio-') as temp:
    d=Path(temp);(d/'Program.cs').write_text(program)
    (d/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
    subprocess.run(["dotnet","restore",str(d/"Audit.csproj"),"--source","/tmp","-m:1"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet","build",str(d/"Audit.csproj"),"--no-restore","-c","Release","-m:1"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet",str(d/"bin/Release/net10.0/Audit.dll")],check=True)
