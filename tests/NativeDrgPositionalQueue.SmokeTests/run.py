"""Compile actual native positional reader and DRG weave priority against synthetic state."""
from pathlib import Path
import os,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
readroot=Path(os.environ.get("DRG_SOURCE_ROOT",str(root)))
native=(readroot/'src/DalamudPlugin/PvE/XaiverManualPositionalPreview.cs').read_text()
method=native[native.index('    internal static unsafe string? ReadVerifiedDragoonPositional'):native.index('    // Read-only look-ahead')]
melee=(readroot/'src/DalamudPlugin/PvE/MeleeAutoRotation.cs').read_text()
start=melee.index('                    action = First(\n                        UrgentProc(starcross, rise, nastrond, mirage),')
end=melee.index('                    selectedLowDragoonSurge',start)
order=melee[start:end]
guard_start=melee.find('                if (ordinaryEarly && !verifiedDragoon.IsValid && !dragoonFinisher.IsValid &&')
guard_end=melee.find('                // The manual teaching probe',guard_start) if guard_start>=0 else -1
# The manual native finisher reservation is separately source-replayed.
manual=melee.find('                // A manually performed Claw/Wheel',guard_start,guard_end) if guard_start>=0 else -1
if manual>=0:guard_end=manual
guard=melee[guard_start:guard_end].replace('return;', 'return true;') if guard_start>=0 else ''
template=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_ORDER*/',order).replace('/*ACTUAL_QUEUE_GUARD*/',guard)
with tempfile.TemporaryDirectory(prefix='drg-positional-queue-') as d:
 p=Path(d)
 (p/'Program.cs').write_text(template)
 (p/'Method.cs').write_text('using XaiverRotation.Engine; using GameAction=Row;\nstatic class Reader{\n'+method+'}\n')
 (p/'Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run([os.environ.get('DOTNET_EXE','dotnet'),'run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
