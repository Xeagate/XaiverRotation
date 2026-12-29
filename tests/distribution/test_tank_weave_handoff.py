"""The ordinary tank sender must re-read native timing before actual oGCD use."""
from pathlib import Path
import unittest
PVE=Path(__file__).resolve().parents[2]/'src/DalamudPlugin/PvE'
class TankHandoff(unittest.TestCase):
    def test_fresh_gate_at_both_native_senders(self):
        src=(PVE/'TankAutoRotation.cs').read_text()
        send=src.split('private unsafe bool Submit(',1)[1]
        item=src.split('private unsafe bool TryObservedMedicine(',1)[1].split('private unsafe bool Submit(',1)[0]
        self.assertLess(send.index('XaiverTankWeaveHandoff.Blocked'),send.index('manager->UseAction('))
        self.assertLess(item.index('XaiverTankWeaveHandoff.Blocked'),item.index('manager->UseAction('))
        self.assertIn('medicine: true',item)
        self.assertIn('weave && weaveReference != 0',send)
        self.assertIn('weaveReference: weave ? gcdReference : 0',src)
        self.assertIn('weaveReference: gcdReference',src)
        read=(PVE/'XaiverTankWeaveHandoff.cs').read_text()
        self.assertIn('XaiverTankRuntimeDiagnostics.BusyReason',read)
        self.assertIn('!manager->IsRecastTimerActive',read)
        self.assertIn('XaiverWeaveBudget.CanWeave',read)
        self.assertNotIn('UseAction(',read)
    def test_gcd_lane_does_not_depend_on_weave_counter(self):
        src=(PVE/'TankAutoRotation.cs').read_text()
        self.assertIn('if (gcd || XaiverWeaveBudget.ObservedNewCycle(lastGcdElapsed, elapsed))\n        {\n            weavesUsed = 0;',src)
        self.assertIn('var weave = !gcd &&',src)
        self.assertIn('if (!gcd && !weave)',src)
        self.assertIn('if (gcd)\n        {\n            if (!choices.TryGetValue(plan.Gcd, out var action))',src)
