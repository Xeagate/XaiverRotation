from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class MachinistPriorityTests(unittest.TestCase):
    def test_charge_is_final_fallback_and_reserves_held_slot(self):
        source = (ROOT / "PvE" / "MachinistAutoRotation.cs").read_text(encoding="utf-8")
        slot = source.split("var damageChargeAllowed = !legalWeave", 1)[1].split("weavesUsed++;", 1)[0]
        self.assertLess(slot.index("TryWeave("), slot.index("TryBestDamageCharge("))
        self.assertIn("damageChargeAllowed &&", slot)
        self.assertIn("CheckOverheatDamageWeave(", slot)
        weave = source.split("private unsafe bool TryWeave(", 1)[1].split("private bool FullMetalEnabled", 1)[0]
        self.assertIn("damageChargeAllowed = false;", weave)
        self.assertNotIn("TryBestDamageCharge(", weave)

    def test_timeline_reassemble_checks_available_charge_before_ignoring_recast(self):
        source = (ROOT / "XaiverTimelineExecutor.cs").read_text(encoding="utf-8")
        self.assertIn("!fighting && job == 31", source)
        self.assertIn("chargedCountdownReassemble && manager->GetCurrentCharges(step.Row) == 0", source)
        self.assertIn("checkRecast: !chargedCountdownReassemble", source)
        self.assertIn("GetActionStatus(type, id, target, checkRecast)", source)
