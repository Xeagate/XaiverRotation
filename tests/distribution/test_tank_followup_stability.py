import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")


class TankFollowupStabilityTests(unittest.TestCase):
    def test_alt_rank_still_checks_both_switches_and_native_status(self):
        self.assertIn("!Plugin.AllowsSkill(baseRow, upgradedRow)", SOURCE)
        self.assertIn("var direct = Ready(upgrade, on);", SOURCE)
        self.assertIn('RankedReady("Blood Weapon", "Delirium", 68, Self)', SOURCE)
        self.assertIn("Submit(m, ProvenFollowup(comboState.Root, comboState.Next, singleTarget))", SOURCE)

    def test_ranged_fallback_only_uses_existing_engagement(self):
        self.assertIn("MayUseRangedAnchor(toHitbox, 20, XaiverVisibleRangedEngagement.RangedEngaged(actor,target))", SOURCE)
        self.assertIn('? "Tomahawk" : "Lightning Shot", singleTarget)', SOURCE)
        self.assertIn("if (!near && !outerPack && canUseShortRangedAnchor && !continuationPending)", SOURCE)

    def test_no_mercy_has_one_real_generator_guard(self):
        self.assertIn('Prior("Demon Slice") ? Resolve(m, "Demon Slaughter", [])', SOURCE)
        self.assertIn('Prior("Brutal Shell") ? Resolve(m, "Solid Barrel", [])', SOURCE)
        self.assertIn("GetActionStatus(ActionType.Action, comboGenerator.Id, generatorTarget, false) == 0", SOURCE)
        self.assertIn("actor.Level, gauge, refill.IsValid || willRefillInBurst, generatorNext", SOURCE)
