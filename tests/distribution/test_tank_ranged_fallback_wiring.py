import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")


class TankRangedFallbackWiringTests(unittest.TestCase):
    def test_dark_knight_area_mode_proves_near_group_independent_of_far_anchor(self):
        drk = SOURCE[SOURCE.index("case XaiverTankJob.DarkKnight:"):SOURCE.index("case XaiverTankJob.Gunbreaker:")]
        fallback = SOURCE[SOURCE.index("if (gauge < 0 || gauge > capacity)"):SOURCE.index("if (single.IsValid) choices")]
        self.assertIn('single = Ready("Unmend", singleTarget)', drk)
        self.assertIn('group = near || outerPack ? (Prior("Unleash")', drk)
        self.assertIn("if (near && !single.IsValid)", fallback)
        self.assertIn('if (outerPack && !group.IsValid) group = Ready("Unleash", Self);', drk)
        self.assertIn("var outerPack = area && outsideMelee &&", SOURCE)
        self.assertIn("var sweep = (near || outerPack) && actor.Level >= 64", drk)
        self.assertIn("if (near && !group.IsValid)", fallback)

    def test_paladin_range_fallback_remains_available_inside_five_yalm_band(self):
        ranged = SOURCE.split("bool TryPaladinRangedFiller()", 1)[1].split("float EnabledCooldown", 1)[0]
        planner = SOURCE.split("var plan = XaiverTankRotation.Evaluate", 1)[1].split("private static int CountEngagedSplash", 1)[0]
        self.assertIn('MayCastRangedHolySpirit(actor.Level, engaged, toHitbox', ranged)
        self.assertIn('MayUseRangedAnchor(toHitbox, 20, engaged)', ranged)
        self.assertLess(ranged.index('Ready("Holy Spirit"'), ranged.index('Ready("Shield Lob"'))
        self.assertIn('if (TryPaladinRangedFiller() || Submit(m, RangedAnchor()))', planner)
        self.assertIn('else if (!Submit(m, action, queueReference: earlyGcd ? gcdReference : 0, queueVisibleTarget: visibleAtEntry))', planner)
        self.assertIn('job == XaiverTankJob.DarkKnight ? beyondApproachBuffer : outsideMelee', planner)
        self.assertIn('!Plugin.IsTraining && !Plugin.IsTeachingProbe', planner)
        self.assertIn('!paladinRanged || !outsideMelee', ranged)
        self.assertIn('XaiverNativeHostileRange.Allows(action.Id, action.Target)', SOURCE)
        self.assertIn('rejectedActions.Record(action.Id, action.Target, Environment.TickCount64)', SOURCE)
        self.assertIn('rejectedActions.IsBlocked(action.Id, action.Target, Environment.TickCount64)', SOURCE)
        self.assertNotIn('nextAttempt = Environment.TickCount64 + XaiverNativeHostileRange.RejectionRetryMilliseconds', SOURCE)
