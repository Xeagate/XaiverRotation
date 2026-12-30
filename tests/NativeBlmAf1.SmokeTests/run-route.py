"""Compile actual Astral Fire selection and final AF1 gate using synthetic native state."""
from pathlib import Path
import tempfile,subprocess
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
a=s.index('var paradox = !area && !Own(165)');b=s.index('                    }\n                    else if (black.InUmbralIce)',a)
c=s.index('        if (job==25 && choice.Row==XaiverBlackMageAf1.FireIII');d=s.index('        if (smnQuestRuinFallback && choice.Row == 172 &&',c)
own=s[s.index('        float OwnTime(uint status)'):s.index('        bool IsAdjusted(string root')];
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_OWN_STATUS*/',own).replace('/*ACTUAL_AF1_BRANCH*/',s[a:b]).replace('/*ACTUAL_FINAL_GATE*/',s[c:d].replace('))return;', '))return (choice.Row,false);'))
assert 'return (choice.Row,false);' in h
paths=[root/'src/DalamudPlugin/PvE/XaiverBlackMageAf1.cs',root/'src/DalamudPlugin/XaiverLocalActionRows.cs',Path(__file__).parent/'Stubs.cs']
with tempfile.TemporaryDirectory(prefix='blm-af1-route-') as d:
 p=Path(d);p.joinpath('Program.cs').write_text(h);files=''.join(f'<Compile Include="{x}"/>' for x in paths)
 p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>{files}<ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
