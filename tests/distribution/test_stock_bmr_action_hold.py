"""Source wiring for optional stock-only pre-activation gate; no game or IPC calls."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'src/DalamudPlugin'

class StockBmrActionHold(unittest.TestCase):
    def test_existing_native_and_exact_veto_precede_stock(self):
        p = (ROOT/'Plugin.cs').read_text()
        before = p.split('if (!IsTraining && OwnNativeStatusBlocksSubmission(effective))',1)[1].split('TrainingHint.Observe',1)[0]
        self.assertLess(before.index('VerifiedEncounterStatusBlocksSubmission'), before.index('BmrMechanicBlocksSubmission'))
        gate = p.split('private static bool BmrMechanicBlocksSubmission',1)[1].split('private static bool OwnNativeStatusBlocksSubmission',1)[0]
        for token in ('reason == 0', 'data.RowId == effective', 'data.IsPlayerAction', '!data.IsPvP',
                      'data.ActionCategory.RowId is 2 or 3 or 4', 'current.GameObjectId != actorId',
                      'ClientState.TerritoryType,DutyState.ContentFinderCondition.RowId'.replace(',', ', '),
                      'XaiverDiagnosticReasonPolicy.FromBossMod(reason)', 'XaiverLiveDiagnostics.SubmissionGate(diagnostic, effective)'):
            self.assertIn(token, gate)
        self.assertLess(gate.index('ReadExternalActionBlock'), gate.index('ReadStockActionHold'))
        self.assertLess(gate.index('ReadStockActionHold'), gate.index('SubmissionGate(diagnostic'))
        for token in ('UseAction', 'CancelCast(', 'TargetManager', 'AutoFaceTargetPosition', 'SendCommand'):
            self.assertNotIn(token, gate)
    def test_stock_reader_only_rejects_exact_public_pyretic(self):
        reader = (ROOT/'PvE/XaiverStockBmrActionHold.cs').read_text()
        for token in ('!= XaiverBossModRoute.Original', '!legacy.Any', 'modern.Complete',
                      'version.InvokeFunc() == (1,0)', '!Exact.HasFunction',
                      'firstMode != 1', 'secondMode != firstMode', 'readScope()!=scope',
                      'finished-started<=50'):
            self.assertIn(token,reader)
        for token in ('UseAction', 'CancelCast(', 'TargetManager', 'SetConfig', 'SendCommand'):
            self.assertNotIn(token,reader)
