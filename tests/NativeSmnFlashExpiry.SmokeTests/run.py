from pathlib import Path
import tempfile,subprocess,sys
here=Path(__file__).resolve().parent
root=here.parents[1]
args=sys.argv[2:]
if '--baseline-root' in args:
    i=args.index('--baseline-root');root=Path(args[i+1]).resolve();del args[i:i+2]
s=(root/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
def section(a,b):
    start=s.index(a);return s[start:s.index(b,start)]
# Extend the previously source-linked SMN route harness only for explicit
# legal weave states, using the same actual case, native readiness and sender.
h=(root/'tests/NativeSharedQueueAudit.SmokeTests/SmnRoute.cs.template').read_text()
h=h[:h.index(' static void Main(string[] args)')]+(here/'Main.cs.template').read_text()
def replace(a,b):
    global h
    assert a in h,a
    h=h.replace(a,b,1)
replace(' public static bool Early;', ' public static bool Early, FlashReady, FlowReady, EnkindleReady, AstralReady;')
replace('if(row==Blocked&&Blocked!=0)return 1;', '''if(row==Blocked&&Blocked!=0)return 1;
  if(row==36991)return FlashReady?0u:1u;
  if(row is 36990 or 181 or 16508 or 16510)return FlowReady?0u:1u;
  if(row==7429)return EnkindleReady?0u:1u;
  if(row==3582)return AstralReady?0u:1u;''')
searingLight='' if '{"Searing Light",25801}' in h else '{"Searing Light",25801},'
replace('{"Precious Brilliance",25884}', '{"Searing Flash",36991},'+searingLight+'{"Necrotize",36990},{"Fester",181},{"Energy Drain",16508},{"Energy Siphon",16510},{"Deathflare",3582},{"Enkindle Bahamut",7429},{"Precious Brilliance",25884}')
signature='uint badShapeRow=0,float? searingReadyCd=null' if 'float? searingReadyCd=null' in h else 'uint badShapeRow=0'
replace(signature+'){',signature+',bool flashReady=false,bool flowReady=false,bool flowStacks=false,float partySeconds=0,bool enkindleReady=false,bool astralReady=false,float weaveRemaining=1){')
replace('area=aoe;ActionManager.GemArea=', 'ActionManager.FlashReady=flashReady;ActionManager.FlowReady=flowReady;ActionManager.EnkindleReady=enkindleReady;ActionManager.AstralReady=astralReady;area=aoe;ActionManager.GemArea=')
replace('new SMNGauge{AttunementCount=', 'new SMNGauge{HasAetherflowStacks=flowStacks,AttunementCount=')
replace('if(duplicate)actor.StatusList.Add', 'if(partySeconds>0)actor.StatusList.Add(new Status{StatusId=141,SourceId=400,RemainingTime=partySeconds});if(duplicate)actor.StatusList.Add')
replace('float remaining=weave?1:0','float remaining=weave?weaveRemaining:0')
if 'float? EnabledRecast(string action)=>action=="Searing Light"?searingReadyCd:null;' in h:
    replace('float? EnabledRecast(string action)=>action=="Searing Light"?searingReadyCd:null;', 'float? EnabledRecast(string action)=>action=="Searing Light"?(searingReadyCd??90):action=="Energy Drain"||action=="Energy Siphon"?30:null;')
else:
    replace('float? EnabledRecast(string action)=>null;', 'float? EnabledRecast(string action)=>action=="Searing Light"?90:action=="Energy Drain"||action=="Energy Siphon"?30:null;')
h=h.replace('/*ACTUAL_CASE*/',section('case 27:\n','case 35:').replace('return;','return 0;'))
h=h.replace('/*ACTUAL_OWN*/',section('float OwnTime(uint status)','bool IsAdjusted(string root'))
h=h.replace('/*ACTUAL_ROOT*/',section('var singleRoot = job == 27','var referenceName = job == 35'))
h=h.replace('/*ACTUAL_FINAL*/',section('if (smnQuestRuinFallback && choice.Row == 172','if (!choice.Valid || !Plugin.AllowsSkill(choice.Row)').replace('return;','return 0;'))
h=h.replace('/*ACTUAL_HELPERS*/',section('private unsafe bool SummonerQuestFallback','private readonly record struct Spell'))
with tempfile.TemporaryDirectory(prefix='smn-flash-audit-') as d:
    p=Path(d);p.joinpath('Program.cs').write_text(h)
    p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj" /></ItemGroup></Project>')
    subprocess.run([sys.argv[1],'run','--project',str(p/'Audit.csproj'),'-c','Release','--',*args],check=True)
