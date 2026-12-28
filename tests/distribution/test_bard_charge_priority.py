import unittest
from pathlib import Path


SRC = Path(__file__).resolve().parents[2] / "src"


class BardChargePriority(unittest.TestCase):
    def test_live_feed_uses_native_charge_group_and_adjusted_spender(self):
        live = (SRC / "DalamudPlugin/PvE/RangedLivePreview.cs").read_text()
        self.assertIn('Add(XaiverBardAction.SingleCharge, "Heartbreak Shot", "Bloodletter")', live)
        self.assertIn("ActionManager.GetMaxCharges(chargedRow, level)", live)
        self.assertIn("manager->GetCurrentCharges(chargedRow)", live)
        self.assertIn("detail->Total - detail->Elapsed", live)
        self.assertIn("SharedChargeCappingSoon: chargeCappingSoon", live)

    def test_battle_voice_priority_still_uses_the_native_weave_budget(self):
        rules = (SRC / "RotationEngine/Jobs/PhysicalRanged/BRD/Rotation.cs").read_text()
        priorities = rules.split("var offGcd = XaiverBardAction.None;", 1)[1].split("return new(gcd, offGcd);", 1)[0]
        self.assertIn("if (canWeave)", priorities)
        order = ["NextSong: XaiverBardAction.WanderersMinuet",
                 "ready.Contains(XaiverBardAction.BattleVoice)", "pitchReady && (repertoire == 3",
                 "ready.Contains(XaiverBardAction.EmpyrealArrow)"]
        offsets = [priorities.index(marker) for marker in order]
        self.assertEqual(offsets, sorted(offsets))
        runner = (SRC / "DalamudPlugin/PvE/RangedAutoRotation.cs").read_text()
        preview = (SRC / "DalamudPlugin/PvE/RangedLivePreview.cs").read_text()
        self.assertIn("XaiverWeaveBudget.CanWeave", runner)
        self.assertIn("RangedLivePreview.IsCandidateReady(manager, action.Row, action.Target, action.Charged)", runner)
        self.assertIn("var nativeStatus = manager->GetActionStatus(ActionType.Action, row, target);", preview)
        self.assertIn("if (nativeStatus == 0 || charged && manager->GetCurrentCharges(row) > 0 &&", preview)
