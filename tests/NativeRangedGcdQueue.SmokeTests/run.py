from pathlib import Path
import tempfile, subprocess, sys
root=Path(__file__).resolve().parents[2]
args=sys.argv[2:]
if '--baseline-root' in args:
    at=args.index('--baseline-root');root=Path(args[at+1]).resolve();args[at:at+2]=[]
src=(root/'src/DalamudPlugin/PvE/RangedLivePreview.cs').read_text()
def section(a,b,s=src):
    start=s.index(a);return s[start:s.index(b,start)]
def statements(job):
    s=section(f'private unsafe void Read{job}(', 'private unsafe void ReadDancer(' if job=='Bard' else 'private Dictionary<string, uint> Catalog')
    # Retain exact ordering of candidate sample and shared window, actual ordinary/proc choices.
    lines=s.splitlines()
    if job=='Bard':
        keys=('Add(XaiverBardAction.SingleFiller','Add(XaiverBardAction.SingleProc','var (gcd, weave, remaining, shortGcd) = GetWindow')
    else:
        # use source calls with combo continuation and observed proc order.
        keys=('Add(XaiverDancerAction.SingleCombo','Add(XaiverDancerAction.SingleProc','if (allowStandard)','                Add(XaiverDancerAction.StandardStep','var (gcd, weave, remaining, shortGcd) = GetWindow')
    result=[]
    for i,l in enumerate(lines):
        if any(k in l for k in keys):
            if 'SingleCombo' in l: result.extend([l,lines[i+1]])
            elif 'SingleProc' in l and 'Dancer' in l:
                if 'Reverse Cascade",' in l and 'Fountainfall"' in l: result.append('if (proc) '+l.strip())
            elif 'if (allowStandard)' in l: pass
            elif 'StandardStep' in l: result.append('if (danceReady) '+l.strip())
            else: result.append(l)
    return '\n'.join(result)
h=(Path(__file__).parent/'Route.cs.template').read_text()
queue=(root/'src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text()
h=h.replace('/*SCOPE_CASES*/',(Path(__file__).parent/'ScopeCases.cs.template').read_text() if 'MatchesScope' in queue and 'RangedSelectionReady' in queue else '')
h=h.replace('/*SEQUENCE_CASES*/',(Path(__file__).parent/'SequenceCases.cs.template').read_text())
h=h.replace('/*BARD*/',statements('Bard')).replace('/*DANCER*/',statements('Dancer'))
h=h.replace('/*ACTUAL_READY*/',section('private static unsafe uint Resolve(','internal static unsafe bool ExactTechnicalPreparationReady('))
dance=section('        if (gauge.IsDancing)','        var (gcd, weave, remaining, shortGcd) = GetWindow' if 'GetWindow(manager, actions, "Cascade");\n        var labels' in src else '        var labels = new Dictionary<XaiverDancerAction, Candidate>();')
# Same native dance branch, replace only method's void returns with its captured output.
h=h.replace('/*ACTUAL_DANCE*/',dance.replace('return;','return selected;'))
h=h.replace('/*ACTUAL_DANCE_HELPERS*/',section('private static unsafe Candidate? FindVerifiedStep(', 'internal void ResetActions()'))
h=h.replace('/*ACTUAL_WINDOW*/',section('private static unsafe (bool Gcd, bool Weave, float Remaining, bool Short) GetWindow(', 'private static unsafe Candidate? FindVerifiedStep('))
stubs=(root/'tests/NativeSharedQueueAudit.SmokeTests/Stubs.cs').read_text()
stubs=stubs.replace('internal static class XaiverTeachingForecast {public static bool Active;}','')
stubs=stubs.replace('public struct ComboState { public float Timer; }','public struct ComboState { public float Timer; public uint Action; }')
stubs=stubs.replace('public uint GetActionStatus(ActionType t,uint row,ulong target,bool checkRecastActive=true){','public static HashSet<uint> Unready=new(); public uint GetActionStatus(ActionType t,uint row,ulong target,bool checkRecastActive=true){if(Unready.Contains(row))return 7;')
stubs=stubs.replace('internal static class XaiverLiveDiagnostics{','internal static class XaiverOffensiveAoeGuard{public static bool CandidateAllowed(uint row)=>true;public static ulong ResolveTarget(uint row,ulong target)=>target;} internal static class XaiverLiveDiagnostics{public static void Candidate(XaiverDecisionReason reason,uint row,uint status){}')
with tempfile.TemporaryDirectory(prefix='ranged-shared-audit-') as d:
    p=Path(d);p.joinpath('Program.cs').write_text(h);p.joinpath('Stubs.cs').write_text(stubs)
    link=['XaiverOrdinaryGcdQueue.cs','XaiverTankRuntimeDiagnostics.cs','XaiverDrkNativeGcdQueue.cs','XaiverMachinistToolChargeNative.cs']
    srcs=''.join(f'<Compile Include="{root}/src/DalamudPlugin/PvE/{n}" />' for n in link)
    srcs+=f'<Compile Include="{root}/src/DalamudPlugin/XaiverTeachingForecast.cs" />'
    p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks><Nullable>enable</Nullable></PropertyGroup><ItemGroup>{srcs}<ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj" /></ItemGroup></Project>')
    subprocess.run([sys.argv[1],'run','--project',str(p/'Audit.csproj'),'-c','Release','--',str(Path(__file__).parent/'fixture.tsv'),*args],check=True)
