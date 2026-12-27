import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
SRC = (ROOT / "src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
GUARD = (ROOT / "src/DalamudPlugin/PvE/XaiverRedMageEngagement.cs").read_text()
class RdmEngagement(unittest.TestCase):
    def test_existing_priority_and_only_scoped_route(self):
        red = SRC.split("case 35:",1)[1].split("case 42:",1)[0]
        self.assertLess(red.index('flecheEnabled ? To("Contre Sixte")'), red.index('choice = Ready(m, enemy, "Engagement"'))
        self.assertIn("!choice.Valid && !downtime", red)
        self.assertEqual(SRC.count('Ready(m, enemy, "Engagement"'), 1)
        self.assertNotIn('Ready(m, enemy, "Displacement"', SRC)
        self.assertIn("job == 35 && choice.Row == XaiverRedMageEngagementPolicy.Row", SRC)
        self.assertLess(SRC.index("!RedEngagementPreflight(m,actor,choice"), SRC.index("m->UseAction(ActionType.Action, choice.Row, choice.Target)"))
        self.assertIn("XaiverRedMageEngagement.CanUse(m, actor, choice.Target", SRC)
        self.assertIn("Plugin.TrainingBlocksSubmission(choice.Row", SRC)
        self.assertIn("Plugin.TimelinePlayback.IsArmed", GUARD)
        self.assertNotIn("UseAction(", GUARD)
    def test_default_off_and_regular_job_controls(self):
        ui = (ROOT / "src/DalamudPlugin/JobCombatOptionsWindow.cs").read_text()
        self.assertIn('AddRedMage(XaiverRedMageQuickOption.Engagement, "交劍（保留一次移轉）"',ui)
        cfg = (ROOT / "src/DalamudPlugin/Configuration.cs").read_text()
        self.assertIn("public XaiverRedMageQuickOption RedMageQuickOptions { get; set; }",cfg)
