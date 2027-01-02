"""Exercise actual PCT late Inspiration GCD selection and exact classless ink handoff."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get('PCT_SOURCE_ROOT',str(root)))
src=(readroot/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
start=src.index('                    var rainbow = Own(3679) ?')
end=src.index('                else\n                {\n                    var starry',start)
route=src[start:end].rsplit('                }',1)[0].replace('m->','m.').replace('return;','return default;')
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_GCD_ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix='picto-inspiration-deadline-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
