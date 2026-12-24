from pathlib import Path
import unittest
SRC=Path(__file__).resolve().parents[2]/"src"
class ZeroGcdOpener(unittest.TestCase):
    def test_separate_opt_in_and_native_zero_guard(self):
        editor=(SRC/"DalamudPlugin/XaiverTimelineEditorPanel.cs").read_text()
        self.assertIn('ImGui.Checkbox("0GCD 爆發（進戰後、第一個 GCD 前）"',editor)
        self.assertIn('XaiverOpenerSkillSlot.Weave, "爆發能力技"',editor)
        exe=(SRC/"DalamudPlugin/XaiverTimelineExecutor.cs").read_text()
        zero=exe.split('else if (step.BeforeFirstGcd)',1)[1].split('else if (step.Kind == XaiverOpenerActionKind.Ability)',1)[0]
        self.assertIn('!Plugin.Condition[ConditionFlag.InCombat]',zero)
        self.assertIn('gcd == null || gcd->IsActive',zero)
        self.assertIn('sequence.SkipIssuedZeroGcd()',exe)
        self.assertLess(exe.index('manager->AnimationLock != 0'),exe.index('else if (step.BeforeFirstGcd)'))
        self.assertIn('return SubmitNative(manager, ActionType.Action',exe)
