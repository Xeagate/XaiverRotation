from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
class SmnQuestFallback(unittest.TestCase):
    def test_verified_pair_only(self):
        s=(ROOT/"src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
        self.assertIn("actor.Level is >= 54 and < 60",s)
        self.assertIn("actor.Level is >= 58 and < 60",s)
        self.assertIn("!Plugin.AllowsSkill(newRow, oldRow)",s)
        self.assertIn("ui == null || ui->IsUnlockLinkUnlockedOrQuestCompleted(quest)",s)
        self.assertIn("m->GetActionStatus(ActionType.Action, newRow, target, false) != 0",s)
        self.assertIn("m->GetAdjustedActionId(choice.Row) != choice.Row",s)
        self.assertIn("SummonerQuestFallback(m, actor.Level, actor.GameObjectId",s)
    def test_source_extraction_in_ci(self):
        s=(ROOT/".github/workflows/ci.yml").read_text()
        self.assertIn("python3 tests/NativeSmnQuestFallback.SmokeTests/run.py",s)
        t=(ROOT/"tests/NativeSmnQuestFallback.SmokeTests/run.py").read_text()
        for marker in ("ACTUAL_CASE","ACTUAL_ROOT","ACTUAL_FINAL","ACTUAL_HELPERS"):
            self.assertIn(marker,t)
