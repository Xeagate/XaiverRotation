"""Compile exact current Reassemble preparation method in a synthetic sender harness."""
from pathlib import Path
import tempfile, subprocess
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/MachinistAutoRotation.cs').read_text()
method=s[s.index('    private unsafe bool TryPrepareTool('):s.index('    private static int CountAreaTargets(')]
route=s[s.index('    private unsafe bool TryWeave('):s.index('    private bool FullMetalEnabled')]
assert route.count('CleanBackup())')==2 and route.count('null:CleanBackup')==2
assert 'var nextHeat = fullMetalReady || IsDamageToolReadyForNextGcd(manager, level, remaining)' in route
assert 'level >= 84, ReassembleRow' in method and 'reassemblePendingUntil = now + StatusConfirmationMilliseconds' in method
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_PREPARATION*/',method)
with tempfile.TemporaryDirectory(prefix='mch-clean-reassemble-') as d:
 p=Path(d);p.joinpath('Program.cs').write_text(h);p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
