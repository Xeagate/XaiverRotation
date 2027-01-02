from pathlib import Path
import subprocess, sys
p=Path(__file__).resolve().parent
root=p.parents[1]
old_ref=next((s.split('=',1)[1] for s in sys.argv[1:] if s.startswith('old=')), 'HEAD' if 'old' in sys.argv else None)

def read(path):
    if old_ref:return subprocess.check_output(['git','show',f'{old_ref}:{path}'],cwd=root,text=True)
    return (root/path).read_text()

plugin=read('src/DalamudPlugin/Plugin.cs')
ui=read('src/DalamudPlugin/JobCombatOptionsWindow.cs')
w=plugin[plugin.index('internal static bool WantsPositionalForecast(uint job)'):plugin.index('internal static bool VnavPositionalFallbackEnabled')]
f=ui[ui.index('private IEnumerable<(string Text, bool Dim, bool SingleLine, XaiverPositionalNeed Side)> FooterText'):ui.index('private static float FooterWrapWidth')]
h=ui[ui.index('private (string? Text, XaiverPositionalNeed Side) PositionalHint'):ui.index('private void DrawAutomaticPositional()')]
(p/'RouteHarness.generated.cs').write_text((p/'RouteHarness.cs.template').read_text().replace('// EXACT_WANTS',w).replace('// EXACT_FOOTER',f).replace('// EXACT_HINT',h))
