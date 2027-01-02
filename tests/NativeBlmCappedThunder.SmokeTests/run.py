"""Exercise actual BLM GCD priority for imminent passive Polyglot and existing Thunder."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get('BLM_SOURCE_ROOT',str(root)))
src=(readroot/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
start=src.index('                    var polyglot = black.PolyglotStacks > 0')
end=src.index('                    else if (black.InAstralFire && XaiverCasterLivePolicy.WaitForBlackManafontMp',start)
route=src[start:end].replace('m->','m.')
gate_start=src.find('        bool CanRescueBlackCap(Spell spender, Spell dot)')
gate_end=src.find('        bool lowBlackStarved',gate_start) if gate_start>=0 else -1
gate=src[gate_start:gate_end].replace('m->','m.') if gate_start>=0 else ''
final='if (blackCapThunder.Valid && !CanRescueBlackCap(choice, blackCapThunder)) return;'
final=final.replace('return;','return default;') if final in src else ''
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_PRIORITY*/',route).replace('/*ACTUAL_GATE*/',gate).replace('/*ACTUAL_FINAL*/',final)
with tempfile.TemporaryDirectory(prefix='blm-capped-thunder-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
