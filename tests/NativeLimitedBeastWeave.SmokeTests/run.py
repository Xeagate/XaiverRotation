"""Compile actual Beastmaster pilot native Ready, decision, and final sender in an isolated fake host."""
from pathlib import Path
import sys,subprocess,tempfile
root=Path(__file__).resolve().parents[2]
src='src/DalamudPlugin/PvE/LimitedJobCombatPilot.cs'
old='--old' in sys.argv
s=subprocess.check_output(['git','-C',str(root),'show','94d12c9:'+src]).decode() if old else (root/src).read_text()
def section(start,end):
 return s[s.index(start):s.index(end,s.index(start))]
ready=section('        static bool IsSummon(', '        uint choice;')
start='            var gcdActive = manager->IsRecastTimerActive(ActionType.Action, XaiverLimitedJobPilot.SmashAxe);' if old else '            const uint reference = XaiverLimitedJobPilot.SmashAxe;'
decision=section(start,'\n        }\n        else\n            return;')
sender=section('        if (choice == 0 || !actions.TryGetRow(choice, out var selected)) return;','\n    }\n}')
stop=section('    internal void Stop()', '    private static bool CanRun()')
h=(Path(__file__).parent/'Harness.cs.template').read_text().replace('/*ACTUAL_READY*/',ready).replace('/*ACTUAL_ROUTE*/',decision).replace('/*ACTUAL_SENDER*/',sender).replace('/*ACTUAL_STOP*/',stop)
with tempfile.TemporaryDirectory(prefix='native-bst-weave-') as d:
 p=Path(d); p.joinpath('Program.cs').write_text(h);p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
