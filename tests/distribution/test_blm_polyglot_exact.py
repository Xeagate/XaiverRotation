from pathlib import Path
import unittest
ROOT = Path(__file__).resolve().parents[2]
class PolyglotExact(unittest.TestCase):
    def test_exact_selection_and_final_gate_do_not_change_cadence(self):
        source=(ROOT/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
        ready=source.split('private unsafe Spell Ready(',1)[1]
        self.assertIn('blackPolyglot.CanSelect(job,row,adjusted,target,Environment.TickCount64,Plugin.IsTeachingProbe)',ready)
        dispatch=source.split('if (!choice.Valid || !Plugin.AllowsSkill(choice.Row)',1)[1].split('var offGcd',1)[0]
        self.assertLess(dispatch.index('if(!BlackPolyglotPreflight(m,choice,now))return;'),dispatch.index('m->UseAction('))
        preflight=source.split('private unsafe bool BlackPolyglotPreflight(',1)[1].split('private bool RowMatches(',1)[0]
        self.assertIn('XaiverBlackMagePolyglotGuard.Scoped(job,choice.Row)',preflight)
        self.assertIn('if(actual!=choice.Row)',preflight)
        self.assertGreater(preflight.index('if(m->GetAdjustedActionId(choice.Row)!=choice.Row)'),preflight.index('m->GetActionStatus('))
        self.assertNotIn('m->UseAction(',preflight)
        self.assertIn('blackPolyglot.Rejected(job,choice.Row,choice.Target,now)',dispatch.split('SubmissionResult(m->UseAction(',1)[1])
        self.assertNotIn('nextAttempt =',dispatch)
        self.assertIn('nextAttempt = now + XaiverActionCadence.PollMilliseconds',source)
        self.assertIn('if(job==25&&!Plugin.Condition[ConditionFlag.InCombat])blackPolyglot.Reset()',source)
    def test_six_scopes_derived_not_hardcoded(self):
        ui=(ROOT/'src/DalamudPlugin/XaiverTimelineEditorPanel.cs').read_text()
        self.assertIn('XaiverUltimateTimelines.BuiltInPartyGuidance()',ui)
        self.assertIn('同步 {spec.SyncLevel} 級',ui)
