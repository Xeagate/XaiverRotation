from pathlib import Path
p=Path(__file__).resolve().parent
root=p.parents[1]
ui=(root/'src/DalamudPlugin/JobCombatOptionsWindow.cs').read_text()
cfg=(root/'src/DalamudPlugin/Configuration.cs').read_text()
dnc=(root/'src/DalamudPlugin/PvE/RangedLivePreview.cs').read_text()
def e(s,a,b,after=0):
 i=s.index(a,after);return s[i:s.index(b,i)]
h=(p/'Harness.cs.template').read_text()
h=h.replace('// CONFIG',e(cfg,'    public bool DancerAutoSaberDance','    public XaiverSummonerQuickOption'))
h=h.replace('// SABER',e(ui,'    private void DrawDancerSaberThreshold()','    private void DrawAiMovement'))
h=h.replace('// GENERIC OPENER',e(ui,'            if (floatingOverlay && !describeOnly && flag.ToString() == "Opener")','            var linked ='))
h=h.replace('// MELEE OPENER',e(ui,'            if (floatingOverlay && !describeOnly && flag == XaiverMeleeQuickOption.Opener)','            var linked'))
h=h.replace('// LIVE SABER',e(dnc,'        if (Plugin.SavedJobOptionConfiguration?.DancerAutoSaberDance','        if (!automatic || XaiverRangedAutoPolicy.TargetInDanceFinishRange'))
(p/'Harness.generated.cs').write_text(h)
