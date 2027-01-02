from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text()
policy=(p/'../../src/RotationEngine/PvE/XaiverTankBurstPreparation.cs').read_text()
def e(source,a,b):
 i=source.index(a);return source[i:source.index(b,i)]
h=(p/'Harness.cs.template').read_text()
h=h.replace('// ACTUAL POLICY',e(policy,'    public static bool MaySpendInfuriate(', '    // At level 70 a paid spender'))
h=h.replace('// ACTUAL LIVE',e(s,'                if (weave && actor.Level >= 50 && canBeginWarriorBurst && GetReady(m, Self, "Infuriate"', '                // Primal Rend').replace('m->','m.'))
(p/'Harness.generated.cs').write_text(h)
