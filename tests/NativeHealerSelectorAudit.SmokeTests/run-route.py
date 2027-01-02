from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/PvE/HealerAutoRotation.cs').read_text()
def e(a,b):
 i=s.index(a);return s[i:s.index(b,i)]
h=(p/'Harness.cs.template').read_text()
h=h.replace('// ACCEPTED_HEAL',e('        if (!Plugin.IsTeachingProbe && weave && action.Target == need.Target','        var offGcd = weave'))
h=h.replace('// WHM',e('        Spell ChooseWhiteMageSpender()','        Spell ChooseDissolveUnion()'))
h=h.replace('// SCH_AST_DAMAGE',e('        Spell ChooseScholar(ulong t, bool group)','        Spell ChooseRequestedCard()'))
h=h.replace('// AST_HEAL',e('        Spell ChooseAstrologian(ulong t, bool group)','        Spell ChooseSageDamage()'))
end='    }\n\n    private static bool HasThreeSageAreaDotNeeds' if 'private static bool HasThreeSageAreaDotNeeds' in s else '    }\n\n    private unsafe bool TryObservedMedicine'
h=h.replace('// SGE_HEAL',e('        Spell ChooseSage(ulong t, bool group, double hp)',end))
(p/'Harness.generated.cs').write_text(h)
