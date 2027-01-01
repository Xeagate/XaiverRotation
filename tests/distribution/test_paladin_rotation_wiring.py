import unittest
from pathlib import Path


SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
PALADIN = SOURCE[SOURCE.index("case XaiverTankJob.Paladin:"):SOURCE.index("case XaiverTankJob.Warrior:")]


class PaladinRotationWiringTests(unittest.TestCase):
    def test_ranged_pve_does_not_need_melee_or_send_unanchored_aoe(self):
        self.assertIn("job == XaiverTankJob.Paladin && float.IsFinite(toHitbox) && toHitbox <= 25", SOURCE)
        self.assertIn('if (near && actor.Level >= 72 && (divineMight > 0 || requiescatActive))', PALADIN)
        self.assertIn('near && actor.Level >= 50 ? Ready("Circle of Scorn", Self)', PALADIN)
        helper = SOURCE.split("bool TryPaladinRangedFiller()", 1)[1].split("float EnabledCooldown", 1)[0]
        self.assertIn("TryPaladinRangedFiller()", PALADIN)
        self.assertIn('? Ready("Holy Spirit", singleTarget) : default;', helper)
        self.assertIn("MayCastRangedHolySpirit(actor.Level, engaged, toHitbox", helper)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, holy.Id), stationary)", helper)
        self.assertIn("if (holyLegal) return Submit(m, holy);", helper)
        self.assertIn("var engaged = XaiverVisibleRangedEngagement.RangedEngaged(actor,target);", helper)
        self.assertIn("MayUseRangedAnchor(toHitbox, 20, engaged)", helper)
        self.assertIn('Submit(m, Ready("Shield Lob", singleTarget))', helper)

    def test_paladin_ranked_actions_respect_sync_and_both_switches(self):
        self.assertIn('RankedReady("Rage of Halone", "Royal Authority", 60, singleTarget)', PALADIN)
        self.assertIn('RankedReady("Requiescat", "Imperator", 96, singleTarget)', PALADIN)
        self.assertIn('RankedReady("Spirits Within", "Expiacion", 86, singleTarget)', PALADIN)
        self.assertIn("if (actor.Level < unlockLevel)", SOURCE)
        self.assertIn("!Plugin.AllowsSkill(baseRow, upgradedRow)", SOURCE)
        self.assertIn("var direct = Ready(upgrade, on);", SOURCE)

    def test_single_target_sword_oath_filler_does_not_preempt_manual_aoe(self):
        self.assertIn("var follow = actor.Level >= 76 && near && !area", PALADIN)
        self.assertIn('Own(AtonementReadyStatus) ? Ready("Atonement", singleTarget)', PALADIN)
        self.assertIn('Own(SupplicationReadyStatus) ? ProvenFollowup("Atonement", "Supplication", singleTarget)', PALADIN)
        self.assertIn('Own(SepulchreReadyStatus) ? ProvenFollowup("Atonement", "Sepulchre", singleTarget)', PALADIN)
        self.assertIn('Prior("Blade of Faith") ? "Blade of Truth"', PALADIN)
        self.assertIn('Own(ConfiteorReadyStatus) ? Ready("Confiteor", singleTarget)', PALADIN)
        self.assertIn('Ready("Confiteor", singleTarget, "Blade of Faith", "Blade of Truth", "Blade of Valor")', PALADIN)
