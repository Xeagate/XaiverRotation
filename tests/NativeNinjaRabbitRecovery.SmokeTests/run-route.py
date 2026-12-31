from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/"../../src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
start=s.index("        if (job == 30 && mudra != XaiverMudraProgress.Inactive)")
end=s.index("        // The owned Mudra/TCJ paths",start)
template=(p/"RouteHarness.cs.template").read_text()
(p/"RouteHarness.generated.cs").write_text(template.replace("// EXACT_OWNED_MUDRA_BLOCK",s[start:end]))
