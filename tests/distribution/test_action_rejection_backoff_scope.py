import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PVE = ROOT / "src/DalamudPlugin/PvE"
JOBS = ROOT / "src/RotationEngine/Jobs"

class NativeRejectionScopeTests(unittest.TestCase):
    def test_full_general_job_adapter_coverage_is_preserved(self):
        expected = {
            "Tank": {19, 21, 32, 37},
            "Melee": {20, 22, 30, 34, 39, 41},
            "Ranged": {23, 38},
            "Machinist": {31},
            "Caster": {25, 27, 35, 42},
            "Healer": {24, 28, 33, 40},
        }
        actual = {kind:set() for kind in expected}
        for filename in JOBS.rglob("Rotation.cs"):
            for row, kind in re.findall(r'(\d+),\s*"[A-Z]+",\s*XaiverPveAdapterKind\.(\w+)', filename.read_text(encoding="utf-8")):
                if kind in actual:
                    actual[kind].add(int(row))
        self.assertEqual(actual, expected)
        self.assertEqual(sum(map(len, actual.values())), 21)

    def test_tank_and_melee_candidate_and_submit_use_exact_pair_not_global_delay(self):
        for name, ready in [("Tank","private unsafe ResolvedAction GetReady("),
                            ("Melee","private unsafe ActionChoice Ready(")]:
            code = (PVE / f"{name}AutoRotation.cs").read_text(encoding="utf-8")
            selection = code.split(ready,1)[1].split("\n    }",1)[0]
            submit = code.split("private unsafe bool Submit(",1)[1].split("\n    }",1)[0]
            self.assertIn("rejectedActions.IsBlocked(action.Id, target, Environment.TickCount64)", selection)
            self.assertIn("XaiverNativeHostileRange.IsAbility(action.Id)", selection)
            self.assertNotIn("XaiverNativeHostileRange.IsAbility", submit)
            self.assertIn("rejectedActions.IsBlocked(action.Id, action.Target, Environment.TickCount64)", submit)
            self.assertIn("XaiverNativeHostileRange.Allows(action.Id, target)", selection)
            self.assertIn("XaiverNativeHostileRange.Allows(action.Id, action.Target)", submit)
            self.assertIn("Plugin.TrainingBlocksSubmission", submit)
            self.assertIn("Plugin.AllowsSkill(action.Id)", submit)
            if name == "Tank":
                self.assertIn("if (!Plugin.IsTeachingProbe && queueReference == 0 && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record(action.Id, action.Target, Environment.TickCount64);", submit)
            else:
                self.assertIn("if (!Plugin.IsTeachingProbe && !XaiverOrdinaryGcdQueue.Active) rejectedActions.Record(action.Id, action.Target, Environment.TickCount64);", submit)
            rejection = submit.split("SubmissionResult(",1)[1].split("return false;",1)[0]
            self.assertNotIn("nextAttempt =", rejection)
            self.assertIn("rejectedActions.Record(action.Id, action.Target", rejection)
            self.assertEqual(code.count("rejectedActions.Reset()"), 2)

    def test_candidate_skip_is_only_verified_native_ability(self):
        native = (PVE / "XaiverNativeHostileRange.cs").read_text(encoding="utf-8")
        self.assertIn("TryGetRow(row, out var action)", native)
        self.assertIn("!action.IsPvP && action.ActionCategory.RowId == 4", native)

    def test_other_adapters_have_no_500ms_global_native_rejection_pause(self):
        for name in ("Ranged","Machinist","Caster","Healer"):
            code = (PVE / f"{name}AutoRotation.cs").read_text(encoding="utf-8")
            self.assertIn("nextAttempt = now + XaiverActionCadence.PollMilliseconds", code)
            self.assertNotIn("RejectionRetryMilliseconds", code)
            self.assertNotRegex(code, r"nextAttempt\s*=\s*(?:now|Environment.TickCount64)\s*\+\s*500\b")

if __name__ == "__main__":
    unittest.main()
