from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"


class TempestAndCasterChecks(unittest.TestCase):
    def test_red_mage_does_not_begin_or_hold_unreachable_moulinet(self):
        src = (PVE / "CasterAutoRotation.cs").read_text()
        start = src.split("var redMeleeArea", 1)[1].split("var joltRank", 1)[0]
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(moulinetRow)", start)
        exact = src.split("Spell Exact(string exact", 1)[1].split("var joltRoots", 1)[0]
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(candidate.Row)", exact)
        self.assertIn("XaiverOffensiveAoeGuard.CandidateAllowed(direct.Row)", exact)
        self.assertIn("now >= redBlockedComboUntil", src)

    def test_pictomancer_does_not_open_a_fresh_window_on_late_start_or_resume(self):
        src = (PVE / "CasterAutoRotation.cs").read_text()
        start = src.split("bool IRotation.Start(", 1)[1].split("bool IRotation.TrySetAreaMode", 1)[0]
        self.assertIn("started && activation.Job == 42 && !activation.Resuming && activation.ObservedPull", start)
        self.assertIn("PrepareOpener(now, pictoPullStartedAt)", src)
        self.assertNotIn("pictoCombatObservedAt = now", src)
        controller = (PVE / "CombatAutoRotation.cs").read_text()
        self.assertIn("observedPeaceBeforePull = !Plugin.Condition[ConditionFlag.InCombat]", controller)
        self.assertIn("encounterStartedAt, observedPeaceBeforePull", controller)

    def test_warrior_tempest_preparation_follows_an_enabled_combo(self):
        src = (PVE / "TankAutoRotation.cs").read_text()
        war = src.split("case XaiverTankJob.Warrior:", 1)[1].split("case XaiverTankJob.DarkKnight", 1)[0]
        route = war.split("var tempest =", 1)[1].split("var canBeginWarriorBurst", 1)[0]
        self.assertIn('Resolve(m, "Mythril Tempest", []).IsValid', route)
        self.assertIn('area = XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(', route)
        self.assertIn("area, singleTempestRoute, groupTempestRoute, tempest", route)

    def test_healers_use_same_across_frame_motion_observation_as_casters(self):
        src = (PVE / "HealerAutoRotation.cs").read_text()
        self.assertIn("movement.Reset();", src)
        update = src.split("var now = Environment.TickCount64;", 1)[1]
        self.assertLess(update.index("movement.Observe(pos, now).Stationary"), update.index("now < nextAttempt"))
        self.assertNotIn("var stationary = now >= movingUntil", src)
