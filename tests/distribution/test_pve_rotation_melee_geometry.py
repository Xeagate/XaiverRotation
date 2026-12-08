from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs"


class MeleeGeometryChecks(unittest.TestCase):
    def setUp(self):
        self.src = PVE.read_text()

    def test_monk_does_not_starve_single_chakra_on_spread_pack(self):
        chakra = self.src.split("var chakraSpend", 1)[1].split("var spend =", 1)[0]
        self.assertIn('area ? WithCurrentFootprint(Target("Howling Fist","Enlightenment"))', chakra)
        self.assertIn('Target("Steel Peak","The Forbidden Chakra")', chakra)
        self.assertIn("monk.Chakra >= 5", chakra)

    def test_reaper_checks_actual_cone_before_claiming_active_phase_slots(self):
        reaper = self.src.split("case 39: // Reaper:", 1)[1].split("case 41: // Viper:", 1)[0]
        self.assertIn("candidate.Name == expected ? WithCurrentFootprint(candidate)", reaper)
        self.assertIn("var adjusted = WithCurrentFootprint(Morph(root, expected));", reaper)
        self.assertIn("!XaiverOffensiveAoeGuard.CandidateAllowed(exact)", reaper)
        self.assertIn('canVoidScythe = ReaperConeAllowed("Lemure\'s Scythe")', reaper)
        self.assertIn('First(area ? WithCurrentFootprint(Target("Grim Swathe"))', reaper)

    def test_viper_aoe_continuation_must_be_legal_before_it_can_beat_single(self):
        viper = self.src.split("ActionChoice ViperWeapon(", 1)[1].split("ActionChoice ViperFollowup()", 1)[0]
        self.assertIn("if (gcd) return WithCurrentFootprint(Ready(m, on, name, upgrades));", viper)
        self.assertIn("var candidate = WithCurrentFootprint(Resolve(m, name, upgrades));", viper)
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Id)", self.src)
