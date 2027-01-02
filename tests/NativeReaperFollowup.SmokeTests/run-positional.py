"""Actual RPR True North late-weave selector, native readiness/charge and handoff proof."""
from pathlib import Path
import os, subprocess, tempfile
root=Path(__file__).resolve().parents[2]
source=Path(os.environ.get("XAIVER_REAPER_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
start=source.index("        ActionChoice TrueNorthFor(")
end=source.index("        ActionChoice action = default;",start)
method=source[start:end]
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id, ulong Target, string Name)
{ public bool IsValid=>Id!=0; }
enum ActionType { Action }
unsafe struct ActionManager
{
    public static bool NorthNativeReady=true, NorthNoRecastReady=true, CooldownActive=false, IncomingReady=true;
    public static uint Charges=2;
    public uint GetActionStatus(ActionType t,uint row,ulong target,bool checkRecast=true)
       => row==XaiverPositional.TrueNorthAction ? (checkRecast?NorthNativeReady:NorthNoRecastReady)?0u:1u : IncomingReady?0u:1u;
    public uint GetCurrentCharges(uint row)=>Charges;
    public bool IsRecastTimerActive(ActionType t,uint row)=>CooldownActive;
    public static void Reset(){NorthNativeReady=NorthNoRecastReady=IncomingReady=true;CooldownActive=false;Charges=2;}
}
static class Plugin
{
    public static bool UseTrueNorthForPositionals=true, Ai=true;
    public static bool BossModPositionRequested(uint job,ulong target)=>Ai;
}
unsafe class Harness
{
    public bool weave=true,near=true,EnabledNorth=true,shortGcd=false;
    public long now=1000,trueNorthPendingUntil=0;
    public int weavesUsed=0;
    public float remaining=1.0f,weaveLock=0;
    public uint job=39;
    public ulong enemy=2,Self=0xE0000000;
    public ActionManager* m;
    public XaiverEnemyArc Arc=XaiverEnemyArc.Front;
    public bool NorthMorph=true;
    void PreviewPosition(ActionChoice upcoming){}
    bool Enabled(string name)=>EnabledNorth;
    XaiverEnemyArc EnemyArc()=>Arc;
    ActionChoice Resolve(ActionManager* m,string name,string[] upgrades)=>NorthMorph?new(XaiverPositional.TrueNorthAction,0,"True North"):default;
    /*METHOD*/
    public ActionChoice Select(ActionChoice action)=>TrueNorthFor(action);
}
unsafe class Program
{
    static int checks;
    static void Need(bool pass,string name){checks++;if(!pass)throw new Exception(name);}
    static void Main()
    {
        ActionManager m=new();
        foreach(var (row,name,wrong,correct) in new (uint,string,XaiverEnemyArc,XaiverEnemyArc)[]{
            (36971,"Executioner's Gallows",XaiverEnemyArc.Flank,XaiverEnemyArc.Rear),
            (36970,"Executioner's Gibbet",XaiverEnemyArc.Rear,XaiverEnemyArc.Flank),
            (24383,"Gallows",XaiverEnemyArc.Flank,XaiverEnemyArc.Rear),
            (24382,"Gibbet",XaiverEnemyArc.Rear,XaiverEnemyArc.Flank)})
        {
            ActionManager.Reset();Plugin.Ai=true;Plugin.UseTrueNorthForPositionals=true;
            var next=new ActionChoice(row,2,name); var h=new Harness{m=&m,Arc=wrong};
            Need(h.Select(next).Id==XaiverPositional.TrueNorthAction&&h.Select(next).Target==h.Self,"RPR AI movement on + late exact positional -> legal True North");
            h.remaining=1.21f;Need(!h.Select(next).IsValid,"AI movement owns earlier weave");
            h.remaining=1.0f;Plugin.Ai=false;Need(h.Select(next).IsValid,"AI off retains legal True North");
            Plugin.Ai=true;h.Arc=correct;Need(!h.Select(next).IsValid,"aligned no North");
            h.Arc=XaiverEnemyArc.Any;Need(!h.Select(next).IsValid,"already immune/True North no duplicate");
            h.Arc=wrong;ActionManager.IncomingReady=false;Need(!h.Select(next).IsValid,"next exact native veto cannot authorize North");
            ActionManager.IncomingReady=true;ActionManager.NorthNativeReady=false;ActionManager.Charges=0;Need(!h.Select(next).IsValid,"no native charge");
            ActionManager.Charges=1;ActionManager.CooldownActive=true;Need(h.Select(next).IsValid,"confirmed spare charge follows existing fallback");
            ActionManager.NorthNoRecastReady=false;Need(!h.Select(next).IsValid,"native no-recast readiness veto");
            ActionManager.Reset();h.trueNorthPendingUntil=1500;Need(!h.Select(next).IsValid,"accepted North pending no duplicate");
            h.trueNorthPendingUntil=0;h.weave=false;Need(!h.Select(next).IsValid,"no GCD-ready clipping");
            h.weave=true;h.near=false;Need(!h.Select(next).IsValid,"outside original melee no North");
            h.near=true;h.NorthMorph=false;Need(!h.Select(next).IsValid,"wrong exact North row");
            h.NorthMorph=true;Plugin.UseTrueNorthForPositionals=false;Need(!h.Select(next).IsValid,"explicit switch off");
        }
        Need(XaiverReaperPolicy.WithinPositionalHandoff(true,2499,2500),"same target handoff");
        Need(XaiverReaperPolicy.WithinPositionalHandoff(true,2599,2500),"bounded settling margin");
        Need(!XaiverReaperPolicy.WithinPositionalHandoff(true,2600,2500),"expired window cannot restart movement wait");
        Need(!XaiverReaperPolicy.WithinPositionalHandoff(false,1000,2500),"target change cannot inherit wait");
        Need(!XaiverReaperPolicy.WithinPositionalHandoff(true,1000,0),"unverified GCD clock cannot stall");
        Console.WriteLine($"PASS {checks} source-linked RPR True North and positional handoff assertions.");
    }
}
'''.replace("/*METHOD*/",method)
# Final original GCD path must use the proof and not send North after a ready GCD.
if "XAIVER_REAPER_SOURCE" not in os.environ:
    final=source.split("var stillWaiting = now >= trueNorthPendingUntil",1)[1].split("// Jump-style attacks",1)[0]
    assert "XaiverReaperPolicy.WithinPositionalHandoff(enemy == lastPositionForecastTarget" in final
    assert "job is not (20 or 22 or 34 or 39) && XaiverBossModPositionalPolicy.UseTrueNorthFallback" in final
with tempfile.TemporaryDirectory(prefix="reaper-north-") as temp:
    d=Path(temp);(d/"Program.cs").write_text(program)
    (d/"Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
    subprocess.run(["dotnet","restore",str(d/"Audit.csproj"),"--source","/tmp"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet","run","--project",str(d/"Audit.csproj"),"--no-restore","-c","Release"],check=True)
