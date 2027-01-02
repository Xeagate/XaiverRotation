"""Compile actual Astral Fire selection and final AF1 gate using synthetic native state."""
from pathlib import Path
import os,tempfile,subprocess
root=Path(__file__).resolve().parents[2]
source_root=Path(os.environ.get('CASTER_SOURCE_ROOT',str(root)))
s=(source_root/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
a=s.index('var paradox = !area && !Own(165)');b=s.index('                    }\n                    else if (black.InUmbralIce)',a)
c=s.index('        if (job==25 && choice.Row==XaiverBlackMageAf1.FireIII');d=s.index('        if (smnQuestRuinFallback && choice.Row == 172 &&',c)
# Separate capped-Polyglot final gate has its own exact source replay.
cap=s.find('        if (blackCapThunder.Valid && !CanRescueBlackCap(choice, blackCapThunder))',c,d)
if cap>=0:d=cap
own=s[s.index('        float OwnTime(uint status)'):s.index('        bool IsAdjusted(string root')];
h=(Path(__file__).parent/'RouteHarness.cs.template').read_text().replace('/*ACTUAL_OWN_STATUS*/',own).replace('/*ACTUAL_AF1_BRANCH*/',s[a:b].replace("return; // Await an accepted Paradox", "return (0,false); // Await an accepted Paradox")).replace('/*ACTUAL_FINAL_GATE*/',s[c:d].replace('))return;', '))return (choice.Row,false);'))
observe=next(x for x in s.splitlines() if "var blackFirestarterPending=blackFirestarter.Observe(" in x)
accepted=next(x for x in s.splitlines() if "blackFirestarter.Accepted(firestarterScope" in x)
partial=s[s.index("                var partialFireScope="):s.index("                var blackFirestarterPending=")]
# Mock plugin state exposes exactly the inputs read by the real partial-fire gate.
h=h.replace("/*ACTUAL_PARTIAL_SCOPE*/",partial).replace("/*ACTUAL_PENDING_OBSERVE*/",observe).replace("/*ACTUAL_PENDING_ACCEPTED*/",accepted)
# Source-link PCT decision and final fresh resource gate in same existing harness.
p1=s.index('                    var subtractive = !picto.Has(');p2=s.index('                    var portrait =',p1)
f1=s.find('        if(job==42 && choice.Name=="Subtractive Palette"');f2=s.index('        if (!choice.Valid || !Plugin.AllowsSkill(choice.Row) ||',f1) if f1>=0 else -1
pictofinal=s[f1:f2].replace('Plugin.JobGauges.Get<PCTGauge>().PalleteGauge','painter.PalleteGauge').replace('Plugin.PictomancerQuickOptions','picto').replace('return;', 'return (choice.Row,false);') if f1>=0 else ''
h=h.replace('/*ACTUAL_PCT_PALETTE*/',s[p1:p2]).replace('/*ACTUAL_PCT_FINAL*/',pictofinal)
assert 'return (choice.Row,false);' in h
assert s.index("blackFirestarter.Accepted(firestarterScope") > s.index("else if (!XaiverLiveDiagnostics.SubmissionResult(m->UseAction")

paths=[source_root/'src/DalamudPlugin/PvE/XaiverBlackMageAf1.cs',root/'src/DalamudPlugin/XaiverLocalActionRows.cs',Path(__file__).parent/'Stubs.cs']
with tempfile.TemporaryDirectory(prefix='blm-af1-route-') as d:
 p=Path(d);p.joinpath('Program.cs').write_text(h);files=''.join(f'<Compile Include="{x}"/>' for x in paths)
 p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup>{files}<ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj"/></ItemGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(p/'Audit.csproj'),'--disable-build-servers'],check=True)
