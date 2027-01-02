"""Compile actual RPR planner statements and engine policy, with explicit native observations."""
from pathlib import Path
import os, subprocess, tempfile
root=Path(__file__).resolve().parents[2]
source=Path(os.environ.get("XAIVER_REAPER_SOURCE",str(root/"src/DalamudPlugin/PvE/MeleeAutoRotation.cs"))).read_text()
start=source.index('                    bool openerBuilder =')
end=source.index('                    var holdForHarvest',start)
opening=source[start:end]
start=source.index('                    var soulFiller =',end)
end=source.index('                }\n                break;',start)
route=source[start:end]
program=r'''
using XaiverRotation.Engine;
record struct ActionChoice(uint Id=0){public bool IsValid=>Id!=0;}
class Gauge{public int Soul=70,Shroud=50;}
class Harness
{
    public bool reaperNo120,reaperSpend,designCanRefresh=true,reaperUseSoulBuilder=true,area,canStartSoul=true,canEnshroud=true,canGluttony=true,builderPressure,
        enshrouded,hasSoulFinisher,waitingForExecutioner,pendingPerfectio,holdForHarvest,bloodsown;
    public bool circleReady=true, arcaneEnabled=true, gluttonyReady=false, builderReady=true;
    public float design=20,idealHost;
    public float? circleCd, gluttonyCd=5;
    public long reaperOpenedAt=-1,now=120000;
    public string lastWeaponskill="Shadow of Death";
    public Gauge reaper=new();
    public (int Level, int Other) actor=(100,0);
    public Option reaperQuick=new();
    public ActionChoice action;
    public class Option{public bool Has(XaiverMeleeQuickOption o)=>true;}
    public bool Enabled(string s)=>s!="Arcane Circle"||arcaneEnabled;
    public bool HasBuilderCharge(string n)=>builderReady;
    public ActionChoice Around(string n)=>n=="Arcane Circle"?circleReady&&arcaneEnabled?new(1):default:canEnshroud?new(2):default;
    public ActionChoice Target(string n,params string[] t)=>n=="Gluttony"?gluttonyReady?new(3):default:new(4);
    public ActionChoice WithCurrentFootprint(ActionChoice c)=>c;
    public ActionChoice First(params ActionChoice[] c)=>c.FirstOrDefault(a=>a.IsValid);
    public ActionChoice TrueNorthFor(ActionChoice c)=>default;
    public ActionChoice ReaperSoulFinisher(bool preview)=>default;
    public float? CooldownLeft(string s)=>s=="Arcane Circle"?circleCd:gluttonyCd;
    public float Remaining(uint status)=>0;
    public ActionChoice Select()
    {
        /*OPEN*/
        /*ROUTE*/
        return action;
    }
}
class Program{
    static int checks;
    static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
    static void Main(){
        var h=new Harness();h.reaper.Soul=10;
        Need(h.Select().Id==1,"later Design refresh cannot delay native-ready Arcane");
        h.reaperOpenedAt=h.now-2000;Need(h.Select().Id!=1,"observed true opener protects builder");
        h.reaperOpenedAt=-1;h.reaper.Soul=70;Need(h.Select().Id==1,"ready Circle before new Enshroud");
        h.reaperNo120=true;Need(h.Select().Id!=1,"120 hold respected");
        h.reaperNo120=false;h.arcaneEnabled=false;Need(h.Select().Id!=1,"individual Circle off");
        h.arcaneEnabled=true;h.circleReady=false;h.circleCd=.8f;h.canEnshroud=true;Need(h.Select().Id==2,"pre-align only imminent actual cooldown");
        h.circleCd=50;h.canEnshroud=false;h.builderPressure=false;Need(!h.Select().IsValid,"existing Gluttony hold retained");
        h.builderPressure=true;Need(h.Select().Id==4,"Soul available and charge risk clears headroom");
        h.reaper.Soul=50;Need(!h.Select().IsValid,"at 50 no premature Soul spend");
        h.reaper.Soul=70;h.hasSoulFinisher=true;Need(!h.Select().IsValid,"committed finisher protected");
        h.hasSoulFinisher=false;h.waitingForExecutioner=true;Need(!h.Select().IsValid,"native executioner handoff protected");
        h.waitingForExecutioner=false;h.pendingPerfectio=true;Need(!h.Select().IsValid,"Perfectio protected");
        h.pendingPerfectio=false;h.holdForHarvest=true;Need(!h.Select().IsValid,"Harvest protected");
        for(int i=1;i<=5;i++){
            Need(XaiverReaperPolicy.ShroudWeave(i,false,false,true,true,false)==XaiverReaperWeave.Arcane,"ready Circle in legal non-owed shroud weave");
            Need(XaiverReaperPolicy.ShroudWeave(i,true,false,true,true,false)==XaiverReaperWeave.Void,"owed Void still first");
            Need(XaiverReaperPolicy.ShroudWeave(i,false,true,true,true,false)==XaiverReaperWeave.None,"reserveVoid protected");
        }
        foreach(var max in new[]{0,1,2,3})foreach(var charges in new[]{0,1,2,3})foreach(float? refill in new float?[]{null,0,5.25f,5.251f,29,float.NaN,float.PositiveInfinity}){
            bool want=max==2&&(charges==2||charges==1&&refill is >0 and <=5.25f);
            Need(XaiverReaperPolicy.BuilderChargeAtRisk(charges,max,refill,2.5f)==want,"verified charge boundary");
        }
        Need(XaiverReaperPolicy.BuilderRefillSeconds(60,55)==5,"native shared charge clock");
        Need(XaiverReaperPolicy.BuilderRefillSeconds(30,25)==5,"native one-charge clock");
        Need(XaiverReaperPolicy.BuilderRefillSeconds(60,25)==null,"inconsistent charge clock");
        Need(XaiverReaperPolicy.BuilderRefillSeconds(2.5f,1)==null,"GCD rejected");
        Need(XaiverReaperPolicy.BuilderRefillSeconds(30,float.NaN)==null,"invalid native timer rejected");
        Console.WriteLine($"PASS {checks} RPR actual planner resource/Arcane assertions");
    }
}
'''.replace("/*OPEN*/",opening).replace("/*ROUTE*/",route)
with tempfile.TemporaryDirectory(prefix="reaper-resource-") as temp:
    d=Path(temp);(d/"Program.cs").write_text(program)
    (d/"Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}" /></ItemGroup></Project>')
    subprocess.run(["dotnet","restore",str(d/"Audit.csproj"),"--source","/tmp"],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(["dotnet","run","--project",str(d/"Audit.csproj"),"--no-restore","-c","Release"],check=True)
