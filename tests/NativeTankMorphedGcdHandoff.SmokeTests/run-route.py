from pathlib import Path
import sys
p=Path(__file__).resolve().parent
s=(Path(sys.argv[1]).read_text() if len(sys.argv)>1 else (p/'../../src/DalamudPlugin/PvE/TankAutoRotation.cs').read_text())
old='bool WaitMorphedGcd(' not in s
def extract(a,b):
 i=s.index(a);return s[i:s.index(b,i)]
native='''bool WaitMorphedGcd(string parent,string next,uint root,uint expected,int minimumLevel,ulong on)=>false;''' if old else extract('        bool WaitMorphedGcd(', '        ResolvedAction RangedAnchor()')
pld='' if old else extract('                    if (WaitMorphedGcd("Confiteor"', '                    var spell =')
follow='' if old else extract('                    var waitingFollow =', '                    var saveFollow =')
followGoring='if (useGoring && Submit(m, Ready("Goring Blade", singleTarget))) return;' if old else extract('                    if (saveFollow && waitingFollow is not null)', '                    if (!saveFollow && follow.IsValid')
war='' if old else extract('                    if (WaitMorphedGcd("Primal Rend"', '                    var ruination =')
chaos='' if old else extract('                if (gcd && gauge >= 50 && Own(1897)', '                // A manual Rend')
template=(p/'Harness.cs.template').read_text()
for key,value in {'NATIVE':native,'PLD':pld,'FOLLOW':follow or 'string? waitingFollow=null;','FOLLOW_GORING':followGoring,'WAR':war,'CHAOS':chaos}.items():
 template=template.replace('// '+key+'\n',value+'\n')
(p/'Harness.generated.cs').write_text(template)
