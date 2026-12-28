from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class RotationAuditTests(unittest.TestCase):
    def test_ast_gravity_selects_using_its_actual_shared_aoe_geometry(self):
        healer = (ROOT / "src/DalamudPlugin/PvE/HealerAutoRotation.cs").read_text()
        route = healer.split("var areaDamage =", 1)[1].split("Spell Ready", 1)[0]
        self.assertIn("area &&", route)
        self.assertIn("XaiverOffensiveAoeGuard.AreaRoute(job, actor.Level)", route)
        self.assertNotIn("centeredOnTarget", route)
        shared = (ROOT / "src/RotationEngine/XaiverOffensiveAoePolicy.cs").read_text()
        for row in (3615, 25872):
            self.assertIn(f"{row} => new(XaiverAoeShape.TargetCircle, 8", shared)

    def test_self_centered_healers_preflight_before_the_single_target_fallback(self):
        healer = (ROOT / "src/DalamudPlugin/PvE/HealerAutoRotation.cs").read_text()
        route = healer.split("var areaDamage =", 1)[1].split("Spell Ready", 1)[0]
        self.assertIn("XaiverOffensiveAoeGuard.AreaRoute(job, actor.Level)", route)
        shared = (ROOT / "src/RotationEngine/XaiverOffensiveAoePolicy.cs").read_text()
        for row in (139, 16539, 24297):
            self.assertIn(f"allows({row})", shared)
        self.assertIn("XaiverPveTarget.IsAttackable(areaAnchor)", route)
        self.assertNotIn("CountSelfArea", healer)
        self.assertIn('Enemy("Ruin","Broil"', healer)
        self.assertIn('Enemy("Dosis","Dosis II","Dosis III")', healer)

    def test_dancer_quick_area_does_not_reopen_two_target_lane(self):
        ranged = (ROOT / "src/DalamudPlugin/PvE/RangedLivePreview.cs").read_text()
        self.assertIn("using var aoe = XaiverOffensiveAoeGuard.Begin(player, enemy);", ranged)
        self.assertNotIn("var automaticArea =", ranged)
        self.assertIn("area = area && XaiverOffensiveAoeGuard.AreaRoute(job, player.Level)", ranged)
        self.assertIn("ReadDancer(manager, catalog, enemy.GameObjectId, area,", ranged)
        self.assertNotIn("area || automaticArea", ranged)

    def test_ranged_procs_validate_exact_footprint_before_taking_candidate_slot(self):
        ranged = (ROOT / "src/DalamudPlugin/PvE/RangedLivePreview.cs").read_text()
        ready = ranged.split("private static unsafe Candidate? TryReady(", 1)[1].split(
            "internal static unsafe bool IsCandidateReady", 1)[0]
        self.assertIn("!XaiverOffensiveAoeGuard.CandidateAllowed(adjusted)", ready)
        self.assertIn("continue;", ready.split("!XaiverOffensiveAoeGuard.CandidateAllowed(adjusted)", 1)[1])
