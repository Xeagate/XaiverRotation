from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
a=s.index('                if (gcd)\n                {\n',s.index('            case XaiverTankJob.Gunbreaker:'))
b=s.index('                Add(XaiverTankIntent.BurstStrike',a)
policy=(p/'../../src/RotationEngine/PvE/XaiverTankBurstPreparation.cs').read_text()
c=policy.index('    public static (string Root, string Next)? GunbreakerNativeCombo')
d=policy.index('\n\n',c)
q=(p/'RouteHarness.cs.template').read_text()
(p/'RouteHarness.generated.cs').write_text(q.replace('// EXACT BLOCK',s[a:b]).replace('// ACTUAL COMBO',policy[c:d]))
