from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/"../../src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
a=s.index("                ActionChoice SelectSamuraiGcd(bool preview, out bool waitingOnRepeat)")
b=s.index("\n                else\n                {\n                    var previewPosition",a)
template=(p/"RouteHarness.cs.template").read_text()
(p/"RouteHarness.generated.cs").write_text(template.replace("// EXACT_SELECT_AND_DISPATCH",s[a:b].replace("m->","m.")))
