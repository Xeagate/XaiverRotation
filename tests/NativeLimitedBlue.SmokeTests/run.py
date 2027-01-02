"""Compile actual BLU pilot native admission, decision, final check and single sender against a deterministic fake host."""
from pathlib import Path
import subprocess,tempfile
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/LimitedJobCombatPilot.cs').read_text()
def section(start,end):
 return s[s.index(start):s.index(end,s.index(start))]
ready=section('        bool BlueReady(uint row)', '        bool Ready(uint row)')
decision=section('        uint choice;', '        else if (current.Job == XaiverLimitedJobs.BeastmasterRow)')
sender=section('        if (choice == 0 || !actions.TryGetRow(choice, out var selected)','\n    }\n}')
h=(Path(__file__).parent/'Harness.cs.template').read_text().replace('/*ACTUAL_READY*/',ready).replace('/*ACTUAL_ROUTE*/',decision).replace('/*ACTUAL_SENDER*/',sender)
with tempfile.TemporaryDirectory(prefix='native-blu-pilot-') as d:
 p=Path(d); p.joinpath('Program.cs').write_text(h); p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
