from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class RotationFollowupWiring(unittest.TestCase):
    def test_fallbacks_are_not_movement_or_prepull(self):
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text()
        self.assertIn("(target.StatusFlags & StatusFlags.InCombat) != 0", melee)
        self.assertIn('!holdMudraForStrike && !kassatsuActive && !manualMudra', melee)
        self.assertIn('action = Target("Throwing Dagger");', melee)
        self.assertIn('Morph("Soulsow", "Harvest Moon")', melee)
        self.assertNotIn('Target("Soulsow")', melee)
        self.assertIn("GetAdjustedCastTime(ActionType.Action, harpe.Id) == 0", melee)
        self.assertIn("baseCycle > 0 && XaiverWeaveBudget.IsShortCycle(baseCycle)", melee)
        self.assertIn('job.Row == 39 && a.RowId == 24388', (ROOT / "XaiverSkillPanel.cs").read_text())

    def test_live_conditions_feed_shared_policies(self):
        ranged = (ROOT / "PvE/RangedLivePreview.cs").read_text()
        self.assertNotIn("HawksEyeActive:", ranged)
        self.assertNotIn("voiceExpected", ranged)
        self.assertIn('timing: new(devilmentExpected', ranged)
        healer = (ROOT / "PvE/HealerAutoRotation.cs").read_text()
        self.assertLess(healer.index("if (need.Target != 0)"),
                        healer.index("MayRecoverMpWhenTriageBlocked(weave, hasEnemy, action.Valid, actor.CurrentMp)"))
        self.assertIn("!manager->UseAction(ActionType.Action, action.Row, action.Target)", healer)
