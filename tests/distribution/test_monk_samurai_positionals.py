import unittest
from pathlib import Path

SOURCE = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
MONK = SOURCE.split("case 20: // Monk:", 1)[1].split("case 22: // Dragoon:", 1)[0]
SAM = SOURCE.split("case 34: // Samurai:", 1)[1].split("case 39: // Reaper:", 1)[0]


class MonkSamuraiPositionals(unittest.TestCase):
    def test_monk_ai_only_uses_live_balance_candidate_on_preceding_weave(self):
        weave = MONK.split("var previewPosition", 1)[1]
        self.assertIn("Plugin.WantsPositionalForecast(job)", weave)
        self.assertNotIn("MonkOption(XaiverMeleeQuickOption.Position)", weave)
        self.assertIn("SelectMonkGcd(out blockedPosition)", weave)
        self.assertIn("PreviewPosition(mnkNext, blocked: blockedPosition)", weave)

    def test_samurai_lookahead_and_execution_share_positional_choices(self):
        selector = SAM.split("ActionChoice SelectSamuraiGcd", 1)[1]
        self.assertIn("SelectSamuraiGcd(preview: false, out var waitingOnRepeat)", selector)
        self.assertIn("SelectSamuraiGcd(preview: true, out blockedPosition)", selector)
        self.assertIn("PreviewPosition(samNext, blocked: blockedPosition)", selector)
        self.assertIn("GetActionStatus(ActionType.Action, candidate.Id, on, false) == 0", selector)
        self.assertLess(selector.index("CanDelayRepeatForCombo"), selector.index("if (pendingRepeat && !planned.IsValid)"))
        self.assertIn('Prev("Jinpu") ? To("Gekko") : To("Kasha")', selector)
        self.assertIn("if (!preview && samuraiRepeatWaitAt < 0) samuraiRepeatWaitAt = now;", selector)

    def test_samurai_blocked_repeat_disarms_movement_not_a_fabricated_finisher(self):
        dispatch = SAM.split("action = SelectSamuraiGcd(preview: false", 1)[1]
        self.assertIn("PreviewPosition(default, blocked: true);", dispatch)
        self.assertNotIn("samIaijutsuAhead", SAM)
        self.assertIn("return planned;", SAM)
