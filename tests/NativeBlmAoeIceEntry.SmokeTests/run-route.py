"""Compile the actual CasterAutoRotation group weave branch, second preflight and receipt handlers."""
from pathlib import Path
import tempfile, subprocess
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
def section(a,b):
    start=s.index(a)
    return s[start:s.index(b,start)]
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text()
h=h.replace('/*ACTUAL_HELPER*/',section('        var blackAoeIceScope=default','        // Item dispatch is a separate'))
h=h.replace('/*ACTUAL_OBSERVATION*/',section('                blackAoeIceScope=new','                firestarterScope=new').replace('return;','return (0,true);').replace('Plugin.ClientState.TerritoryType','100').replace('Plugin.DutyState.ContentFinderCondition.RowId','10'))
h=h.replace('/*ACTUAL_WEAVE*/',section('                else choice = First(!lowBlackStarved && black.InAstralFire','                Spell BlackMovementInstant()').replace('else choice','choice',1))
h=h.replace('/*ACTUAL_FINAL*/',section('        if (job==25 && choice.Row==XaiverBlackMageAoeIceEntry.Transpose','        if (job==25 && choice.Row==XaiverBlackMageAf1.FireIII').replace('return;','return (0,true);'))
h=h.replace('/*ACTUAL_REJECTED*/',section('            if(job==25 && blackAoeIceTranspose && choice.Row==XaiverBlackMageAoeIceEntry.Transpose)','            if (job == 35 && choice.Row'))
h=h.replace('/*ACTUAL_ACCEPTED*/',section('\n        if(job==25 && blackAoeIceTranspose && choice.Row==XaiverBlackMageAoeIceEntry.Transpose)','\n        if(job==25)blackFirestarter.Accepted'))
assert s.index('blackAoeIceEntry.Accepted(blackAoeIceScope') > s.index('else if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction')
native=root/'src/DalamudPlugin/PvE/XaiverBlackMageAoeIceEntry.cs'
stubs=root/'tests/NativeBlmAf1.SmokeTests/Stubs.cs'
local_rows=root/'src/DalamudPlugin/XaiverLocalActionRows.cs'
policy=root/'src/RotationEngine/RotationEngine.csproj'
with tempfile.TemporaryDirectory(prefix='blm-aoe-ice-route-') as d:
    p=Path(d)
    p.joinpath('Program.cs').write_text(h)
    paths=''.join(f'<Compile Include="{f}"/>' for f in [native,stubs,local_rows])
    p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>{paths}<ProjectReference Include="{policy}"/></ItemGroup></Project>')
    subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
