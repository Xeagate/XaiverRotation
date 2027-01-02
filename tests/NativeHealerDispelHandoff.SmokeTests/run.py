from pathlib import Path
import tempfile,subprocess,sys
root=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else Path(__file__).resolve().parents[2]
source=(root/'src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
start=source.index('        bool MayReserveEsuna()') if 'bool MayReserveEsuna()' in source else source.index('        var action = default(Spell);')
a=source[start:source.index('        else if (hasEnemy && gcd)',start)] + '        else if (hasEnemy && gcd) action = new(777, 2, "Filler");\n'
# Local functions return from captured selector rather than sending; no other production logic is changed.
a=a.replace('return; // wait for the real GCD, never queue a role spell','return 0;').replace('return; // the exact legal pending cleanse owns the real GCD handoff','return 0;')
with tempfile.TemporaryDirectory(prefix='healer-dispel-handoff-') as d:
 p=Path(d)
 h=(Path(__file__).parent/'Route.cs.template').read_text().replace('// EXACT',a)
 dispel=(root/'src/DalamudPlugin/PvE/XaiverPartyDispel.cs').read_text()
 h=h.replace('/*ACTUAL_NATIVE_GATES*/',(Path(__file__).parent/'NativeGates.cs.template').read_text() if 'FindForSharedGcdReservation' in dispel else '')
 p.joinpath('Program.cs').write_text(h)
 p.joinpath('Stubs.cs').write_text((Path(__file__).parent/'Stubs.cs.template').read_text())
 p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><Compile Include="{root}/src/DalamudPlugin/PvE/XaiverPartyDispel.cs"/><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([sys.argv[1] if len(sys.argv)>1 else 'dotnet','run','--project',str(p/'Audit.csproj'),'-c','Release'],check=True)
