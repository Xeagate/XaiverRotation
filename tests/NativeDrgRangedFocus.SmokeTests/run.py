"""Compile the actual ranged DRG ability decision against synthetic native observations."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get("DRG_SOURCE_ROOT",str(root)))
melee=(readroot/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
start=melee.index('                if (!near)\n',melee.index('            case 22: // Dragoon:'))
end=melee.index('                    action = First(\n                        dragoonOuterLine',start)
branch=melee[start:end].replace('break;','return action;')+'}\n'
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_RANGED_BRANCH*/',branch)
with tempfile.TemporaryDirectory(prefix='drg-ranged-focus-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Policy.cs').write_text((readroot/'src/RotationEngine/PvE/XaiverDragoonPolicy.cs').read_text())
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers','-p:NoWarn=CS0436'],check=True)
