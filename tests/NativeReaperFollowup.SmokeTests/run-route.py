"""Exercise actual source-linked RPR committed finisher selector; native surfaces are mocked."""
from pathlib import Path
import os, subprocess, tempfile
root=Path(__file__).resolve().parents[2]
source=Path(os.environ.get("XAIVER_REAPER_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
start=source.index("                ActionChoice ReaperSoulFinisher(bool preview)")
end=source.index("                var perfectioEnabled",start)
method=source[start:end]
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id, ulong Target, string? Name)
{ public bool IsValid => Id!=0; }
class Harness
{
    public bool area,near,rangedEngaged,executioner;
    public float distance;
    readonly Actor actor=new();
    public class Actor { public float HitboxRadius=.5f; }
    public bool ConeReady=true, ConeMorph=true,ConeFootprint=true, FamilyEnabled=true, NativeRange=true,NativeReady=true;
    public bool SingleReady=true;
    public uint level=100;
    public bool HasGallows;
    readonly object m=new();
    ActionChoice Resolve(object m,string root,string[] expected) => Native(root,expected[0],preview:true);
    ActionChoice Morph(string root,string expected) => Native(root,expected,preview:false);
    ActionChoice Native(string root,string expected,bool preview)
    {
        if(!FamilyEnabled)return default;
        if(root=="Guillotine")
        {
            if(level<70||expected.StartsWith("Executioner")&&level<96||!ConeMorph||
              !preview&&(!ConeReady||!NativeRange||!NativeReady))return default;
            return new(expected.StartsWith("Executioner")?36972u:24384u,2,expected);
        }
        if(level<70||expected.StartsWith("Executioner")&&level<96||!SingleReady||!preview&&(!NativeRange||!NativeReady))return default;
        return new(root=="Gallows"?(expected.StartsWith("Executioner")?36971u:24383u):
            (expected.StartsWith("Executioner")?36970u:24382u),2,expected);
    }
    ActionChoice WithCurrentFootprint(ActionChoice c) =>
        c.Id is 24384 or 36972 && !ConeFootprint ? default : c;
    bool ReaperFamilyEnabled(string root,string expected) => FamilyEnabled;
    float Remaining(uint id) => id==XaiverReaperPolicy.EnhancedGallows&&HasGallows?10:0;
    XaiverEnemyArc EnemyArc()=>XaiverEnemyArc.Rear;
    ActionChoice First(params ActionChoice[] a)=>a.FirstOrDefault(x=>x.IsValid);
    /*METHOD*/
    public ActionChoice Select(bool preview=false)=>ReaperSoulFinisher(preview);
}
class Program
{
    static int checks;
    static void Need(bool pass,string name){checks++;if(!pass)throw new Exception(name);}
    static Harness H(float dist,bool area,bool engaged=true,bool executioner=false)=>new()
    {distance=dist,near=XaiverMeleeUptime.InMeleeReach(dist),area=area,rangedEngaged=engaged,executioner=executioner,HasGallows=true};
    static void Main()
    {
        foreach(bool exec in new[]{false,true})
        foreach(float d in new[]{3f,3.001f,4f,7.99f,8f})
        {
            var x=H(d,true,executioner:exec);
            Need(x.Select().Id==(exec?36972u:24384u),$"committed exact cone legal at {d}y, exec {exec}");
        }
        foreach(bool exec in new[]{false,true})
        {
            uint single=exec?36971u:24383u;
            Need(H(2,true,executioner:exec).Select().Id==(exec?36972u:24384u),"near existing cone preserved");
            Need(H(2,false,executioner:exec).Select().Id==single,"near single target unchanged");
            Need(H(3.5f,false,executioner:exec).Select().Id==single,"native committed melee edge");
            Need(!H(3.501f,false,executioner:exec).Select().IsValid,"outside actor hitbox denied");
            var edge=H(3.49f,false,executioner:exec);edge.NativeRange=false;
            Need(!edge.Select().IsValid,"native veto remains at edge");
            Need(!H(3.4f,false,false,exec).Select().IsValid,"unengaged edge denied");
            Need(!H(3.4f,false,executioner:exec).Select(preview:true).IsValid,"no speculative outer melee preview");
            Need(!H(4,false,executioner:exec).Select().IsValid,"single-target mode cannot gain outer cone");
            Need(!H(4,true,false,exec).Select().IsValid,"unengaged outer target denied");
            Need(!H(8.001f,true,executioner:exec).Select().IsValid,"beyond verified 8y denied");
            Need(!H(float.NaN,true,executioner:exec).Select().IsValid,"invalid distance denied");
            Need(!H(float.PositiveInfinity,true,executioner:exec).Select().IsValid,"infinite distance denied");
            foreach(Action<Harness> alter in new Action<Harness>[] {
                h=>h.ConeReady=false,h=>h.ConeMorph=false,h=>h.ConeFootprint=false,
                h=>h.FamilyEnabled=false,h=>h.NativeRange=false,h=>h.NativeReady=false,
                h=>h.level=exec?95u:69u})
            {
                var x=H(4,true,executioner:exec);alter(x);
                Need(!x.Select().IsValid,"outer exact native/morph/level/footprint veto remains");
            }
            var blocked=H(2,true,executioner:exec);blocked.ConeFootprint=false;
            Need(blocked.Select().Id==single,"near native cone denial falls through to original single lane");
            var preview=H(4,true,executioner:exec);preview.ConeMorph=false;
            Need(!preview.Select(preview:true).IsValid,"preview cannot fabricate transformed row");
        }
        foreach(float d in new[]{3.001f,4f,8f})
          Need(XaiverReaperPolicy.MayTryCommittedOuterCone(d,true),"actual new boundary policy");
        Console.WriteLine($"PASS {checks} source-linked RPR cone follow-up planner assertions.");
    }
}
'''.replace("/*METHOD*/",method)
with tempfile.TemporaryDirectory(prefix="reaper-followup-") as temp:
    d=Path(temp);(d/"Program.cs").write_text(program)
    (d/"Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
    subprocess.run(["dotnet","restore",str(d/"Audit.csproj"),"--source","/tmp"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet","run","--project",str(d/"Audit.csproj"),"--no-restore","-c","Release"],check=True)
