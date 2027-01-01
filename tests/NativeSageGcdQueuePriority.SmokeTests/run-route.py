from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
a=s.index('        Spell ChooseSageDamage()')
b=s.index('        bool CanApplyTaurochole',a)
template=(p/'RouteHarness.cs.template').read_text()
wait='if(sageWaitForPreparation)return;' if 'if (sageWaitForPreparation) return; // Wait for the real GCD' in s else ''
(p/'RouteHarness.generated.cs').write_text(template.replace('// EXACT TOP WAIT',wait).replace('// EXACT',s[a:b].replace('manager->','manager.')))
