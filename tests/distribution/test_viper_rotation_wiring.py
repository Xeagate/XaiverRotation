import unittest
from pathlib import Path


class ViperRotationWiringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin" / "PvE/MeleeAutoRotation.cs"
        cls.source = path.read_text(encoding="utf-8")
        cls.block = cls.source.split("case 41: // Viper:", 1)[1].split("if (gcd && !action.IsValid && near)", 1)[0]

    def test_no_provisional_generation_or_generic_tail(self):
        self.assertIn("ExpectedGeneration(actor.Level, viper.AnguineTribute, (byte)dread, reawakened)", self.block)
        self.assertIn("m->GetAdjustedActionId(row) != expectedId", self.block)
        self.assertIn("m->GetActionStatus(ActionType.Action, expectedId, enemy) != 0", self.block)
        self.assertIn("var viperStage = (byte)viper.SerpentCombo", self.block)
        self.assertIn('Ready(m, tail == "Last Lash" ? Self : enemy,', self.block)
        self.assertIn("resolved.Name == tail", self.block)

    def test_twins_reserve_their_slots_without_delaying_ready_weaponskills(self):
        self.assertNotIn("CanRecoverLateFollowup", self.block)
        self.assertIn("Do not turn an expired weave into a deliberate delay", self.block)
        self.assertIn("observedViperStage == 0", self.source)
        self.assertIn("pairedViperWeave && XaiverViperProcPolicy.TwinBuff(action.Name) != 0", self.source)
        self.assertIn("if (nativeWeave) weavesUsed++", self.source)

    def test_preserves_morph_rank_and_real_position(self):
        self.assertIn("XaiverMeleeFacing.Read(actor, target)", self.block)
        self.assertIn("PreferSecondFinisher(", self.block)
        self.assertIn("IsBasicContinuation", self.block)
        self.assertNotIn('Target("Slither")', self.block)
        self.assertNotIn('Around("Slither")', self.block)
