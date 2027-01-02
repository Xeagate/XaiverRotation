"""Exercise the actual VPR range dispatch and exact Tail morph selection."""
from pathlib import Path
import os, subprocess, tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get("VPR_SOURCE_ROOT",str(root)))
melee=(readroot/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
start=melee.index("                var rangedViperFollowup = XaiverViperTiming.")
end=melee.index("                if (gcd)",start)
route=melee[start:end].replace("break;", "return action;")
start=melee.index("                    var tail = XaiverViperProcPolicy.TailAtStage")
end=melee.index("                ActionChoice ViperViceFollowup()",start)
tail=melee[start:end]
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace("/*ACTUAL_TAIL*/",tail).replace("/*ACTUAL_ROUTE*/",route)
with tempfile.TemporaryDirectory(prefix="viper-five-yalm-") as d:
 p=Path(d)
 (p/'Program.cs').write_text(h)
 (p/'Timing.cs').write_text((readroot/'src/RotationEngine/PvE/XaiverViperTiming.cs').read_text())
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 # The exact standalone Timing source shadows the project copy, so old
 # policy and old route are exercised together without rewriting baseline.
 subprocess.run([os.environ.get("DOTNET_EXE","dotnet"),"run","--project",str(p/'Audit.csproj'),"--disable-build-servers","-p:NoWarn=CS0436"],check=True)
