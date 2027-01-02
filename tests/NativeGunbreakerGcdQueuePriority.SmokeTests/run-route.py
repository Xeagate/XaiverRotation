from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
a=s.index('                if (gcd)\n                {\n',s.index('            case XaiverTankJob.Gunbreaker:'))
b=s.index('                Add(XaiverTankIntent.BurstStrike',a)
policy=(p/'../../src/RotationEngine/PvE/XaiverTankBurstPreparation.cs').read_text()
c=policy.index('    public static (string Root, string Next)? GunbreakerNativeCombo')
d=policy.index('\n\n',c)
q=(p/'RouteHarness.cs.template').read_text()
e=policy.index('    public static bool GunbreakerFangChargeAtRisk(')
f=policy.index('\n\n',e)
w=(p/'../../src/RotationEngine/PvE/XaiverTankWindowPolicy.cs').read_text()
i=w.index('    public static bool ProtectReignBeforeFang(')
j=w.rindex('}')
k=s.index('                if (gcd && !bankForDoubleDown && gun.AmmoComboStep == 0 && gauge >= 1 &&',b)
l=s.index('                if (gcd && gun.AmmoComboStep == 0 && reignSeconds > 0',k)
# Compile the actual deployed source branch with an ordinary queue exclusion, then
# replay the same native charge/time/permission/target evidence when the GCD is truly ready.
q=q.replace('// EXACT BLOCK',s[a:b]).replace('// ACTUAL COMBO',policy[c:d]).replace('// ACTUAL CHARGE',policy[e:f])
queue=(p/'../../src/DalamudPlugin/PvE/XaiverOrdinaryGcdQueue.cs').read_text()
qstart=queue.index('    internal static bool OrdinaryKey(');qend=queue.index(';',qstart)+1
q+=(p/'FangHarness.cs.template').read_text().replace('// ACTUAL ORDINARY KEY',queue[qstart:qend]).replace('// ACTUAL FANG PRESSURE',s[k:l].replace('m->','m.')).replace('// ACTUAL REIGN POLICY',w[i:j])
(p/'RouteHarness.generated.cs').write_text(q)
