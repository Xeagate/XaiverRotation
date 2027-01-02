"""Measure a conservative literal caption superset plus production dynamic labels.
Usage: python measure.py FONT DYNAMIC.tsv > /tmp/combat-fit.tsv
DYNAMIC.tsv comes from the source-linked C# --dump-dynamic mode over 21 jobs/100 levels.
"""
import sys, re, math
from pathlib import Path
from PIL import ImageFont
root=Path(__file__).resolve().parents[2]/'src'
s=(root/'DalamudPlugin/JobCombatOptionsWindow.cs').read_text()
localization=dict(re.findall(r'\["([^"\n]+)"\]\s*=\s*"([^"\n]+)"',(root/'DalamudPlugin/UiZhTw.cs').read_text()+'\n'+(root/'DalamudPlugin/UiZhTw.OfficialActionNames.cs').read_text()))
# Only arguments that are actual option captions, not tooltip/help or interpolation source.
labels=set(re.findall(r'\bAdd(?:Skills|Option|Preference|Samurai|Melee|Paladin|Gunbreaker|Dancer|Reaper|Viper|[A-Za-z]+)?\((?:[^"$\n]*,\s*)?"([^"\n]+)"\s*,',s))
labels.update(re.findall(r'DrawButton\([^,\n]+,\s*"([^"\n]+)"',s))
labels.update(localization.get(n,n) for n in ('Soul Slice','Enshroud','Blood Stalk','Flourish','Energy Drain'))
labels.add(localization['Shadow of Death']+'／'+localization['Whorl of Death'])
labels.update(['群體','AI：關閉','AI：只走身位','AI：完整移動','AI：無法使用','劍舞：自動','劍舞：50','劍舞：55','劍舞：60','劍舞：65','劍舞：70','劍舞：75','劍舞：80','劍舞：85','劍舞：90','遠離萬象鬥氣圈','遠離空鳴拳','未習得團減','遠離投盾','遠離聖靈','遠離貫穿尖','遠離飛蛇之牙','策動','武裝解除','昏亂','抗死','牽制','自動坦克減傷','自動召喚寶石獸','自動召喚仙女','大召喚','DOT'])
labels={x for x in labels if len(x)<30 and (re.search(r'[\u4e00-\u9fff]',x) or x in ['DOT','AI','MP']) and not any(k in x for k in ['。','；','目前','UiZhTw','{','}','\"'])}
dynamic=[line.strip().split('\t',1) for line in Path(sys.argv[2]).read_text().splitlines() if '\t' in line]
assert len({job for job,label in dynamic})==21 and len(dynamic)>=2100
labels.update(label for _,label in dynamic)
fit=(root/'RotationEngine/PvE/XaiverJobCombatWindowFit.cs').read_text()
alias=dict(re.findall(r'"([^"\n]+)"\s*=>\s*"([^"\n]+)"',fit.split('OverlayCaption(string label)',1)[1].split('    };',1)[0]))
labels.update(alias)
print(f'{len(labels)} literal/dynamic captions; {len(dynamic)} level observations for {len(set(job for job,_ in dynamic))} jobs',file=sys.stderr)
for em in (13,16,20,24,28):
    font=ImageFont.truetype(sys.argv[1],em,index=3)
    for label in sorted(labels):
        caption=alias.get(label,label)
        width=math.ceil(font.getlength(label)); new=math.ceil(font.getlength(caption))
        if width>0: print(f'{em}\t{width}\t{label}\t{new}\t{caption}')
