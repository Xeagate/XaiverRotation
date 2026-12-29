from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"


class LiveRouteChecks(unittest.TestCase):
    def test_gnb_no_mercy_wait_only_counts_generator_in_selected_lane(self):
        tank = (PVE / "TankAutoRotation.cs").read_text()
        gate = tank.split("var comboGenerator =", 1)[1].split(";")[0]
        self.assertIn('? (Prior("Demon Slice") ? Resolve(m, "Demon Slaughter", []) : default)', gate)
        self.assertIn(': (Prior("Brutal Shell") ? Resolve(m, "Solid Barrel", []) : default)', gate)

    def test_drk_flood_preflight_does_not_block_edge(self):
        tank = (PVE / "TankAutoRotation.cs").read_text()
        gate = tank.split('var flood = actor.Level >= 30 ? RankedReady("Flood of Darkness"', 1)[1].split("var maySpendMp")[0]
        self.assertIn("flood.IsValid && !XaiverOffensiveAoeGuard.CandidateAllowed(flood.Id)) flood = default;", gate)
        self.assertIn("area && flood.IsValid ? flood : edge.IsValid ? edge", gate)
        self.assertIn("actor.Level < 40 ? flood : default", gate)

    def test_drg_pending_group_combo_does_not_override_legal_single_target(self):
        melee = (PVE / "MeleeAutoRotation.cs").read_text()
        lane = melee.split("var nextDragoonGcd = First(", 1)[1].split("dragoonArea ?")[0]
        self.assertIn('area && Prev("Sonic Thrust") ?', lane)
        self.assertIn('area && Prev("Doom Spike", "Draconian Fury") ?', lane)

    def test_nin_checks_result_before_committing_to_a_mudra_sequence(self):
        melee = (PVE / "MeleeAutoRotation.cs").read_text()
        mudra = melee.split("bool CanBeginRoute(", 1)[1].split("var standardRoute")[0]
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(resultRow)", mudra)
        tcj = melee.split("private bool CanTenChiJinRoute(", 1)[1].split("private void ClearSuitonBurst")[0]
        for variant in ("Katon", "Doton"):
            self.assertIn(f"XaiverOffensiveAoeGuard.CandidateAllowed(XaiverNinjaTenChiJin.{variant})", tcj)

    def test_blm_spends_manafont_before_leaving_astral_fire(self):
        caster = (PVE / "CasterAutoRotation.cs").read_text()
        weave = caster.split("ShouldSpendBlackManafont", 1)
        self.assertIn("else choice = First(!lowBlackStarved && black.InAstralFire", weave[0].split("break;")[-1])
        self.assertLess(weave[1].index('Around("Manafont")'), weave[1].index('Around("Transpose")'))
        self.assertIn("!iceTransitionAvailable && mp < 800", weave[1])

    def test_pld_ranged_cast_observes_subthreshold_motion_across_frames(self):
        tank = (PVE / "TankAutoRotation.cs").read_text()
        self.assertIn("private readonly XaiverCasterMovement paladinMovement = new();", tank)
        self.assertIn("paladinMovement.Reset();", tank)
        self.assertIn("paladinMovement.Observe(actor.Position, now).Stationary", tank)
        holy = tank.split("bool TryPaladinRangedFiller()", 1)[1].split("float EnabledCooldown", 1)[0]
        self.assertIn("holy.Id), stationary)", holy)
        self.assertIn('Ready("Shield Lob", singleTarget)', holy)
