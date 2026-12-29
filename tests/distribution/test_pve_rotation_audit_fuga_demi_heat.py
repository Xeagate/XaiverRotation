from pathlib import Path
import unittest

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"


class RangeAndResourceChecks(unittest.TestCase):
    def test_far_samurai_checks_fuga_before_enpi_without_changing_handoff(self):
        melee = (SRC / "MeleeAutoRotation.cs").read_text()
        samurai = melee.split("case 34: // Samurai:", 1)[1].split("var fugetsu", 1)[0]
        gate = samurai.split("if (!near && !(gcd && outerArea))", 1)[1]
        self.assertIn("CanUseOuterFuga", gate)
        self.assertLess(gate.index("if (pendingRepeat || meikyoActive"), gate.index("CanUseOuterFuga"))
        self.assertIn("CanUseOuterFuga(actor.Level, area, distance)", gate)
        self.assertIn('First(outerFuga, XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged) ? Target("Enpi") : default)', gate)

    def test_demi_group_selection_uses_exact_spell_not_generic_outburst_radius(self):
        caster = (SRC / "CasterAutoRotation.cs").read_text()
        demi = caster.split("if (!choice.Valid && demiCurrentlyActive)", 1)[1].split("var refillAvailable", 1)[0]
        self.assertIn('this.area && multi is not null ? DemiSpell(multi,"Outburst",demiArea)', demi)
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(group.Row)", demi)
        self.assertIn('DemiSpell(single,"Ruin",demiSingle)', demi)

    def test_machinist_does_not_authorize_heat_on_stale_crossbow_target_count(self):
        mch = (SRC / "MachinistAutoRotation.cs").read_text()
        group = mch.split("private bool UseAreaOverheat", 1)[1].split("public bool AreaMode", 1)[0]
        self.assertIn("PreferAutoCrossbow(areaTargets)", group)
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(16497)", group)
        possible = mch.split("private bool HasEnabledOverheatShot", 1)[1].split("private unsafe", 1)[0]
        self.assertIn("UseAreaOverheat(level)", possible)
        self.assertIn("Plugin.AllowsSkill(singleRoot, single)", possible)
