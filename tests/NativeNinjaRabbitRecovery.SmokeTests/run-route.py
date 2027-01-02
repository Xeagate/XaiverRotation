from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/"../../src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
start=s.index("        if (job == 30 && mudra != XaiverMudraProgress.Inactive)")
end=s.index("        // The owned Mudra/TCJ paths",start)
template=(p/"RouteHarness.cs.template").read_text()
submit_start=s.index("    private unsafe bool Submit(ActionManager* m, ActionChoice action, long delay")
submit_end=s.index("    private readonly record struct ActionChoice",submit_start)
submit=s[submit_start:submit_end].replace("ActionManager*", "NativeManager*")
(p/"RouteHarness.generated.cs").write_text(template.replace("// EXACT_OWNED_MUDRA_BLOCK",s[start:end]).replace("// EXACT_SUBMIT",submit))

start=s.index("                    bool holdMudraForStrike")
end=s.index("                    // Finish real procs",start)
(p/"StartHarness.generated.cs").write_text((p/"StartHarness.cs.template").read_text().replace("// EXACT_MUDRA_START",s[start:end].replace("m->","m.")))
