"""Source-wiring assertions; integration with live Dalamud native state is not simulated."""
from pathlib import Path
import re
import unittest

ROOT=Path(__file__).resolve().parents[2]/"src"
PVE=ROOT/"DalamudPlugin/PvE"

class TransientMechanicLifecycle(unittest.TestCase):
    def test_every_pve_executor_checks_common_submission_gate_before_native_send(self):
        expected={"Tank":4,"Healer":4,"Melee":6,"Ranged":2,"Machinist":1,"Caster":4}
        mapped={}
        for file in (ROOT/"RotationEngine/Jobs").glob("**/Rotation.cs"):
            match=re.search(r'\d+,\s*"([A-Z]+)",\s*XaiverPveAdapterKind\.(\w+)',file.read_text(encoding="utf-8-sig"))
            if match: mapped.setdefault(match[2],[]).append(match[1])
        self.assertEqual({k:len(v) for k,v in mapped.items()},expected)
        for adapter in expected:
            source=(PVE/(adapter+"AutoRotation.cs")).read_text(encoding="utf-8-sig")
            self.assertIn("Plugin.TrainingBlocksSubmission(",source)
            # Only ordinary executors, not separate opt-in emergency helper.
            self.assertIn("XaiverLiveDiagnostics.SubmissionResult(",source)
        controller=(PVE/"CombatAutoRotation.cs").read_text()
        self.assertIn("executor.Update(actor, target);",controller)
        for adapter in expected:
            self.assertIn("XaiverPveAdapterKind."+adapter+" => "+adapter.lower(),controller)

    def test_temporary_common_veto_never_disarms_or_skips_native_safety(self):
        plugin=(ROOT/"DalamudPlugin/Plugin.cs").read_text()
        section=plugin.split("bool TrainingBlocksSubmission(",1)[1].split("void ClearActionHints",1)[0]
        for check in ("OwnNativeStatusBlocksSubmission(effective)","VerifiedEncounterStatusBlocksSubmission(effective, target, verifiedHostileMitigation)","BmrMechanicBlocksSubmission(effective, target)"):
            self.assertIn(check,section)
        for mutation in ("autoRotation.Stop(", "mode.Select(", "UseAction(", "TargetManager.Target =", "CancelCast("):
            self.assertNotIn(mutation,section)
        controller=(PVE/"CombatAutoRotation.cs").read_text()
        wait=controller.split("if (timelineOwnsActions)",1)[1].split("var selected = XaiverTargetSelector.Select",1)[0]
        self.assertIn("return;",wait)
        self.assertNotIn("Stop(",wait)
        # Explicit terminal lifecycle remains a real stop. The general
        # mechanic gate cannot call Start() to reopen explicit authorization.
        self.assertIn("mode.Select(XaiverFloatingMode.Off);",controller)
        self.assertIn("if (!IsEnabled)\n            return;",controller)
        self.assertIn("if (executor.Halted)",controller)
        self.assertNotIn("IsHalted = true",(PVE/"MeleeAutoRotation.cs").read_text())
        self.assertEqual((PVE/"MachinistAutoRotation.cs").read_text().count("targetId = 0;"),1)
