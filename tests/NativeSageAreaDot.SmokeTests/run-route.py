from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
a=s[s.index('        Spell ChooseSageDot('):s.index('        bool CanApplyTaurochole(')]
cohort=s[s.index('    private static bool HasThreeSageAreaDotNeeds('):s.index('    private unsafe bool TryObservedMedicine(')] if 'private static bool HasThreeSageAreaDotNeeds(' in s else ''
# Only replace unmanaged member syntax with a native mock; execute original selectors.
a=a.replace('manager->','manager.')
(p/'RouteHarness.generated.cs').write_text((p/'RouteHarness.cs.template').read_text().replace('// EXACT SELECTOR',a).replace('// EXACT COHORT',cohort))
