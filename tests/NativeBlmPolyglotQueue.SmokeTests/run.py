"""Exercise actual BLM Polyglot selection and final preflight from prior-release source."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get('BLM_SOURCE_ROOT',str(root)))
src=(readroot/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
start=src.index('    private unsafe bool BlackPolyglotPreflight(')
end=src.index('    private unsafe bool SummonerQuestFallback(',start)
preflight=src[start:end]
start=src.index('    private unsafe Spell Ready(')
end=src.index('    private readonly record struct Spell(',start)
ready=src[start:end]
start=src.index('                    var polyglot = black.PolyglotStacks > 0')
end=src.index('                    var thunderUp',start)
selector=src[start:end]
forecast=(readroot/'src/DalamudPlugin/XaiverTeachingForecast.cs').read_text()
start=forecast.index('        if (XaiverOrdinaryGcdQueue.Active && XaiverOrdinaryGcdQueue.Ready')
end=forecast.index('\n',start)
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_PREFLIGHT*/',preflight).replace('/*ACTUAL_READY*/',ready).replace('/*ACTUAL_SELECTOR*/',selector).replace('/*ACTUAL_FORECAST*/',forecast[start:end]).replace('ActionManager*','ActionManager').replace('m->','m.')
with tempfile.TemporaryDirectory(prefix='blm-polyglot-queue-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
