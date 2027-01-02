import unittest
from pathlib import Path


class DragoonLiveWiringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" / "PvE/MeleeAutoRotation.cs"
        cls.source = path.read_text(encoding="utf-8")
        cls.block = cls.source.split("case 22: // Dragoon:", 1)[1].split("case 30: // Ninja:", 1)[0]

    def test_dot_and_both_positional_branches_follow_live_target_and_combo(self):
        self.assertIn("Remaining(XaiverDragoonPolicy.ChaoticSpring, onTarget: true)", self.block)
        self.assertIn("Remaining(XaiverDragoonPolicy.ChaosThrust, onTarget: true)", self.block)
        self.assertIn('First(DragoonFinishMorph("Fang and Claw"), DragoonFinishMorph("Wheeling Thrust"))', self.block)
        self.assertIn('!DragoonOption(XaiverMeleeQuickOption.Drakesbane) || !Known("Drakesbane")', self.block)
        self.assertIn('return adjusted.Name == "Drakesbane" ? adjusted : default;', self.block)
        self.assertIn('var alreadyFinished = lastWeaponskill == "Drakesbane"', self.block)
        history = self.block.split("XaiverDragoonPolicy.MayCheckDirectDrakesbane(", 1)[1].split("var started", 1)[0]
        self.assertIn("m->Combo.Timer > 0", history)
        self.assertIn("enemy == dragoonLastWeaponskillTarget", history)
        self.assertIn("m->GetActionStatus(ActionType.Action, direct.Id, enemy, false) == 0", history)

    def test_finish_existing_route_before_new_mode_starter(self):
        candidate_order = self.block.split("var nextDragoonGcd = First(", 1)[1].split("if (gcd)", 1)[0]
        aoe_spam = 'dragoonArea ? DragoonAction("Doom Spike", "Draconian Fury")'
        self.assertLess(candidate_order.index("verifiedDragoon,"), candidate_order.index("dragoonFinisher,"))
        for continuation in ("dragoonFinisher,", "verifiedDragoon,", 'Prev("Sonic Thrust")'):
            self.assertLess(candidate_order.index(continuation), candidate_order.index(aoe_spam))

    def test_exact_native_positional_recovers_delayed_hotbar_morph(self):
        recovery = self.block.split("var lastDragoonStep", 1)[1].split("var started", 1)[0]
        self.assertIn("ReadVerifiedDragoonPositional(actor, target,", recovery)
        self.assertIn("checkRecast: gcd", recovery)
        self.assertIn("Plugin.AllowsSkill(XaiverPositionalForecast.DragoonPositionalParentRow(verifiedDragoonRow), verifiedDragoonRow)", recovery)
        forecast = self.source.split("private unsafe void ForecastPosition", 1)[1]
        self.assertIn("PositionalHint.ConfirmForecast(job, target.GameObjectId, direction", forecast)
        self.assertIn("target == dragoonLastWeaponskillTarget && now - lastWeaponskillAt is >= 0 and <= 2800", self.source)

    def test_weaves_use_actual_next_gcd_and_observed_native_procs(self):
        life_surge = self.block.split("string? nextLifeSurgeWeaponskill = nextDragoonGcd.Name;", 1)[1].split(
            '? Around("Life Surge") : default', 1
        )[0]
        self.assertIn('nextLifeSurgeWeaponskill is ("Doom Spike" or "Sonic Thrust" or "Coerthan Torment")', life_surge)
        self.assertRegex(
            life_surge, r"!WithCurrentFootprint\(nextDragoonGcd\)\.IsValid\)\s+nextLifeSurgeWeaponskill = null;"
        )
        self.assertIn(
            "MayUseLifeSurge(nextLifeSurgeWeaponskill, actor.Level, Remaining(XaiverDragoonPolicy.LifeSurge) > 0)",
            life_surge,
        )
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Id)", self.source)
        self.assertIn('var mirage = diveSeconds > 0 ? Target("Mirage Dive") : default;', self.block)
        self.assertIn('var starcross = starcrossSeconds > 0 ? ReadyStarcross() : default;', self.block)
        self.assertIn('var rise = riseSeconds > 0 ? ReadyRise() : default;', self.block)
        self.assertIn('var nastrond = nastrondSeconds > 0 ? ReadyNastrond()', self.block)
        self.assertIn('Target("Geirskogul", "Nastrond") is { Name: "Nastrond" }', self.block)
        self.assertIn('UrgentProc(rangedStar, rangedRise, rangedNastrond, rangedMirage)', self.block)
        self.assertIn('EarliestExpiringFollowup(dragoonGcd,', self.block)
        self.assertIn('gcd && expectedDrakesbane && !dragoonFinisher.IsValid', self.block)
        self.assertIn('WithinGcdHandoff(enemy == dragoonLastWeaponskillTarget', self.block)
        far = self.block.split("if (!near)", 1)[1].split("var dragoon =", 1)[0]
        self.assertNotIn('Target("Stardiver")', far)
        self.assertNotIn('Target("Dragonfire Dive")', far)
        self.assertIn('var noDragoonLeaps = DragoonOption(XaiverMeleeQuickOption.NoDash)', self.block)
        self.assertIn('var stardiver = dragoon.LOTDTimer > 0', self.block)
        self.assertNotIn('dragoon60 && dragoon.LOTDTimer > 0', self.block)
        self.assertIn('dragoon120 && !powerSurgeNext && !holdEvenSetup', self.block)
        self.assertIn('Leap("Stardiver", XaiverMeleeQuickOption.Stardiver)', self.block)
        self.assertIn('Leap("Dragonfire Dive", XaiverMeleeQuickOption.Dragonfire)', self.block)
        self.assertIn('stardiver, dragonfire, nastrond, starcross, rise', self.block)

    def test_quick_route_keeps_combo_and_never_retargets(self):
        self.assertIn('other.GameObjectId != enemy', self.block)
        self.assertIn('Take(2).Count() == 1', self.block)
        self.assertIn('dragoonDualDot && ownDot <= 0', self.block)
        self.assertIn('if (dragoonStraight) powerRoute = false', self.block)
        self.assertIn('started && !dragoonBlossom ? DragoonAction("Vorpal Thrust"', self.block)
        self.assertNotIn('TargetManager', self.block)

    def test_quick_restrictions_control_native_branches(self):
        self.assertIn('var dragoon120 = !Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst)', self.block)
        self.assertIn('var dragoon60 = !DragoonOption(XaiverMeleeQuickOption.No60)', self.block)
        self.assertIn('DragoonOption(XaiverMeleeQuickOption.Align120) && litanyLeft is > 0 and <= 6', self.block)
        self.assertIn('DragoonOption(XaiverMeleeQuickOption.Opener) && powerSurge <= 0', self.block)
        self.assertIn('DragoonOption(XaiverMeleeQuickOption.Piercing)', self.block)
        self.assertIn('mayJump && DragoonOption(XaiverMeleeQuickOption.HighJump) ? Target("Jump", "High Jump")', self.block)
        self.assertIn('MayUseJump(Enabled("Mirage Dive"), diveSeconds,', self.block)
        self.assertIn('var jumpAligned = DragoonOption(XaiverMeleeQuickOption.Align120)', self.block)
        self.assertIn('TrueNorthFor(nextDragoonGcd)', self.block)

    def test_positional_handoff_does_not_restart_wait_or_force_late_ability(self):
        self.assertIn("MayWeaveMovementTrueNorth(remaining)", self.source)
        gate = self.source.split("var stillWaiting = now >= trueNorthPendingUntil", 1)[1].split("// Jump-style attacks", 1)[0]
        self.assertIn("stillWaiting &= XaiverDragoonPolicy.WithinGcdHandoff", gate)
        self.assertIn("if (job is not (20 or 22 or 34 or 39) && XaiverBossModPositionalPolicy.UseTrueNorthFallback(", gate)
