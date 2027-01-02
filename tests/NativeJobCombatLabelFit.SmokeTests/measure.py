"""Collect source labels across all 21 jobs and measure actual Noto Sans CJK TC advances.
Usage: python measure.py /path/to/NotoSansCJK-Regular.ttc > /tmp/combat-fit.tsv
The C# test runs the production UniformLabelScale method against these measured widths.
"""
import sys, re, math
from pathlib import Path
from PIL import ImageFont
root=Path(__file__).resolve().parents[2]/'src'
s=(root/'DalamudPlugin/JobCombatOptionsWindow.cs').read_text()
# Superset of all literal Add* and visible DrawButton labels, including all role branches.
labels=set(re.findall(r'\bAdd(?:Skills|Option|Preference|Samurai|Melee|Paladin|Gunbreaker|Dancer|Reaper|Viper|[A-Za-z]+)?\([^"\n]*"([^"\n]+)"',s))
labels.update(re.findall(r'DrawButton\([^,\n]+,\s*"([^"\n]+)"',s))
labels.update(['群體','AI：關閉','AI：只走身位','AI：完整移動','AI：無法使用',
 '劍舞：自動','劍舞：50','劍舞：60','劍舞：70','劍舞：80','劍舞：90','遠離萬象鬥氣圈','遠離空鳴拳','未習得團減','遠離投盾','遠離聖靈','遠離貫穿尖','遠離飛蛇之牙',
 '策動','武裝解除','昏亂','抗死','牽制',
 '自動坦克減傷','自動召喚寶石獸','自動召喚仙女','Enable','Burst','AOE','AI','MP','120 Burst','60 Burst'])
# Dynamic party mitigation: exact named skills from actual source plus the
# localized variants and displayed +N suffix for multi-skill groups.
localization={m[0]:m[1] for m in re.findall(r'\["([^"\n]+)"\]\s*=\s*"([^"\n]+)"', (root/'DalamudPlugin/UiZhTw.cs').read_text()+'\n'+(root/'DalamudPlugin/UiZhTw.OfficialActionNames.cs').read_text())}
for source in ['XaiverPartyMitigationPolicy.cs','XaiverTankDefensePolicy.cs']:
    for name in re.findall(r'"([A-Za-z][A-Za-z :\'-]+)"',(root/'RotationEngine/PvE'/source).read_text()):
        if name in localization:
            labels.add(localization[name]); labels.add(localization[name]+'＋1');labels.add(localization[name]+'＋2')
labels={x for x in labels if len(x)<30 and any(c.isalnum() for c in x)}
# It is conservative to test every label at every role's plausible cell width.
# This avoids assigning a dynamic level-sync label to the wrong fixed job.
print(f'{len(labels)} source/dynamic label variants',file=sys.stderr)
for em in (13,16,20,24,28):
    font=ImageFont.truetype(sys.argv[1],em,index=3)
    for label in sorted(labels):
        width=math.ceil(font.getlength(label))
        if width>0: print(f'{em}\t{width}\t{label}')
