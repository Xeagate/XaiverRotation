"""Compile exact DRG decision including manually committed Drakesbane and normal early queue."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get('DRG_SOURCE_ROOT',str(root)))
src=(readroot/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
start=src.index('                ActionChoice DragoonFinishMorph(string parent)')
end=src.index('                if (gcd)\n                    action = nextDragoonGcd;',start)
route=src[start:end].replace('return;', 'return default;').replace('m->','m.')
start=src.index('        bool Prev(params string[] names)')
end=src.index('        ActionChoice Target(',start)
prev=src[start:end].replace('m->','m.')
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_ROUTE*/',route).replace('/*ACTUAL_PREV*/',prev)
with tempfile.TemporaryDirectory(prefix='drg-manual-drakesbane-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
