"""Compile exact live DamageTool and Hypercharge eligibility expressions with native observation stubs."""
from pathlib import Path
import subprocess, tempfile, sys
root=Path(__file__).resolve().parents[2]
src='src/DalamudPlugin/PvE/MachinistAutoRotation.cs'
old='--old' in sys.argv
text=subprocess.check_output(['git','-C',str(root),'show','fc83481e:'+src]).decode() if old else (root/src).read_text()
def region(start,end): return text[text.index(start):text.index(end,text.index(start))]
tool=region('    private unsafe bool TryDamageTool(', '    private unsafe XaiverMachinistSawForm ReadSawForm(')
if old: tool=tool.replace('ActionManager* manager, int level)', 'ActionManager* manager, int level, float nextGcd)',1)
guard='false' if old else 'ProtectComboFromHypercharge(manager, level, nextGcd)'
# These are actual route predicates, not a rewritten policy. Keep the full expressions intact.
def expression(name):
 start=text.index('var '+name+' = '); return text[start:text.index(';',start)+1]
preds='\n'.join(expression(name) for name in ('pairedNativeReady','canOpenWildfire','canHypercharge'))
if not old:
 assert 'protectComboFromHypercharge, out damageChargeAllowed' in text
 assert '!protectComboFromHypercharge &&' in expression('imminentPairEligible')
 assert '!protectComboFromHypercharge &&' in expression('reserveReadyWildfire')
 assert text.count('TryDamageTool(manager, level, nextGcd)')==3
h=(Path(__file__).parent/'Harness.cs.template').read_text().replace('/*ACTUAL_TOOL*/',tool).replace('/*ACTUAL_COMBO_GUARD*/',guard).replace('/*ACTUAL_BURST_PREDICATES*/',preds)
with tempfile.TemporaryDirectory(prefix='mch-tool-priority-') as d:
 p=Path(d); p.joinpath('Program.cs').write_text(h);p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
