import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = (ROOT / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")


class ViperQuickToggles(unittest.TestCase):
    def test_native_rotation_options_gate_intent_not_committed_sequences(self):
        block = SOURCE.split("case 41: // Viper:", 1)[1].split("if (gcd && !action.IsValid && near)", 1)[0]
        for flag in ("NoSnap", "NoFury", "Opener", "SpendResources", "NoReawaken", "NoIre", "NoVice"):
            self.assertIn(f"XaiverViperQuickOption.{flag}", block)
        self.assertIn('useViperSnap && XaiverMeleeUptime.MayUseRangedFiller(job, distance, near, gcd, rangedEngaged) ? Target("Writhing Snap")', block)
        self.assertIn('useViperFury && viper.RattlingCoilStacks > 0', block)
        self.assertIn("!action.IsValid && inVice && !areaViceBlocked) action = ViperViceFollowup()", block)
        self.assertIn("if (viper.AnguineTribute > 0)", block)
        self.assertIn("PreviewPosition(upcoming, blocked: positionBlocked);", block)
        self.assertNotIn("SetTarget(", block)
        self.assertNotIn("Teleport(", block)
        self.assertIn('if (action.Name is "Vicewinder" or "Vicepit") viperUsedOpeningVice = true;', SOURCE)

    def test_area_vice_losing_three_targets_keeps_single_target_continuity(self):
        block = SOURCE.split("case 41: // Viper:", 1)[1].split("if (gcd && !action.IsValid && near)", 1)[0]
        self.assertIn("areaViceBlocked = inAreaVice", block)
        self.assertIn("!XaiverOffensiveAoeGuard.CandidateAllowed(denRow)", block)
        self.assertIn("!reawakened && (!inVice || areaViceBlocked)", block)
        self.assertIn("areaViceBlocked ? ViperBasic(false) : PlanViperBasic();", block)

    def test_native_vice_charge_overcap_uses_distinct_coil_budget(self):
        block = SOURCE.split("case 41: // Viper:", 1)[1].split("if (gcd && !action.IsValid && near)", 1)[0]
        self.assertIn('GetCurrentCharges(root.Id)', block)
        self.assertIn('aoeVice.Action.IsValid ? aoeVice : Observe("Vicewinder", enemy)', block)
        self.assertIn('trackedOffering = canSpendOffering ? viper.SerpentOffering : 0', block)
        self.assertIn('CanInsertVice(m->Combo.Timer, swift, vice.Capping)', block)
        self.assertLess(block.index('if (makeRoom.IsValid) return makeRoom;'),
                        block.index('if (viceReady.IsValid && (vice.Capping'))
