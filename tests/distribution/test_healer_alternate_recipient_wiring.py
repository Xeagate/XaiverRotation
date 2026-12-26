from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]

class HealerAlternateRecipientWiring(unittest.TestCase):
    def test_ranked_snapshot_and_native_fallback(self):
        src = (ROOT / "src/DalamudPlugin/PvE/HealerAutoRotation.cs").read_text(encoding="utf-8")
        self.assertIn("return XaiverHealerLivePolicy.RankInjured(samples);", src)
        self.assertIn("var needs = GetNeeds(actor);", src)
        start = src.index("if (need.Target != 0)")
        end = src.index("else if (job == 28", start)
        block = src[start:end]
        self.assertIn("if (!action.Valid)", block)
        self.assertIn("foreach (var alternate in needs.Skip(1))", block)
        self.assertIn("need = alternate;", block)
        self.assertIn("action = ChooseTriage(need.Target, group: false);", block)
        self.assertIn("if (action.Valid) break;", block)
        self.assertIn("need = original;", block)
        self.assertLess(block.index("action = ChooseTriage(t, group: true)"), block.index("foreach (var alternate"))
        self.assertIn("directHeals.Accepted(action.Target, need.TargetHpPercent, now)", src)
        self.assertIn("GetActionStatus(ActionType.Action, adjusted, target)", src)

if __name__ == "__main__":
    unittest.main()
