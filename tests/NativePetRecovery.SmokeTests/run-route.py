from pathlib import Path
p=Path(__file__).resolve().parent
root=p.parents[1]
sch=(root/'src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
cfg=(root/'src/DalamudPlugin/Configuration.cs').read_text()
ui=(root/'src/DalamudPlugin/JobCombatOptionsWindow.cs').read_text()
policy=(root/'src/RotationEngine/PvE/XaiverHealerLivePolicy.cs').read_text()
def extract(s,a,b,after=0):
 i=s.index(a,after);return s[i:s.index(b,i)]
h=(p/'Harness.cs.template').read_text()
# Separate Esuna handoff has its own exact native replay.
fairyEnd='        bool MayReserveEsuna()' if 'bool MayReserveEsuna()' in sch else '        var action ='
h=h.replace('// FAIRY',extract(sch,'        if (job == 28)\n        {\n            // A living pet',fairyEnd))
h=h.replace('// CONFIG',extract(cfg,'    public bool AutoSummonScholarFairy','\n')+'\n'+extract(cfg,'    public XaiverSummonerQuickOption SummonerQuickOptions','\n'))
h=h.replace('// CONTROL',extract(ui,'    private void DrawScholarAutoSummon()','    private void DrawScholarUnionRelease()'))
h=h.replace('// POLICY',extract(policy,'    public static bool MayRecoverFairy','\n\n'))
(p/'Harness.generated.cs').write_text(h)
