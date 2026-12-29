from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'
PVE = ROOT / 'PvE'

class SmartAoeTargetWiring(unittest.TestCase):
    def test_only_automatic_controller_enables_smart_scope(self):
        controller = (PVE / 'CombatAutoRotation.cs').read_text()
        guard = (PVE / 'XaiverOffensiveAoeGuard.cs').read_text()
        self.assertIn('smartAuto: !visibleRangedOnly && AutomaticTargeting && area', controller)
        self.assertIn('machinist.KeepTargetForWildfire', controller)
        self.assertIn('melee.KeepTargetForMudra', controller)
        self.assertIn('!Plugin.IsTraining && !Plugin.IsTeachingProbe', guard)
        self.assertNotIn('TargetManager.Target =', guard)
        self.assertNotIn('smartAuto:', (ROOT / 'XaiverTimelineExecutor.cs').read_text())
        submit = guard.split('internal static bool SubmissionAllowed',1)[1].split('internal static unsafe bool AreaRoute',1)[0]
        self.assertNotIn('CandidateAim', submit)
        self.assertIn('XaiverNativeHostileRange.Allows(row, target)', submit)

    def test_exact_candidate_target_is_used_for_readiness_and_receipt(self):
        for file, candidate, native, result in [
            ('TankAutoRotation.cs', 'target = XaiverOffensiveAoeGuard.ResolveTarget(action.Id, target);', 'manager->GetActionStatus(ActionType.Action, action.Id, target)', 'action with { Target = target }'),
            ('MeleeAutoRotation.cs', 'target = XaiverOffensiveAoeGuard.ResolveTarget(action.Id, target);', 'm->GetActionStatus(ActionType.Action, action.Id, target)', 'action with { Target = target }'),
            ('CasterAutoRotation.cs', 'target = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);', 'm->GetActionStatus(ActionType.Action, adjusted, target)', 'new(adjusted, target, name)'),
            ('HealerAutoRotation.cs', 'target = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);', 'm->GetActionStatus(ActionType.Action, adjusted, target)', 'new(adjusted,target,name)'),
            ('RangedLivePreview.cs', 'var aim = XaiverOffensiveAoeGuard.ResolveTarget(adjusted, target);', 'IsCandidateReady(manager, adjusted, aim, charged)', 'return new(adjusted, aim, known, charged)'),
            ('MachinistAutoRotation.cs', 'target = XaiverOffensiveAoeGuard.ResolveTarget(resolved, target);', 'GetReadyAction(manager, baseName, upgradeName, target', 'SubmitAction(manager, action, action == SkillRow(baseName) ? baseName : upgradeName, target)')]:
            text = (PVE / file).read_text().split(candidate,1)[1]
            self.assertLess(text.index(native),text.index(result,text.index(native)),file)
